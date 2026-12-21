using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;

namespace AscNet.Common.Database.Transfer
{
    public sealed class EditRejected : Exception
    {
        public string Code { get; }

        public EditRejected(string code, string message) : base(message) => Code = code;
    }

    /// <summary>
    /// Reads and writes single documents for the database tool. Documents travel as relaxed Extended JSON, which shows
    /// every number as a plain number; a save puts each number back in the type the field had, so editing 5 to 6 in an
    /// Int64 field stays Int64 and the server's models read it as before. Every write is journaled, so it can be undone.
    /// </summary>
    public static class DocumentEditor
    {
        public const string HistoryCollection = "dbtool_history";
        public const int HistoryLimit = 500;

        public static readonly JsonWriterSettings Relaxed = new() { OutputMode = JsonOutputMode.RelaxedExtendedJson, Indent = false };
        public static readonly JsonWriterSettings RelaxedIndented = new() { OutputMode = JsonOutputMode.RelaxedExtendedJson, Indent = true };

        public static string ToJson(BsonValue value, bool indent = false)
        {
            if (value is BsonDocument document)
                return document.ToJson(indent ? RelaxedIndented : Relaxed);
            // A bare value needs a wrapper to be written as Extended JSON.
            string wrapped = new BsonDocument("v", value).ToJson(Relaxed);
            return wrapped[(wrapped.IndexOf(':') + 1)..^1].Trim();
        }

        public static BsonValue ParseValue(string json)
        {
            try
            {
                return BsonDocument.Parse("{\"v\":" + json + "}")["v"];
            }
            catch (Exception ex) when (ex is FormatException or BsonException or ArgumentException)
            {
                throw new EditRejected("bad-json", "The value is not valid JSON: " + ex.Message);
            }
        }

        public static BsonDocument ParseDocument(string json)
        {
            try
            {
                return BsonDocument.Parse(json);
            }
            catch (Exception ex) when (ex is FormatException or BsonException or ArgumentException)
            {
                throw new EditRejected("bad-json", "The document is not valid JSON: " + ex.Message);
            }
        }

        public static void CheckCollection(string name)
        {
            if (!DatabaseArchive.IsTransferable(name))
                throw new EditRejected("bad-collection", $"'{name}' cannot be edited.");
        }

        /// <summary>
        /// Gives each value of <paramref name="edited"/> the BSON type the same field had in <paramref name="original"/>
        /// when the edit only changed its number. Array items follow the item at the same index, or the first item.
        /// </summary>
        public static BsonValue PreserveTypes(BsonValue? original, BsonValue edited)
        {
            if (original is null)
                return edited;
            if (edited is BsonDocument editedDocument && original is BsonDocument originalDocument)
            {
                BsonDocument result = new();
                foreach (BsonElement element in editedDocument)
                    result.Add(element.Name, PreserveTypes(originalDocument.GetValue(element.Name, null), element.Value));
                return result;
            }
            if (edited is BsonArray editedArray && original is BsonArray originalArray)
            {
                BsonArray result = new();
                for (int i = 0; i < editedArray.Count; i++)
                {
                    BsonValue? template = i < originalArray.Count ? originalArray[i] : originalArray.Count > 0 ? originalArray[0] : null;
                    result.Add(PreserveTypes(template, editedArray[i]));
                }
                return result;
            }
            if (!edited.IsNumeric || !original.IsNumeric || edited.BsonType == original.BsonType)
                return edited;
            switch (original.BsonType)
            {
                case BsonType.Int64 when edited.IsInt32 || IsIntegral(edited, long.MinValue, long.MaxValue):
                    return new BsonInt64(edited.ToInt64());
                case BsonType.Int32 when IsIntegral(edited, int.MinValue, int.MaxValue):
                    return new BsonInt32((int)edited.ToInt64());
                case BsonType.Double:
                    return new BsonDouble(edited.ToDouble());
                case BsonType.Decimal128:
                    return new BsonDecimal128(edited.ToDecimal128());
                default:
                    return edited;
            }
        }

        private static bool IsIntegral(BsonValue value, long min, long max)
        {
            if (value.IsInt32 || value.IsInt64)
            {
                long n = value.ToInt64();
                return n >= min && n <= max;
            }
            double d = value.ToDouble();
            return Math.Floor(d) == d && d >= min && d <= max;
        }

        public static BsonDocument? Get(IMongoDatabase db, string collection, BsonValue id)
        {
            CheckCollection(collection);
            return db.GetCollection<BsonDocument>(collection).Find(new BsonDocument("_id", id)).FirstOrDefault();
        }

        /// <summary>
        /// Replaces the document whose id is <paramref name="id"/> with <paramref name="edited"/>, or inserts it when
        /// <paramref name="id"/> is null. Returns the stored document.
        /// </summary>
        public static BsonDocument Save(IMongoDatabase db, string collection, BsonValue? id, BsonDocument edited)
        {
            CheckCollection(collection);
            IMongoCollection<BsonDocument> target = db.GetCollection<BsonDocument>(collection);
            if (id is null)
            {
                BsonDocument fresh = edited.DeepClone().AsBsonDocument;
                if (!fresh.Contains("_id"))
                    fresh.InsertAt(0, new BsonElement("_id", ObjectId.GenerateNewId()));
                if (target.Find(new BsonDocument("_id", fresh["_id"])).Any())
                    throw new EditRejected("duplicate-id", "A document with this _id already exists.");
                target.InsertOne(fresh);
                Journal(db, "insert", collection, fresh["_id"], null, fresh);
                return fresh;
            }
            BsonDocument before = target.Find(new BsonDocument("_id", id)).FirstOrDefault()
                ?? throw new EditRejected("not-found", "The document no longer exists.");
            BsonDocument after = PreserveTypes(before, edited).AsBsonDocument;
            if (!after.Contains("_id"))
                after.InsertAt(0, new BsonElement("_id", before["_id"]));
            else if (!after["_id"].Equals(before["_id"]))
                throw new EditRejected("id-changed", "_id cannot be changed; add a new document instead.");
            ReplaceOneResult result = target.ReplaceOne(new BsonDocument("_id", before["_id"]), after);
            if (result.MatchedCount != 1)
                throw new EditRejected("not-found", "The document no longer exists.");
            Journal(db, "update", collection, before["_id"], before, after);
            return after;
        }

        public static void Delete(IMongoDatabase db, string collection, BsonValue id)
        {
            CheckCollection(collection);
            IMongoCollection<BsonDocument> target = db.GetCollection<BsonDocument>(collection);
            BsonDocument before = target.FindOneAndDelete(new BsonDocument("_id", id))
                ?? throw new EditRejected("not-found", "The document no longer exists.");
            Journal(db, "delete", collection, before["_id"], before, null);
        }

        public static List<BsonDocument> History(IMongoDatabase db, int limit = 100)
        {
            return db.GetCollection<BsonDocument>(HistoryCollection).Find(FilterDefinition<BsonDocument>.Empty)
                .Sort(new BsonDocument("_id", -1)).Limit(Math.Clamp(limit, 1, HistoryLimit)).ToList();
        }

        /// <summary>Puts the document back as it was before the journaled change; the undo is journaled too.</summary>
        public static void Undo(IMongoDatabase db, ObjectId entryId)
        {
            IMongoCollection<BsonDocument> history = db.GetCollection<BsonDocument>(HistoryCollection);
            BsonDocument entry = history.Find(new BsonDocument("_id", entryId)).FirstOrDefault()
                ?? throw new EditRejected("not-found", "That change is no longer in the history.");
            if (entry.GetValue("action", "").ToString() == "delete-account")
                throw new EditRejected("use-backup", "An account deletion is undone by restoring the backup taken before it.");
            string collection = entry["collection"].AsString;
            CheckCollection(collection);
            BsonValue id = entry["doc_id"];
            IMongoCollection<BsonDocument> target = db.GetCollection<BsonDocument>(collection);
            BsonDocument? current = target.Find(new BsonDocument("_id", id)).FirstOrDefault();
            BsonDocument? expected = entry["after"].IsBsonDocument ? entry["after"].AsBsonDocument : null;
            if (!Equals(current, expected))
                throw new EditRejected("changed-since", "The document changed after that edit; undo the later change first.");
            BsonDocument? before = entry["before"].IsBsonDocument ? entry["before"].AsBsonDocument : null;
            if (before is null)
                target.DeleteOne(new BsonDocument("_id", id));
            else
                target.ReplaceOne(new BsonDocument("_id", id), before, new ReplaceOptions { IsUpsert = true });
            history.UpdateOne(new BsonDocument("_id", entryId), new BsonDocument("$set", new BsonDocument("undone", true)));
            Record(db, "undo", collection, id, current, before, entry.GetValue("note", BsonNull.Value) is { IsString: true } note ? note.AsString : null);
        }

        private static void Journal(IMongoDatabase db, string action, string collection, BsonValue id, BsonDocument? before, BsonDocument? after) =>
            Record(db, action, collection, id, before, after, null);

        /// <summary>
        /// Journals one change made elsewhere (the player page writes through the server's own helpers), so the history
        /// lists it and <see cref="Undo"/> can put the document back. <paramref name="note"/> says what changed.
        /// </summary>
        public static void Record(IMongoDatabase db, string action, string collection, BsonValue id, BsonDocument? before, BsonDocument? after, string? note)
        {
            IMongoCollection<BsonDocument> history = db.GetCollection<BsonDocument>(HistoryCollection);
            BsonDocument entry = new()
            {
                { "_id", ObjectId.GenerateNewId() },
                { "at", DateTime.UtcNow },
                { "action", action },
                { "collection", collection },
                { "doc_id", id },
                { "before", (BsonValue?)before ?? BsonNull.Value },
                { "after", (BsonValue?)after ?? BsonNull.Value },
            };
            if (!string.IsNullOrEmpty(note))
            {
                entry["note"] = note;
                // The kind and values let the page say the note in the player's language (ToolText).
                if (ToolText.Note(note) is { } info)
                {
                    entry["note_kind"] = info.Kind;
                    entry["note_args"] = new BsonDocument(info.Args.Select(pair => new BsonElement(pair.Key, pair.Value)));
                }
            }
            history.InsertOne(entry);
            BsonDocument? oldest = history.Find(FilterDefinition<BsonDocument>.Empty).Sort(new BsonDocument("_id", -1))
                .Skip(HistoryLimit).Limit(1).FirstOrDefault();
            if (oldest is not null)
                history.DeleteMany(new BsonDocument("_id", new BsonDocument("$lte", oldest["_id"])));
        }
    }
}
