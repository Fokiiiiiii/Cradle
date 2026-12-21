using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using AscNet.Common.Database;
using AscNet.Common.Database.Transfer;
using AscNet.Common.MsgPack;
using AscNet.Common.Util;
using AscNet.GameServer;
using AscNet.SDKServer.Controllers;
using AscNet.Table.V2.share.fuben.awareness;
using AscNet.Table.V2.share.fuben.stronghold;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AscNet.Test
{
    internal partial class Program
    {
        /// <summary>
        /// The database tool's screens for Border Pact, Norman Revival Plan, Clash Reflection, Overclock Simulation and Boss
        /// Inshot, through its HTTP API: reads save nothing, each write and its refusals, undo, and nothing while a game is
        /// connected or before a restart.
        /// </summary>
        private static async Task ValidateDbToolModesA()
        {
            IMongoDatabase db = AscNet.Common.Common.db;
            long uid = 1_950_000_000 + Random.Shared.Next(1, 1_000_000);

            List<AwarenessChapterTable> chapters = TableReaderV2.Parse<AwarenessChapterTable>().OrderBy(x => x.Site).ToList();
            AwarenessChapterTable first = chapters[0];
            StrongholdLevelTable level = TableReaderV2.Parse<StrongholdLevelTable>().OrderBy(x => x.Id).First();
            int enduranceCap = level.InitEndurance + TableReaderV2.Parse<StrongholdEnduranceTable>().Sum(r => r.Endurance.ElementAtOrDefault(level.Id - 1));
            StrongholdGroupTable group = TableReaderV2.Parse<StrongholdGroupTable>().First();

            Player player = CreateDrawCompatibilityPlayer(uid);
            player.PlayerData.Level = 80;
            player.Stronghold = new StrongholdState
            {
                ActivityId = 1, LevelId = level.Id, CurDay = 1, Endurance = 10, ElectricEnergy = 100,
                GroupStageDatas = [new StrongholdGroupStageData { Id = group.Id, StageIds = [9001, 9002] }],
                GroupInfos = [new StrongholdGroupInfo { Id = group.Id, FinishStageIds = [9001, 9002] }],
            };
            player.Transfinite = new TransfiniteState { ActivityId = 1, RegionId = 1, BestSpendTime = new() { [11] = 95, [12] = 120 } };
            player.BossInshot = new BossInshotState { ActivityId = 1 };
            Character character = CreateDrawCompatibilityCharacter(uid);
            Inventory inventory = CreateDrawCompatibilityInventory(uid, [new Item { Id = Inventory.Coin, Count = 100 }]);
            ObjectId accountId = ObjectId.GenerateNewId();
            db.GetCollection<BsonDocument>("accounts").InsertOne(new BsonDocument { { "_id", accountId }, { "uid", uid }, { "username", "dbtool-modes-a" } });
            Player.collection.InsertOne(player);
            Character.collection.InsertOne(character);
            Inventory.collection.InsertOne(inventory);
            Stage.FromUid(uid);

            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = ["--urls", "http://127.0.0.1:0"] });
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            await using WebApplication app = builder.Build();
            DbToolController.Register(app);
            await app.StartAsync();
            LoopbackSessionHarness? online = null;
            FieldInfo restartFlag = typeof(DbMaintenance).GetField("restartRequired", BindingFlags.NonPublic | BindingFlags.Static)!;
            try
            {
                string token = DbToolAccess.Start(db, 0);
                using HttpClient client = new() { BaseAddress = new Uri(BoundAddress(app)) };
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                async Task<JsonNode> Get(string path)
                {
                    HttpResponseMessage response = await client.GetAsync(path);
                    string text = await response.Content.ReadAsStringAsync();
                    AssertEqual(HttpStatusCode.OK, response.StatusCode, path + ": " + text);
                    return JsonNode.Parse(text)!;
                }
                async Task<(HttpStatusCode Status, JsonNode Body)> Post(string path, JsonObject body)
                {
                    body["uid"] ??= uid;
                    HttpResponseMessage response = await client.PostAsync("/dbtool/api" + path, new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
                    return (response.StatusCode, JsonNode.Parse(await response.Content.ReadAsStringAsync())!);
                }
                async Task<JsonNode> Ok(string path, JsonObject body, string name)
                {
                    (HttpStatusCode status, JsonNode answer) = await Post(path, body);
                    AssertEqual(HttpStatusCode.OK, status, name + ": " + answer.ToJsonString());
                    return answer["result"]!;
                }
                async Task Refused(string path, JsonObject body, HttpStatusCode expected, string code, string name)
                {
                    (HttpStatusCode status, JsonNode answer) = await Post(path, body);
                    AssertEqual(expected, status, name + ": " + answer.ToJsonString());
                    AssertEqual(code, answer["error"]!.GetValue<string>(), name + " (code)");
                }
                async Task<JsonNode> Modes() => (await Get($"/dbtool/api/player/modes?uid={uid}"))["modes"]!;
                Player Saved() => Player.collection.Find(x => x.PlayerData.Id == uid).First();
                BsonDocument Raw() => db.GetCollection<BsonDocument>("players").Find(new BsonDocument("player_data._id", uid)).First();

                AssertEqual(HttpStatusCode.OK, (await client.GetAsync("/dbtool/modes.js")).StatusCode, "the script loads");

                // ---- reading changes nothing ----
                BsonDocument untouched = Raw();
                JsonNode view = await Modes();
                AssertEqual(untouched, Raw(), "reading the modes saves nothing");
                AssertEqual(chapters.Count, view["awareness"]!["chapters"]!.AsArray().Count, "every Border Pact chapter is listed");
                AssertEqual(false, view["awareness"]!["chapters"]![0]!["cleared"]!.GetValue<bool>(), "no chapter is cleared yet");
                AssertEqual(true, view["stronghold"]!["started"]!.GetValue<bool>(), "Norman has started");
                AssertEqual(enduranceCap, view["stronghold"]!["enduranceMax"]!.GetValue<int>(), "the stamina cap is the cycle's");
                AssertEqual(2, view["stronghold"]!["groups"]![0]!["finished"]!.AsArray().Count, "the group's two cleared stages");
                AssertEqual(2, view["transfinite"]!["best"]!.AsArray().Count, "both Clash Reflection best times");
                AssertEqual(true, view["inshot"]!["stored"]!.GetValue<bool>(), "Boss Inshot has data");

                // ---- Border Pact ----
                await Refused("/player/awareness/clear", new JsonObject { ["chapter"] = 1 }, HttpStatusCode.BadRequest, "bad-chapter", "an unknown chapter");
                await Refused("/player/awareness/garrison", new JsonObject { ["chapter"] = first.Id, ["character"] = 0 }, HttpStatusCode.BadRequest, "not-cleared",
                    "a garrison before the chapter is cleared");
                await Refused("/player/awareness/reset", new JsonObject { ["chapter"] = first.Id }, HttpStatusCode.BadRequest, "unchanged", "a reset with nothing to reset");
                await Ok("/player/awareness/clear", new JsonObject { ["chapter"] = first.Id }, "one chapter cleared");
                AwarenessState awareness = Saved().Awareness;
                AssertEqual(1, awareness.Challenges.Single(x => x.ChapterId == first.Id).Count, "the chapter counts one clear");
                AssertEqual(true, awareness.Chapters.Any(x => x.ChapterId == first.Id), "the chapter is open for a garrison");
                await Refused("/player/awareness/garrison", new JsonObject { ["chapter"] = first.Id, ["character"] = 999_999 }, HttpStatusCode.BadRequest, "not-allowed",
                    "a character the player does not own");
                JsonNode none = await Ok("/player/awareness/garrison", new JsonObject { ["chapter"] = first.Id, ["character"] = 0 }, "no garrison");
                AssertEqual(0, none["documents"]!.GetValue<int>(), "removing no garrison changes nothing");
                await Ok("/player/awareness/clear", new JsonObject { ["all"] = true }, "every chapter cleared");
                AssertEqual(chapters.Count, Saved().Awareness.Challenges.Count(x => x.Count > 0), "every chapter counts a clear");
                await Refused("/player/awareness/stage/reset", new JsonObject { ["chapter"] = first.Id, ["stage"] = first.StageId[0] }, HttpStatusCode.BadRequest,
                    "not-allowed", "a stage that is not finished in the run");
                await Ok("/player/awareness/reset", new JsonObject { ["chapter"] = first.Id }, "one chapter reset");
                AssertEqual(false, Saved().Awareness.Challenges.Any(x => x.ChapterId == first.Id) || Saved().Awareness.Chapters.Any(x => x.ChapterId == first.Id),
                    "the chapter is as never played");
                JsonNode entry = (await Get("/dbtool/api/history"))["items"]!.AsArray()
                    .First(x => x!["note"]!.GetValue<string>() == $"player {uid}: Border Pact chapter {first.Id} reset")!;
                AssertEqual("bp.reset", ToolText.Note(entry["note"]!.GetValue<string>())?.Kind, "the reset note has its kind");
                foreach ((string note, string kind) in new[]
                {
                    ($"player {uid}: Border Pact chapter 3001 stage 14020901 reset", "bp.stage"), ($"player {uid}: Border Pact chapter 3001 garrison 1021001", "bp.garrison"),
                    ($"player {uid}: Border Pact chapter 3001 garrison removed", "bp.garrisonOff"), ($"player {uid}: Norman endurance 30", "norman.set"),
                    ($"player {uid}: Norman group 110 stage 9001 reset", "norman.stage"), ($"player {uid}: Clash Reflection best time 11 removed", "clash.best"),
                    ($"player {uid}: Overclock Simulation chapter 1 record reset", "oc.record"), ($"player {uid}: Boss Inshot tutorial not passed", "inshot.teach"),
                })
                    AssertEqual(kind, ToolText.Note(note)?.Kind, "note kind of " + note);
                AssertEqual(HttpStatusCode.OK, (await client.PostAsync("/dbtool/api/history/undo",
                    new StringContent(new JsonObject { ["id"] = entry["id"]!.GetValue<string>() }.ToJsonString(), Encoding.UTF8, "application/json"))).StatusCode,
                    "the reset is undone");
                AssertEqual(true, Saved().Awareness.Challenges.Any(x => x.ChapterId == first.Id && x.Count > 0), "the chapter is cleared again");

                // ---- Norman Revival Plan ----
                await Refused("/player/stronghold/set", new JsonObject { ["field"] = "endurance", ["value"] = enduranceCap + 1 }, HttpStatusCode.BadRequest, "bad-number",
                    "stamina past the cycle's cap");
                await Refused("/player/stronghold/set", new JsonObject { ["field"] = "ore", ["value"] = 1 }, HttpStatusCode.BadRequest, "bad-field", "a value that is not Norman's");
                await Ok("/player/stronghold/set", new JsonObject { ["field"] = "endurance", ["value"] = enduranceCap }, "stamina at the cap");
                AssertEqual(enduranceCap, Saved().Stronghold.Endurance, "the stamina is saved");
                await Ok("/player/stronghold/set", new JsonObject { ["field"] = "power", ["value"] = 50 }, "power 50");
                AssertEqual(50, Saved().Stronghold.ElectricEnergy, "the power is saved");
                await Refused("/player/stronghold/reset", new JsonObject { ["group"] = group.Id, ["stage"] = 1 }, HttpStatusCode.BadRequest, "not-allowed",
                    "a stage that is not cleared");
                await Ok("/player/stronghold/reset", new JsonObject { ["group"] = group.Id, ["stage"] = 9001 }, "one stage reset");
                AssertEqual("9002", string.Join(",", Saved().Stronghold.GroupInfos.Single(g => g.Id == group.Id).FinishStageIds), "only that stage is not cleared");
                await Ok("/player/stronghold/reset", new JsonObject { ["group"] = group.Id }, "the group reset");
                AssertEqual(0, Saved().Stronghold.GroupInfos.Single(g => g.Id == group.Id).FinishStageIds.Count, "the group has no cleared stage");
                await Refused("/player/stronghold/reset", new JsonObject { ["group"] = -1 }, HttpStatusCode.BadRequest, "not-allowed", "an unknown group");

                // ---- Clash Reflection ----
                await Refused("/player/transfinite/end", new JsonObject(), HttpStatusCode.BadRequest, "no-run", "ending when there is no run");
                await Refused("/player/transfinite/best/remove", new JsonObject { ["group"] = 99 }, HttpStatusCode.BadRequest, "unchanged", "a best time that is not there");
                await Ok("/player/transfinite/best/remove", new JsonObject { ["group"] = 11 }, "one best time");
                AssertEqual(false, Saved().Transfinite!.BestSpendTime.ContainsKey(11), "that best time is gone");
                AssertEqual(true, Saved().Transfinite!.BestSpendTime.ContainsKey(12), "the other stays");

                // ---- Overclock Simulation: the game's own steps; outside its period the game refuses them ----
                bool towerOpen = (await Modes())["tower"]!["open"]!.GetValue<bool>();
                JsonArray towerChapters = (await Modes())["tower"]!["chapters"]!.AsArray();
                int towerChapter = towerChapters.Count > 0 ? towerChapters[0]!["id"]!.GetValue<int>() : 1;
                await Refused("/player/tower/step", new JsonObject { ["chapter"] = towerChapter, ["step"] = "rollback" }, HttpStatusCode.BadRequest,
                    towerOpen ? "not-allowed" : "mode-closed", "a rollback with no run");
                await Refused("/player/tower/step", new JsonObject { ["chapter"] = towerChapter, ["step"] = "jump" }, HttpStatusCode.BadRequest,
                    towerOpen ? "bad-field" : "mode-closed", "an unknown step");

                // ---- Boss Inshot ----
                await Ok("/player/inshot/teach", new JsonObject { ["passed"] = true }, "tutorial passed");
                AssertEqual(true, Saved().BossInshot!.IsPassTeach, "the tutorial counts as passed");
                await Refused("/player/inshot/teach", new JsonObject { ["passed"] = true }, HttpStatusCode.BadRequest, "unchanged", "the same setting again");

                // ---- nothing changes while someone plays, or before a restart ----
                BsonDocument before = Raw();
                online = new LoopbackSessionHarness(Character.collection.Find(x => x.Uid == uid).First(), Saved(),
                    Inventory.collection.Find(x => x.Uid == uid).First(), "dbtool-modes-a-online-" + uid, startClientLoop: false);
                Server.Instance.Sessions.TryAdd(online.Session.id, online.Session);
                await Refused("/player/awareness/clear", new JsonObject { ["all"] = true }, HttpStatusCode.Conflict, "game-online", "Border Pact while the game is connected");
                await Refused("/player/stronghold/set", new JsonObject { ["field"] = "power", ["value"] = 1 }, HttpStatusCode.Conflict, "game-online", "Norman while the game is connected");
                Server.Instance.Sessions.TryRemove(online.Session.id, out _);
                restartFlag.SetValue(null, true);
                try
                {
                    await Refused("/player/inshot/teach", new JsonObject { ["passed"] = false }, HttpStatusCode.Conflict, "restart-required", "Boss Inshot before the restart");
                }
                finally
                {
                    restartFlag.SetValue(null, false);
                }
                AssertEqual(before, Raw(), "the refused changes change nothing");
            }
            finally
            {
                if (online is not null)
                {
                    Server.Instance.Sessions.TryRemove(online.Session.id, out _);
                    online.Dispose();
                }
                restartFlag.SetValue(null, false);
                DbToolAccess.Stop(db);
                db.GetCollection<BsonDocument>("accounts").DeleteOne(new BsonDocument("_id", accountId));
                Player.collection.DeleteMany(x => x.PlayerData.Id == uid);
                Character.collection.DeleteMany(x => x.Uid == uid);
                Inventory.collection.DeleteMany(x => x.Uid == uid);
                Stage.collection.DeleteMany(x => x.Uid == uid);
                await app.StopAsync();
            }
        }
    }
}
