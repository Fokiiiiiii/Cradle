using System.Collections;
using System.Diagnostics;
using System.Net.Sockets;
using System.Reflection;
using AscNet.Common.Database;
using AscNet.Common.MsgPack;
using AscNet.Common.Util;
using AscNet.GameServer;
using AscNet.GameServer.Game;
using MessagePack;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace AscNet.Test;

internal partial class Program
{
    /// <summary>Audit tool: random but plausible requests against a built player, then logins with damaged save data.</summary>
    private sealed class DeepFuzz
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private readonly Random random;
        private readonly bool hostile;
        private readonly Dictionary<string, (int Count, string Sample)> findings = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Type> dtoTypes = new(StringComparer.Ordinal);
        private readonly List<(Type Row, string Key, MethodInfo Parse)> tables = [];
        private readonly Dictionary<Type, long[]> tableIds = [];
        private readonly Dictionary<string, long[]> columnIds = new(StringComparer.OrdinalIgnoreCase);
        private static readonly MethodInfo DoLoginMethod = typeof(Session).Assembly.GetType("AscNet.GameServer.Handlers.AccountModule", true)!
            .GetMethod("DoLogin", Any, [typeof(Session)])!;
        private static readonly MethodInfo DispatchMethod = typeof(Session).GetMethod("InvokeRequestHandler", Any)!;
        private long[] requestIds = [];
        private int serial;

        public DeepFuzz(int seed, bool hostile)
        {
            random = new Random(seed);
            this.hostile = hostile;
            PacketFactory.LoadPacketHandlers();
            foreach (Assembly asm in new[] { typeof(Player).Assembly, typeof(Session).Assembly })
                foreach (Type t in asm.GetTypes())
                    if (t.IsClass && !t.IsAbstract && t.IsDefined(typeof(MessagePackObjectAttribute), false))
                        dtoTypes.TryAdd(t.Name, t);
            MethodInfo parse = typeof(TableReaderV2).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m => m.Name == "Parse" && m.GetParameters().Length == 0);
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name!.StartsWith("AscNet", StringComparison.Ordinal)))
                foreach (Type t in asm.GetTypes())
                    if (t.IsClass && !t.IsAbstract && typeof(ITable).IsAssignableFrom(t) && t.Namespace?.StartsWith("AscNet.Table", StringComparison.Ordinal) == true)
                        tables.Add((t, t.FullName!.ToLowerInvariant(), parse.MakeGenericMethod(t)));
            Console.WriteLine($"deep-fuzz: {PacketFactory.ReqHandlers.Count} handlers, {dtoTypes.Count} DTOs, {tables.Count} tables");
        }

        private static string[] Tokens(string name)
        {
            List<string> tokens = [];
            int start = 0;
            for (int i = 1; i <= name.Length; i++)
                if (i == name.Length || (char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])))
                {
                    tokens.Add(name[start..i].ToLowerInvariant());
                    start = i;
                }
            return tokens.Where(t => t.Length >= 4 && t is not ("request" or "select" or "get" or "open" or "data" or "info" or "list" or "single" or "reward" or "enter")).ToArray();
        }

        private long[] IdsOf((Type Row, string Key, MethodInfo Parse) table)
        {
            if (tableIds.TryGetValue(table.Row, out long[]? ids))
                return ids;
            try
            {
                PropertyInfo? id = table.Row.GetProperty("Id") ?? table.Row.GetProperties().FirstOrDefault(p => p.PropertyType == typeof(int) || p.PropertyType == typeof(int?));
                ids = id is null ? [] : ((IEnumerable)table.Parse.Invoke(null, null)!).Cast<object>()
                    .Select(row => id.GetValue(row)).Where(v => v is not null).Select(v => { try { return Convert.ToInt64(v); } catch { return 0L; } }).Distinct().ToArray();
            }
            catch { ids = []; }
            return tableIds[table.Row] = ids;
        }

        private long[] IdsFor(string name)
        {
            string trimmed = name.TrimEnd('s');
            if (columnIds.TryGetValue(trimmed, out long[]? ids))
                return ids;
            string stem = trimmed.EndsWith("Id", StringComparison.OrdinalIgnoreCase) ? trimmed[..^2].ToLowerInvariant() : trimmed.ToLowerInvariant();
            ids = stem.Length < 3 ? [] : tables.Where(t => t.Row.Name.Equals(stem + "table", StringComparison.OrdinalIgnoreCase)).Take(6).SelectMany(IdsOf).Distinct().ToArray();
            return columnIds[trimmed] = ids;
        }

        private long PickNumber(string name, Session session)
        {
            int roll = random.Next(100);
            if (hostile && roll < 25)
                return random.Next(6) switch { 0 => -1, 1 => int.MaxValue, 2 => int.MinValue, 3 => 0, 4 => 100_000, _ => -random.Next(1000) };
            string lower = name.ToLowerInvariant();
            if (roll < 70)
            {
                if (lower.Contains("character") || lower.Contains("char")) { var l = session.character.Characters; if (l.Count > 0) return l[random.Next(l.Count)].Id; }
                if (lower.Contains("equip") || lower.Contains("chip") || lower.Contains("weapon")) { var l = session.character.Equips; if (l.Count > 0) return l[random.Next(l.Count)].Id; }
                if (lower.Contains("partner")) { var l = session.character.Partners; if (l.Count > 0) return l[random.Next(l.Count)].Id; }
                if (lower.Contains("item")) { var l = session.inventory.Items; if (l.Count > 0) return l[random.Next(l.Count)].Id; }
                long[] ids = IdsFor(name);
                if (ids.Length > 0) return ids[random.Next(ids.Length)];
            }
            if (roll < 88 && requestIds.Length > 0 && (lower.EndsWith("id") || lower.EndsWith("ids") || random.Next(3) == 0))
                return requestIds[random.Next(requestIds.Length)];
            return random.Next(6);
        }

        private object? Make(Type t, string name, Session session, int depth)
        {
            Type type = Nullable.GetUnderlyingType(t) ?? t;
            if (type != t && random.Next(4) == 0) return null;
            if (type == typeof(bool)) return random.Next(2) == 0;
            if (type.IsEnum) { Array values = Enum.GetValues(type); return values.Length == 0 ? Activator.CreateInstance(type) : values.GetValue(random.Next(values.Length)); }
            if (type == typeof(string)) return random.Next(6) switch { 0 => null, 1 => "", 2 => "テスト", 3 => "1", 4 => new string('x', hostile ? 5000 : 12), _ => "abc" };
            if (type == typeof(float)) return (float)random.Next(100);
            if (type == typeof(double)) return (double)random.Next(100);
            if (type.IsPrimitive)
            {
                long v = PickNumber(name, session);
                try { return Convert.ChangeType(v, type); } catch { return Convert.ChangeType(0, type); }
            }
            if (type == typeof(object)) return (int)Math.Clamp(PickNumber(name, session), int.MinValue, int.MaxValue);
            if (depth > 4) return null;
            if (random.Next(10) == 0) return null; // the client's encoder writes an empty table as nil
            if (type.IsArray)
            {
                Array array = Array.CreateInstance(type.GetElementType()!, random.Next(5));
                for (int i = 0; i < array.Length; i++) { object? v = Make(type.GetElementType()!, name, session, depth + 1); if (v is not null) array.SetValue(v, i); }
                return array;
            }
            if (type.IsGenericType && typeof(IDictionary).IsAssignableFrom(type))
            {
                IDictionary dict = (IDictionary)Activator.CreateInstance(type)!;
                Type[] args = type.GetGenericArguments();
                for (int i = random.Next(4); i > 0; i--) { object? k = Make(args[0], random.Next(2) == 0 ? name : "Pos", session, depth + 1); if (k is not null) dict[k] = Make(args[1], name, session, depth + 1); }
                return dict;
            }
            if (type.IsGenericType && typeof(IList).IsAssignableFrom(type))
            {
                IList list = (IList)Activator.CreateInstance(type)!;
                Type element = type.GetGenericArguments()[0];
                for (int i = random.Next(5); i > 0; i--) { object? v = Make(element, name, session, depth + 1); if (v is not null || !element.IsValueType) list.Add(v); }
                return list;
            }
            if (type.IsClass && type.GetConstructor(Type.EmptyTypes) is not null && type.Namespace?.StartsWith("AscNet", StringComparison.Ordinal) == true)
            {
                object instance = Activator.CreateInstance(type)!;
                foreach (PropertyInfo p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    if (p.CanWrite && p.GetIndexParameters().Length == 0)
                        try { p.SetValue(instance, Make(p.PropertyType, p.Name, session, depth + 1)); } catch { }
                foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (!f.IsInitOnly)
                        try { f.SetValue(instance, Make(f.FieldType, f.Name, session, depth + 1)); } catch { }
                return instance;
            }
            return null;
        }

        private void Record(string stage, string what, Exception ex)
        {
            while (ex is TargetInvocationException { InnerException: { } inner }) ex = inner;
            if (ex is AggregateException { InnerException: { } first }) ex = first;
            string[] frames = new StackTrace(ex, true).GetFrames()
                .Where(f => f.GetMethod()?.DeclaringType?.FullName?.StartsWith("AscNet.", StringComparison.Ordinal) == true && f.GetMethod()!.DeclaringType!.FullName!.Contains("Program") == false)
                .Select(f => $"{f.GetMethod()!.DeclaringType!.Name}.{f.GetMethod()!.Name}@{Path.GetFileName(f.GetFileName())}:{f.GetFileLineNumber()}")
                .Take(3).ToArray();
            string message = ex.Message.Length > 160 ? ex.Message[..160] : ex.Message;
            string key = $"{stage} {ex.GetType().Name}{(ex is AscNet.Common.ServerCodeException c ? "(" + c.Code + ")" : "")} {string.Join(" < ", frames)} :: {(ex is AscNet.Common.ServerCodeException ? "" : message.ReplaceLineEndings(" "))}";
            (int count, string sample) = findings.GetValueOrDefault(key, (0, what.Length > 700 ? what[..700] : what));
            findings[key] = (count + 1, sample);
        }

        public Session Open(Player player, Character character, Stage stage, Inventory inventory)
        {
            Session session = new($"deep-fuzz-{++serial}", new TcpClient());
            session.MarkHandshaken("4.9.0", "4.9.0");
            session.Authenticate(player, character, stage, inventory);
            return session;
        }

        public Session Load(long uid)
        {
            Player player = Player.collection.Find(x => x.PlayerData.Id == uid).Single();
            return Open(player, Character.FromUid(uid, player.GatherRewards), Stage.FromUid(uid), Inventory.FromUid(uid));
        }

        public static void Login(Session session)
        {
            try { DoLoginMethod.Invoke(null, [session]); }
            catch (TargetInvocationException ex) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException!).Throw(); }
        }

        public void Requests(long uid, int perHandler, Func<string, bool> filter)
        {
            Session session = Load(uid);
            try { Login(session); } catch (Exception ex) { Record("LOGIN-START", uid.ToString(), ex); }
            (byte[] P, byte[] C, byte[] S, byte[] I) good = Snapshot(session);
            HashSet<string> skip = ["HandshakeRequest", "LoginRequest", "ReconnectRequest", "LogoutRequest", "KickOutRequest"];
            Dictionary<string, int> ok = [];
            int packet = 1000;
            foreach ((string name, RequestPacketHandlerDelegate handler) in PacketFactory.ReqHandlers.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (skip.Contains(name) || !filter(name)) continue;
                dtoTypes.TryGetValue(name, out Type? dto);
                string[] tokens = Tokens(name);
                requestIds = tables.Select(t => (t, Score: tokens.Count(token => t.Key.Contains(token)))).Where(x => x.Score > 0)
                    .OrderByDescending(x => x.Score).ThenBy(x => x.t.Key.Length).Take(8).SelectMany(x => IdsOf(x.t).Take(400)).Distinct().ToArray();
                bool lastOk = false;
                session.ResponseObserver = r =>
                {
                    object? code = r.GetType().GetProperty("Code")?.GetValue(r) ?? r.GetType().GetField("Code")?.GetValue(r);
                    lastOk = code is null || Convert.ToInt64(code) == 0;
                };
                var dispatch = DispatchMethod.CreateDelegate<Action<RequestPacketHandlerDelegate, Packet.Request>>(session);
                List<string> sent = [];
                for (int i = 0; i < (dto is null || (dto.GetProperties().Length == 0 && dto.GetFields().Length == 0) ? 3 : perHandler); i++)
                {
                    object? body = dto is null ? null : Make(dto, name, session, 0);
                    byte[] content;
                    try { content = body is null ? [0xC0] : MessagePackSerializer.Serialize(body.GetType(), body); } catch { continue; }
                    string sample = name + " " + MessagePackSerializer.ConvertToJson(content);
                    sent.Add(sample);
                    lastOk = false;
                    long started = Stopwatch.GetTimestamp();
                    try { dispatch(handler, new Packet.Request { Id = ++packet, Name = name, Content = content }); }
                    catch (Exception ex) { Record("REQUEST", sample, ex); }
                    if (lastOk) ok[name] = ok.GetValueOrDefault(name) + 1;
                    double ms = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                    if (ms > 3000) Record("SLOW", sample, new TimeoutException($"slow {name}"));
                }
                try
                {
                    session.Save();
                    Session again = Load(uid);
                    Login(again);
                    good = Snapshot(again);
                    session = again;
                }
                catch (Exception ex)
                {
                    Record("LOGIN-AFTER", string.Join(" | ", sent.TakeLast(6)), ex);
                    Restore(good);
                    session = Load(uid);
                    try { Login(session); } catch (Exception again) { Record("LOGIN-RESTORED", name, again); }
                }
            }
            Console.WriteLine($"deep-fuzz: {ok.Count} handlers answered success at least once; {ok.Values.Sum()} successes");
        }

        private static (byte[], byte[], byte[], byte[]) Snapshot(Session s) => (s.player.ToBson(), s.character.ToBson(), s.stage.ToBson(), s.inventory.ToBson());

        private static void Restore((byte[] P, byte[] C, byte[] S, byte[] I) d)
        {
            void Put<T>(IMongoCollection<T> into, byte[] raw)
            {
                BsonDocument doc = BsonSerializer.Deserialize<BsonDocument>(raw);
                into.Database.GetCollection<BsonDocument>(into.CollectionNamespace.CollectionName)
                    .ReplaceOne(new BsonDocument("_id", doc["_id"]), doc, new ReplaceOptions { IsUpsert = true });
            }
            Put(Player.collection, d.P); Put(Character.collection, d.C); Put(Stage.collection, d.S); Put(Inventory.collection, d.I);
        }

        /// <summary>One damaged value per login, for every distinct field of the four save documents.</summary>
        public void DamagedLogins(long uid, int shard, int shards)
        {
            Session source = Load(uid);
            Login(source);
            (byte[] P, byte[] C, byte[] S, byte[] I) = Snapshot(source);
            byte[][] raw = [P, C, S, I];
            int done = 0, index = 0;
            using MongoCollectionOverride noWrites = MongoCollectionOverride.InstallForShopCompatibility();
            try { Login(Decode(raw)); } catch (Exception ex) { Record("DAMAGED-BASE", "", ex); }
            for (int d = 0; d < 4; d++)
            {
                BsonDocument document = BsonSerializer.Deserialize<BsonDocument>(raw[d]);
                HashSet<string> seen = [];
                List<(string Path, Func<BsonDocument, (BsonValue Parent, object Key)> Locate, BsonValue Value)> leaves = [];
                Walk(document, "", r => r, leaves, seen);
                Console.WriteLine($"deep-fuzz: document {d}: {leaves.Count} distinct fields");
                foreach (var leaf in leaves)
                {
                    if (leaf.Path is "/_id" or "/uid" or "/token") continue;
                    foreach ((string label, Func<BsonValue, BsonValue?> change) in Changes(leaf.Value))
                    {
                        if (index++ % shards != shard) continue;
                        BsonDocument copy = BsonSerializer.Deserialize<BsonDocument>(raw[d]);
                        (BsonValue parent, object key) = leaf.Locate(copy);
                        BsonValue current = key is int n ? parent.AsBsonArray[n] : parent.AsBsonDocument[(string)key];
                        BsonValue? next = change(current);
                        if (next is null) continue;
                        if (key is int m) parent.AsBsonArray[m] = next; else parent.AsBsonDocument[(string)key] = next;
                        byte[][] damaged = [.. raw];
                        damaged[d] = copy.ToBson();
                        string sample = $"doc{d} {leaf.Path} {label}";
                        Session session;
                        try { session = Decode(damaged); }
                        catch (Exception ex) { Record("DAMAGED-DECODE", sample, ex); continue; }
                        try { Login(session); }
                        catch (Exception ex) { Record("DAMAGED-LOGIN", sample, ex); }
                        done++;
                    }
                }
            }
            Console.WriteLine($"deep-fuzz: {done} damaged logins");
        }

        private Session Decode(byte[][] raw) => Open(BsonSerializer.Deserialize<Player>(raw[0]), BsonSerializer.Deserialize<Character>(raw[1]),
            BsonSerializer.Deserialize<Stage>(raw[2]), BsonSerializer.Deserialize<Inventory>(raw[3]));

        private static IEnumerable<(string, Func<BsonValue, BsonValue?>)> Changes(BsonValue value)
        {
            if (value.IsInt32)
            {
                yield return ("=0", _ => new BsonInt32(0));
                yield return ("=-1", _ => new BsonInt32(-1));
                yield return ("=max", _ => new BsonInt32(int.MaxValue));
                yield return ("+7777", v => new BsonInt32(v.AsInt32 < 1_000_000_000 ? v.AsInt32 + 7777 : 7777));
            }
            else if (value.IsInt64)
            {
                yield return ("=0", _ => new BsonInt64(0));
                yield return ("=-1", _ => new BsonInt64(-1));
                yield return ("=max", _ => new BsonInt64(int.MaxValue));
            }
            else if (value.IsBsonArray)
            {
                yield return ("=[]", _ => new BsonArray());
                yield return ("dup", v => v.AsBsonArray.Count == 0 ? null : new BsonArray(v.AsBsonArray.Append(v.AsBsonArray[0].DeepClone())));
                yield return ("=null", _ => BsonNull.Value);
            }
            else if (value.IsString)
            {
                yield return ("=empty", _ => new BsonString(""));
                yield return ("=null", _ => BsonNull.Value);
            }
            else if (value.IsBsonDocument)
                yield return ("=null", _ => BsonNull.Value);
        }

        private static void Walk(BsonValue node, string path, Func<BsonDocument, BsonValue> at,
            List<(string, Func<BsonDocument, (BsonValue, object)>, BsonValue)> leaves, HashSet<string> seen)
        {
            if (node is BsonDocument doc)
                foreach (BsonElement element in doc)
                {
                    string name = element.Name;
                    string schema = int.TryParse(name, out _) || name.Contains(':') ? "#" : name;
                    string child = path + "/" + schema;
                    if (seen.Add(child)) leaves.Add((child, r => (at(r), name), element.Value));
                    Walk(element.Value, child, r => at(r).AsBsonDocument[name], leaves, seen);
                }
            else if (node is BsonArray array)
                for (int i = 0; i < array.Count && i < 60; i++)
                {
                    int slot = i;
                    if (seen.Add(path + "[]")) leaves.Add((path + "[]", r => (at(r), slot), array[i]));
                    Walk(array[i], path + "[]", r => at(r).AsBsonArray[slot], leaves, seen);
                }
        }

        public void Report()
        {
            Console.WriteLine($"@@FINDINGS {findings.Count}");
            foreach ((string key, (int count, string sample)) in findings.OrderBy(f => f.Key, StringComparer.Ordinal))
                Console.WriteLine($"@@ {count}x {key}\n     e.g. {sample}");
        }
    }

    private static void RunDeepFuzz(string[] args)
    {
        string Option(string name, string fallback) => args.FirstOrDefault(a => a.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..] ?? fallback;
        int seed = int.Parse(Option("--seed", "1"));
        int per = int.Parse(Option("--per", "30"));
        bool hostile = args.Contains("--hostile");
        string mode = Option("--mode", "requests");
        (int shard, int shards) = (int.Parse(Option("--shard", "0")), int.Parse(Option("--shards", "1")));
        string account = Option("--account", "built");
        SeedDbToolDemo();
        long uid = 10001;
        if (account == "fresh")
        {
            uid = 10050;
            Player.FromPlayerId(uid);
        }
        else
        {
            foreach (string key in BulkActions.Keys)
                try { BulkActions.Apply(uid, key); } catch (Exception ex) { Console.WriteLine($"bulk {key}: {ex.GetType().Name} {ex.Message}"); }
            OfflinePlayerBuild.AddAllItems(uid);
        }
        DeepFuzz fuzz = new(seed, hostile);
        try
        {
            if (mode is "requests" or "both")
                fuzz.Requests(uid, per, name => shards == 1 || mode == "both" || (int)((uint)name.Aggregate(17, (h, c) => unchecked(h * 31 + c)) % (uint)shards) == shard);
            if (mode is "damaged" or "both")
                fuzz.DamagedLogins(uid, shard, shards);
        }
        finally { fuzz.Report(); }
    }
}
