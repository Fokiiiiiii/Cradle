using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using AscNet.Common.Database.Transfer;
using AscNet.GameServer;
using AscNet.SDKServer.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AscNet.Test
{
    internal partial class Program
    {
        private static void ValidateDbTool()
        {
            string scratch = Path.Combine(Path.GetTempPath(), "ascnet-dbtool-" + Guid.NewGuid().ToString("N"));
            string? previousToolDir = Environment.GetEnvironmentVariable("ASCNET_DB_TOOL_DIR");
            Environment.SetEnvironmentVariable("ASCNET_DB_TOOL_DIR", scratch);
            IMongoDatabase db = AscNet.Common.Common.db.Client.GetDatabase(AscNet.Common.Common.db.DatabaseNamespace.DatabaseName + "_dbtool");
            try
            {
                db.Client.DropDatabase(db.DatabaseNamespace.DatabaseName);
                ValidateDbArchiveRoundTrip(db, scratch).GetAwaiter().GetResult();
                ValidateDbArchiveRejectsDamage(db, scratch).GetAwaiter().GetResult();
                ValidateDbDocumentEditor(db);
                ValidateDbToolHttp(scratch).GetAwaiter().GetResult();
                Console.WriteLine("Database tool checks passed.");
            }
            finally
            {
                db.Client.DropDatabase(db.DatabaseNamespace.DatabaseName);
                Environment.SetEnvironmentVariable("ASCNET_DB_TOOL_DIR", previousToolDir);
                try { Directory.Delete(scratch, recursive: true); } catch (IOException) { }
            }
        }

        private static readonly string[] DbToolSampleCollections = ["accounts", "players", "inventory"];

        private static void SeedDbToolSample(IMongoDatabase db, string tag)
        {
            db.GetCollection<BsonDocument>("accounts").InsertMany(new[]
            {
                new BsonDocument { { "_id", ObjectId.GenerateNewId() }, { "uid", 1000001L }, { "username", "alice-" + tag } },
                new BsonDocument { { "_id", ObjectId.GenerateNewId() }, { "uid", 1000002L }, { "username", "bob-" + tag } },
            });
            db.GetCollection<BsonDocument>("players").InsertOne(new BsonDocument
            {
                { "_id", ObjectId.GenerateNewId() },
                { "player_data", new BsonDocument { { "Id", 1000001L }, { "Name", "アリス" + tag }, { "Level", 42L } } },
                { "small", 7 }, { "big", 5L }, { "ratio", 0.5 }, { "money", new BsonDecimal128(12.34m) },
                { "when", new BsonDateTime(new DateTime(2026, 12, 18, 1, 2, 3, DateTimeKind.Utc)) },
                { "blob", new BsonBinaryData(new byte[] { 0, 1, 2, 255 }) },
                { "list", new BsonArray { 1L, 2L, 3L } },
                { "nested", new BsonDocument("deep", new BsonDocument("value", 9)) },
            });
            db.GetCollection<BsonDocument>("inventory").InsertMany(Enumerable.Range(0, 1500).Select(i => new BsonDocument
            {
                { "_id", i }, { "uid", 1000001L }, { "Id", i }, { "Count", (long)i * 3 }, { "tag", tag },
            }));
            db.GetCollection<BsonDocument>("inventory").Indexes.CreateOne(new CreateIndexModel<BsonDocument>(
                new BsonDocument("uid", 1), new CreateIndexOptions { Name = "uid_1", Unique = false }));
        }

        private static Dictionary<string, List<byte[]>> DbToolSnapshot(IMongoDatabase db)
        {
            Dictionary<string, List<byte[]>> snapshot = new();
            foreach (string name in DatabaseArchive.TransferableCollectionsAsync(db).GetAwaiter().GetResult())
                snapshot[name] = db.GetCollection<BsonDocument>(name).Find(new BsonDocument()).Sort(new BsonDocument("_id", 1)).ToList()
                    .Select(d => d.ToBson()).ToList();
            return snapshot;
        }

        private static void AssertSameSnapshot(Dictionary<string, List<byte[]>> expected, Dictionary<string, List<byte[]>> actual, string name)
        {
            AssertEqual(string.Join(",", expected.Keys.OrderBy(k => k, StringComparer.Ordinal)),
                string.Join(",", actual.Keys.OrderBy(k => k, StringComparer.Ordinal)), name + ": collections");
            foreach ((string collection, List<byte[]> docs) in expected)
            {
                AssertEqual(docs.Count, actual[collection].Count, $"{name}: {collection} count");
                for (int i = 0; i < docs.Count; i++)
                    AssertEqual(true, docs[i].AsSpan().SequenceEqual(actual[collection][i]), $"{name}: {collection}[{i}] bytes");
            }
        }

        private static async Task ValidateDbArchiveRoundTrip(IMongoDatabase db, string scratch)
        {
            SeedDbToolSample(db, "a");
            db.GetCollection<BsonDocument>(DocumentEditor.HistoryCollection).InsertOne(new BsonDocument("_id", "local-history"));
            Dictionary<string, List<byte[]>> original = DbToolSnapshot(db);

            string first = Path.Combine(scratch, "first.ildb");
            string second = Path.Combine(scratch, "second.ildb");
            ArchiveManifest manifest = await DatabaseArchive.ExportToFileAsync(db, first);
            ArchiveManifest again = await DatabaseArchive.ExportToFileAsync(db, second);
            AssertEqual(string.Join(",", DbToolSampleCollections.OrderBy(c => c, StringComparer.Ordinal)),
                string.Join(",", manifest.Collections.Select(c => c.Name)), "export names the save's collections, not local tooling");
            AssertEqual(1503L, manifest.DocumentCount, "export counts every document");
            AssertEqual(string.Join(",", manifest.Collections.Select(c => c.Sha256)), string.Join(",", again.Collections.Select(c => c.Sha256)),
                "two exports of the same data hash the same");
            AssertEqual(1, manifest.Collections.Single(c => c.Name == "inventory").Indexes.Count, "export keeps the secondary index");
            AssertEqual(1503L, DatabaseArchive.Verify(first).DocumentCount, "verify reads the export");

            // Change the save in every way an import has to undo.
            db.GetCollection<BsonDocument>("players").UpdateMany(new BsonDocument(), new BsonDocument("$set", new BsonDocument("big", 99L)));
            db.GetCollection<BsonDocument>("inventory").DeleteMany(new BsonDocument("_id", new BsonDocument("$lt", 700)));
            db.GetCollection<BsonDocument>("accounts").InsertOne(new BsonDocument("uid", 1000003L));
            db.GetCollection<BsonDocument>("stray_collection").InsertOne(new BsonDocument("x", 1));
            Dictionary<string, List<byte[]>> changed = DbToolSnapshot(db);

            string backups = Path.Combine(scratch, "backups");
            ImportResult result = await DatabaseArchive.ImportAsync(db, first, backups);
            AssertSameSnapshot(original, DbToolSnapshot(db), "import restores the archive exactly");
            AssertEqual("stray_collection", string.Join(",", result.DroppedCollections), "import drops collections the archive does not have");
            AssertEqual(1L, db.GetCollection<BsonDocument>(DocumentEditor.HistoryCollection).CountDocuments(new BsonDocument()),
                "import keeps this machine's tooling collections");
            List<string> indexNames = db.GetCollection<BsonDocument>("inventory").Indexes.List().ToList().Select(i => i["name"].AsString).ToList();
            AssertEqual(true, indexNames.Contains("uid_1"), "import recreates the secondary index");
            List<string> leftovers = db.ListCollectionNames().ToList().Where(n => n.StartsWith(DatabaseArchive.StagingPrefix, StringComparison.Ordinal)).ToList();
            AssertEqual(0, leftovers.Count, "import leaves no staging collections");

            AssertEqual(true, result.BackupPath is not null && File.Exists(result.BackupPath), "import backs the old data up first");
            List<BackupInfo> listed = DatabaseBackups.List(backups);
            AssertEqual(1, listed.Count, "the backup is listed");
            AssertEqual("before-import", listed[0].Reason, "the backup says why it was made");
            await DatabaseArchive.ImportAsync(db, result.BackupPath!, null);
            AssertSameSnapshot(changed, DbToolSnapshot(db), "the automatic backup undoes the import");

            // Empty collections survive the trip too.
            db.GetCollection<BsonDocument>("stray_collection").DeleteMany(new BsonDocument());
            string withEmpty = Path.Combine(scratch, "empty.ildb");
            await DatabaseArchive.ExportToFileAsync(db, withEmpty);
            db.DropCollection("stray_collection");
            await DatabaseArchive.ImportAsync(db, withEmpty, null);
            AssertEqual(true, db.ListCollectionNames().ToList().Contains("stray_collection"), "an empty collection is imported");

            db.Client.DropDatabase(db.DatabaseNamespace.DatabaseName);
        }

        private static async Task ValidateDbArchiveRejectsDamage(IMongoDatabase db, string scratch)
        {
            SeedDbToolSample(db, "b");
            string good = Path.Combine(scratch, "good.ildb");
            await DatabaseArchive.ExportToFileAsync(db, good);
            Dictionary<string, List<byte[]>> before = DbToolSnapshot(db);

            void Expect(string path, string name)
            {
                bool threw = false;
                try
                {
                    DatabaseArchive.ImportAsync(db, path, Path.Combine(scratch, "unused-backups")).GetAwaiter().GetResult();
                }
                catch (ArchiveException)
                {
                    threw = true;
                }
                AssertEqual(true, threw, name + " is refused");
                AssertSameSnapshot(before, DbToolSnapshot(db), name + " leaves the database alone");
                AssertEqual(false, Directory.Exists(Path.Combine(scratch, "unused-backups")), name + " is refused before any backup");
            }

            string notZip = Path.Combine(scratch, "not.ildb");
            File.WriteAllText(notZip, "hello");
            Expect(notZip, "a file that is not a zip");

            string tampered = Path.Combine(scratch, "tampered.ildb");
            RewriteArchive(good, tampered, (name, data) =>
            {
                if (name == "collections/players.bson")
                    data[^2] ^= 0x01;
                return data;
            });
            Expect(tampered, "a changed byte");

            string badName = Path.Combine(scratch, "badname.ildb");
            RewriteArchive(good, badName, (name, data) => name == DatabaseArchive.ManifestEntry
                ? Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(data).Replace("\"accounts\"", "\"system.users\""))
                : data);
            Expect(badName, "a manifest naming a system collection");

            string newer = Path.Combine(scratch, "newer.ildb");
            RewriteArchive(good, newer, (name, data) => name == DatabaseArchive.ManifestEntry
                ? Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(data).Replace("\"version\": 1", "\"version\": 99"))
                : data);
            Expect(newer, "a newer format");

            // Hashes that match but data the database refuses: staging fails and nothing is swapped in.
            IMongoDatabase other = db.Client.GetDatabase(db.DatabaseNamespace.DatabaseName + "_dup");
            try
            {
                other.GetCollection<BsonDocument>("accounts").InsertMany(new[] { new BsonDocument("_id", 1), new BsonDocument("_id", 2) });
                string dupSource = Path.Combine(scratch, "dup-source.ildb");
                await DatabaseArchive.ExportToFileAsync(other, dupSource);
                byte[] one = new BsonDocument("_id", 1).ToBson();
                string duplicate = Path.Combine(scratch, "dup.ildb");
                RewriteArchive(dupSource, duplicate, (name, data) => name == "collections/accounts.bson" ? one.Concat(one).ToArray() : data, fixManifest: true);
                bool threw = false;
                try
                {
                    await DatabaseArchive.ImportAsync(db, duplicate, null);
                }
                catch (MongoException)
                {
                    threw = true;
                }
                AssertEqual(true, threw, "duplicate ids fail while staging");
                AssertSameSnapshot(before, DbToolSnapshot(db), "a staging failure leaves the database alone");
                AssertEqual(0, db.ListCollectionNames().ToList().Count(n => n.StartsWith(DatabaseArchive.StagingPrefix, StringComparison.Ordinal)),
                    "a staging failure cleans up");
            }
            finally
            {
                db.Client.DropDatabase(other.DatabaseNamespace.DatabaseName);
            }
            db.Client.DropDatabase(db.DatabaseNamespace.DatabaseName);
        }

        private static void RewriteArchive(string source, string target, Func<string, byte[], byte[]> change, bool fixManifest = false)
        {
            Dictionary<string, byte[]> entries = new();
            using (ZipArchive input = ZipFile.OpenRead(source))
                foreach (ZipArchiveEntry entry in input.Entries)
                {
                    using MemoryStream copy = new();
                    using (Stream s = entry.Open())
                        s.CopyTo(copy);
                    entries[entry.FullName] = change(entry.FullName, copy.ToArray());
                }
            if (fixManifest)
            {
                JsonNode manifest = JsonNode.Parse(entries[DatabaseArchive.ManifestEntry])!;
                foreach (JsonNode? collection in manifest["collections"]!.AsArray())
                {
                    byte[] data = entries["collections/" + collection!["name"]!.GetValue<string>() + ".bson"];
                    collection["bytes"] = data.Length;
                    collection["sha256"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).ToLowerInvariant();
                    int count = 0;
                    for (int at = 0; at < data.Length; at += BitConverter.ToInt32(data, at))
                        count++;
                    collection["count"] = count;
                }
                entries[DatabaseArchive.ManifestEntry] = Encoding.UTF8.GetBytes(manifest.ToJsonString());
            }
            using ZipArchive output = ZipFile.Open(target, ZipArchiveMode.Create);
            foreach ((string name, byte[] data) in entries)
            {
                using Stream s = output.CreateEntry(name).Open();
                s.Write(data);
            }
        }

        private static void ValidateDbDocumentEditor(IMongoDatabase db)
        {
            SeedDbToolSample(db, "c");
            BsonDocument player = db.GetCollection<BsonDocument>("players").Find(new BsonDocument()).First();
            string json = DocumentEditor.ToJson(player, indent: true);
            AssertEqual(true, json.Contains("\"big\" : 5,") || json.Contains("\"big\" : 5\n"), "relaxed JSON shows an Int64 as a plain number");

            BsonDocument edited = DocumentEditor.ParseDocument(json.Replace("\"big\" : 5", "\"big\" : 6").Replace("\"small\" : 7", "\"small\" : 8"));
            BsonDocument saved = DocumentEditor.Save(db, "players", player["_id"], edited);
            BsonDocument stored = db.GetCollection<BsonDocument>("players").Find(new BsonDocument("_id", player["_id"])).First();
            AssertEqual(BsonType.Int64, stored["big"].BsonType, "an edited Int64 stays Int64");
            AssertEqual(6L, stored["big"].AsInt64, "the edit is saved");
            AssertEqual(BsonType.Int32, stored["small"].BsonType, "an edited Int32 stays Int32");
            AssertEqual(BsonType.Int64, stored["player_data"]["Level"].BsonType, "nested Int64 fields keep their type");
            AssertEqual(BsonType.Int64, stored["list"][2].BsonType, "array items keep their type");
            AssertEqual(BsonType.Decimal128, stored["money"].BsonType, "Decimal128 keeps its type");
            AssertEqual(BsonType.DateTime, stored["when"].BsonType, "dates keep their type");
            AssertEqual(BsonType.Binary, stored["blob"].BsonType, "binary keeps its type");
            AssertEqual(true, stored.Equals(saved), "Save returns what was stored");

            BsonValue widened = DocumentEditor.PreserveTypes(new BsonInt32(1), new BsonInt64(5_000_000_000));
            AssertEqual(BsonType.Int64, widened.BsonType, "a number too big for Int32 is not truncated");
            AssertEqual(BsonType.String, DocumentEditor.PreserveTypes(new BsonInt32(1), new BsonString("x")).BsonType,
                "a value changed to another kind keeps the new kind");

            bool rejected = false;
            try
            {
                BsonDocument moved = stored.DeepClone().AsBsonDocument;
                moved["_id"] = ObjectId.GenerateNewId();
                DocumentEditor.Save(db, "players", player["_id"], moved);
            }
            catch (EditRejected ex) when (ex.Code == "id-changed")
            {
                rejected = true;
            }
            AssertEqual(true, rejected, "an edit cannot change _id");

            foreach (string forbidden in new[] { "system.users", "dbtool_access", "__import_players", "../x" })
            {
                bool refused = false;
                try
                {
                    DocumentEditor.Get(db, forbidden, 1);
                }
                catch (EditRejected)
                {
                    refused = true;
                }
                AssertEqual(true, refused, $"'{forbidden}' is not editable");
            }

            BsonDocument added = DocumentEditor.Save(db, "accounts", null, DocumentEditor.ParseDocument("{\"uid\": 1000009, \"username\": \"new\"}"));
            AssertEqual(BsonType.ObjectId, added["_id"].BsonType, "a new document gets an ObjectId");
            DocumentEditor.Delete(db, "inventory", 5);
            AssertEqual(0L, db.GetCollection<BsonDocument>("inventory").CountDocuments(new BsonDocument("_id", 5)), "delete removes the document");

            List<BsonDocument> history = DocumentEditor.History(db);
            AssertEqual("delete,insert,update", string.Join(",", history.Select(h => h["action"].AsString)), "each write is journaled, newest first");

            DocumentEditor.Undo(db, history[0]["_id"].AsObjectId);
            AssertEqual(1L, db.GetCollection<BsonDocument>("inventory").CountDocuments(new BsonDocument("_id", 5)), "undo puts a deleted document back");
            DocumentEditor.Undo(db, history[1]["_id"].AsObjectId);
            AssertEqual(0L, db.GetCollection<BsonDocument>("accounts").CountDocuments(new BsonDocument("_id", added["_id"])), "undo removes an added document");

            // An undo must not silently throw away a later edit.
            DocumentEditor.Save(db, "players", player["_id"], DocumentEditor.ParseDocument(DocumentEditor.ToJson(stored).Replace("\"big\" : 6", "\"big\" : 7")));
            bool blocked = false;
            try
            {
                DocumentEditor.Undo(db, history[2]["_id"].AsObjectId);
            }
            catch (EditRejected ex) when (ex.Code == "changed-since")
            {
                blocked = true;
            }
            AssertEqual(true, blocked, "undo refuses when the document changed again");
            AssertEqual(7L, db.GetCollection<BsonDocument>("players").Find(new BsonDocument("_id", player["_id"])).First()["big"].AsInt64,
                "the later edit is kept");
            DocumentEditor.Undo(db, DocumentEditor.History(db)[0]["_id"].AsObjectId);
            DocumentEditor.Undo(db, history[2]["_id"].AsObjectId);
            AssertEqual(5L, db.GetCollection<BsonDocument>("players").Find(new BsonDocument("_id", player["_id"])).First()["big"].AsInt64,
                "undoing newest first gets back to the start");
            AssertEqual(BsonType.Int64, db.GetCollection<BsonDocument>("players").Find(new BsonDocument("_id", player["_id"])).First()["big"].BsonType,
                "undo restores the exact original");

            db.Client.DropDatabase(db.DatabaseNamespace.DatabaseName);
        }

        private static async Task ValidateDbToolHttp(string scratch)
        {
            IMongoDatabase db = AscNet.Common.Common.db;
            string collection = "dbtool_http_" + Guid.NewGuid().ToString("N")[..8];
            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = ["--urls", "http://127.0.0.1:0"] });
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            await using WebApplication app = builder.Build();
            DbToolController.Register(app);
            await app.StartAsync();
            try
            {
                string token = DbToolAccess.Start(db, 0);
                AssertEqual(true, File.Exists(Path.Combine(scratch, DbToolAccess.TokenFileName)), "the token file is written for the PC launcher");
                AssertEqual(token, db.GetCollection<BsonDocument>(DbToolAccess.Collection).Find(new BsonDocument("_id", DbToolAccess.RecordId)).First()["token"].AsString,
                    "the token is recorded for the Android launcher");
                using HttpClient anonymous = new() { BaseAddress = new Uri(BoundAddress(app)) };
                using HttpClient client = new() { BaseAddress = new Uri(BoundAddress(app)) };
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                HttpResponseMessage page = await anonymous.GetAsync("/dbtool/");
                AssertEqual(HttpStatusCode.OK, page.StatusCode, "the page itself loads: " + await page.Content.ReadAsStringAsync());
                AssertEqual(HttpStatusCode.OK, (await anonymous.GetAsync("/dbtool/app.js")).StatusCode, "the script loads");
                AssertEqual(HttpStatusCode.Forbidden, (await anonymous.GetAsync("/dbtool/api/status")).StatusCode, "the API needs the token");
                using (HttpClient wrong = new() { BaseAddress = new Uri(BoundAddress(app)) })
                {
                    wrong.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new string('0', token.Length));
                    AssertEqual(HttpStatusCode.Forbidden, (await wrong.GetAsync("/dbtool/api/status")).StatusCode, "a wrong token is refused");
                }
                using (HttpRequestMessage rebound = new(HttpMethod.Get, "/dbtool/api/status"))
                {
                    rebound.Headers.Host = "attacker.example";
                    rebound.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    AssertEqual(HttpStatusCode.Forbidden, (await client.SendAsync(rebound)).StatusCode, "another host name is refused");
                }
                HttpResponseMessage statusResponse = await client.GetAsync("/dbtool/api/status");
                AssertEqual(HttpStatusCode.OK, statusResponse.StatusCode, "the API answers with the token");
                AssertEqual(false, statusResponse.Headers.Contains("Access-Control-Allow-Origin"), "no CORS header is sent");

                JsonNode saved = await PostJson(client, "/dbtool/api/doc", new JsonObject { ["c"] = collection, ["json"] = "{\"_id\": 1, \"n\": 1}" });
                AssertEqual("1", saved["id"]!.GetValue<string>(), "a document is added over HTTP");
                JsonNode listed = JsonNode.Parse(await client.GetStringAsync($"/dbtool/api/docs?c={collection}&filter={Uri.EscapeDataString("{\"n\":1}")}"))!;
                AssertEqual(1L, listed["total"]!.GetValue<long>(), "the filter finds it");
                HttpResponseMessage js = await client.GetAsync($"/dbtool/api/docs?c={collection}&filter={Uri.EscapeDataString("{\"$where\":\"1\"}")}");
                AssertEqual(HttpStatusCode.BadRequest, js.StatusCode, "server-side JavaScript in a filter is refused");

                HttpResponseMessage export = await client.GetAsync("/dbtool/api/export");
                AssertEqual(HttpStatusCode.OK, export.StatusCode, "export streams an archive");
                string exported = Path.Combine(scratch, "http.ildb");
                await File.WriteAllBytesAsync(exported, await export.Content.ReadAsByteArrayAsync());
                AssertEqual(true, DatabaseArchive.Verify(exported).Collections.Any(c => c.Name == collection), "the streamed archive verifies");

                HttpResponseMessage garbage = await client.PostAsync("/dbtool/api/import", new ByteArrayContent(Encoding.UTF8.GetBytes("nope")));
                AssertEqual(HttpStatusCode.BadRequest, garbage.StatusCode, "a broken upload is refused");
                AssertEqual(false, DbMaintenance.BlocksGame, "a refused upload never closes the game");

                // Importing the export puts the same data back, so the shared test database is unchanged by this step.
                HttpResponseMessage imported = await client.PostAsync("/dbtool/api/import", new ByteArrayContent(await File.ReadAllBytesAsync(exported)));
                AssertEqual(HttpStatusCode.OK, imported.StatusCode, "a valid upload is imported");
                AssertEqual(true, DbMaintenance.RestartRequired && DbMaintenance.BlocksGame, "after an import the game stays closed until restart");
                HttpResponseMessage afterImport = await client.PostAsync("/dbtool/api/doc",
                    new StringContent(new JsonObject { ["c"] = collection, ["json"] = "{\"_id\": 2}" }.ToJsonString(), Encoding.UTF8, "application/json"));
                AssertEqual(HttpStatusCode.Conflict, afterImport.StatusCode, "no more writes until the restart");
                AssertEqual(1, DatabaseBackups.List(DatabaseBackups.DefaultDirectory).Count(b => b.Reason == "before-import"), "the HTTP import made a backup");
                AssertEqual(0, Server.Instance.Sessions.Count, "no game session was involved");
            }
            finally
            {
                DbToolAccess.Stop(db);
                db.DropCollection(collection);
                await app.StopAsync();
            }
        }

        private static async Task<JsonNode> PostJson(HttpClient client, string path, JsonObject body)
        {
            HttpResponseMessage response = await client.PostAsync(path, new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
            string text = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                throw new InvalidDataException($"{path}: {(int)response.StatusCode} {text}");
            return JsonNode.Parse(text)!;
        }
    }
}
