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
using AscNet.GameServer.Handlers;
using AscNet.SDKServer.Controllers;
using AscNet.Table.V2.share.draw;
using AscNet.Table.V2.share.headportrait;
using AscNet.Table.V2.share.passport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace AscNet.Test
{
    internal partial class Program
    {
        /// <summary>The look, sign-in, research pity and battle pass editors of the database tool, through its HTTP API.</summary>
        private static async Task ValidateDbToolMore()
        {
            IMongoDatabase db = AscNet.Common.Common.db;
            long uid = 1_930_000_000 + Random.Shared.Next(1, 1_000_000);
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            List<HeadPortraitTable> heads = TableReaderV2.Parse<HeadPortraitTable>()
                .Where(row => (row.LimitType ?? 0) == 0).OrderBy(row => row.Id).ToList();
            int portrait = heads.First(row => row.Type == 1).Id;
            int[] frames = heads.Where(row => row.Type == 2).Select(row => row.Id).Take(3).ToArray();
            AssertEqual(3, frames.Length, "the table has permanent frames");
            DrawServerRuleTable noTarget = TableReaderV2.Parse<DrawServerRuleTable>().First(row => row.TargetPercent is 0 && row.LowerPity > 0);
            DrawServerRuleTable withTarget = TableReaderV2.Parse<DrawServerRuleTable>().First(row => row.TargetPercent is > 0 and < 100);

            Player player = CreateDrawCompatibilityPlayer(uid);
            player.HeadPortraits = [new HeadPortraitList { Id = portrait, LeftCount = 1, BeginTime = now },
                new HeadPortraitList { Id = frames[0], LeftCount = 1, BeginTime = now }, new HeadPortraitList { Id = frames[1], LeftCount = 1, BeginTime = now }];
            player.PlayerData.CurrHeadFrameId = frames[0];
            player.PlayerData.Gender = 2;
            player.PlayerData.ChangeGenderTime = now - 86_400;
            player.UnlockedMedals = [new MedalUnlockState { Id = 1, Time = now }];
            player.SignInStates = [new PlayerSignInState { Id = 1, ClaimCount = 5, LastSignInTime = now }];
            player.DrawState.PityRounds[noTarget.PityGroupId] = new PlayerDrawPityRound { Misses = 3, Limit = noTarget.PityMax, LowerMisses = 1 };
            player.DrawState.PityRounds[withTarget.PityGroupId] = new PlayerDrawPityRound { Misses = 7, Limit = withTarget.PityMax, LowerMisses = 2 };
            PassportActivityTable? season = PassportModule.ResolveOpenActivity(DateTimeOffset.UtcNow);
            if (season is not null)
                player.Passport.ActivityId = season.Id;
            Character character = CreateDrawCompatibilityCharacter(uid);
            Inventory inventory = CreateDrawCompatibilityInventory(uid, [new Item { Id = Inventory.Coin, Count = 100 }]);
            ObjectId accountId = ObjectId.GenerateNewId();
            db.GetCollection<BsonDocument>("accounts").InsertOne(new BsonDocument { { "_id", accountId }, { "uid", uid }, { "username", "dbtool-more" } });
            Player.collection.InsertOne(player);
            Character.collection.InsertOne(character);
            Inventory.collection.InsertOne(inventory);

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
                async Task Ok(string path, JsonObject body, string name)
                {
                    (HttpStatusCode status, JsonNode answer) = await Post(path, body);
                    AssertEqual(HttpStatusCode.OK, status, name + ": " + answer.ToJsonString());
                }
                async Task Refused(string path, JsonObject body, HttpStatusCode expected, string code, string name)
                {
                    (HttpStatusCode status, JsonNode answer) = await Post(path, body);
                    AssertEqual(expected, status, name + ": " + answer.ToJsonString());
                    AssertEqual(code, answer["error"]!.GetValue<string>(), name + " (code)");
                }
                Player Saved() => Player.collection.Find(x => x.PlayerData.Id == uid).First();
                Inventory SavedBag() => Inventory.collection.Find(x => x.Uid == uid).First();

                AssertEqual(HttpStatusCode.OK, (await client.GetAsync("/dbtool/more.js")).StatusCode, "the script loads");

                // ---- reading ----
                JsonNode more = (await Get($"/dbtool/api/player/more?uid={uid}"))["more"]!;
                JsonNode look = more["look"]!;
                AssertEqual(true, look["portraits"]!.AsArray().Any(x => x!["id"]!.GetValue<int>() == portrait), "the owned portrait is offered");
                AssertEqual(2, look["frames"]!.AsArray().Count, "both owned frames, and only them, are offered");
                AssertEqual(frames[0], look["headFrameId"]!.GetValue<int>(), "the worn frame is read");
                AssertEqual(1, more["signIns"]!.AsArray().Count, "the daily sign-in is listed");
                AssertEqual(true, more["signIns"]![0]!["signedToday"]!.GetValue<bool>(), "today's claim is seen");
                AssertEqual(2, more["pity"]!.AsArray().Count, "both pity rounds are listed");

                // ---- look: the game's own rules ----
                await Ok("/player/look", new JsonObject { ["headFrameId"] = frames[1] }, "an owned frame");
                AssertEqual((long)frames[1], Saved().PlayerData.CurrHeadFrameId, "the frame is worn");
                // The frame change undoes from the history.
                JsonNode frameEntry = (await Get("/dbtool/api/history"))["items"]!.AsArray()
                    .First(x => x!["note"]!.GetValue<string>().Contains($"frame {frames[1]}"))!;
                AssertEqual(HttpStatusCode.OK, (await client.PostAsync("/dbtool/api/history/undo",
                    new StringContent(new JsonObject { ["id"] = frameEntry["id"]!.GetValue<string>() }.ToJsonString(), Encoding.UTF8, "application/json"))).StatusCode,
                    "the frame change is undone");
                AssertEqual((long)frames[0], Saved().PlayerData.CurrHeadFrameId, "the first frame is worn again");
                await Ok("/player/look", new JsonObject { ["headFrameId"] = frames[1] }, "the second frame again");

                await Refused("/player/look", new JsonObject { ["headFrameId"] = frames[2] }, HttpStatusCode.BadRequest, "not-owned", "a frame not owned");
                await Refused("/player/look", new JsonObject { ["headPortraitId"] = frames[0] }, HttpStatusCode.BadRequest, "not-owned", "a frame as a portrait");
                await Refused("/player/look", new JsonObject { ["birthdayMonth"] = 2, ["birthdayDay"] = 30 }, HttpStatusCode.BadRequest, "bad-date", "30 February");
                await Ok("/player/look", new JsonObject { ["birthdayMonth"] = 2, ["birthdayDay"] = 29 }, "29 February");
                AssertEqual((2L, 29L), (Saved().PlayerData.Birthday!.Mon, Saved().PlayerData.Birthday!.Day), "the birthday is saved");
                await Refused("/player/look", new JsonObject { ["gender"] = 4 }, HttpStatusCode.BadRequest, "bad-gender", "gender 4");
                await Ok("/player/look", new JsonObject { ["gender"] = 1 }, "gender 1");
                AssertEqual((1L, now - 86_400), (Saved().PlayerData.Gender, Saved().PlayerData.ChangeGenderTime),
                    "the gender changes and the time of the player's own last change stays");
                await Refused("/player/look", new JsonObject { ["medalId"] = 2 }, HttpStatusCode.BadRequest, "not-owned", "a medal not owned");
                await Ok("/player/look", new JsonObject { ["medalId"] = 1 }, "an owned medal");
                await Ok("/player/look", new JsonObject { ["medalId"] = 0 }, "no medal");
                await Refused("/player/look", new JsonObject { ["assistCharacterId"] = 9_999_999 }, HttpStatusCode.BadRequest, "not-owned", "a support character not owned");
                int firstCharacter = PlayerEditor.Catalog("character").First().Id;
                PlayerEditor.AddCharacter(uid, firstCharacter);
                uint ownedCharacter = (uint)firstCharacter;
                await Ok("/player/look", new JsonObject { ["assistCharacterId"] = ownedCharacter }, "an owned support character");
                AssertEqual((int)ownedCharacter, Saved().AssistCharacterId, "the support character is saved");
                await Ok("/player/look", new JsonObject { ["backgroundId"] = look["backgrounds"]![0]!["id"]!.GetValue<int>() }, "an owned scene");
                await Refused("/player/look", new JsonObject { ["backgroundId"] = 1 }, HttpStatusCode.BadRequest, "not-owned", "a scene that does not exist");
                await Refused("/player/look", new JsonObject(), HttpStatusCode.BadRequest, "missing", "nothing to change");

                // ---- sign-in ----
                await Ok("/player/signin/reopen", new JsonObject { ["id"] = 1 }, "today's sign-in reopened");
                PlayerSignInState daily = Saved().SignInStates.Single(x => x.Id == 1);
                AssertEqual((5L, 0L), (daily.ClaimCount, daily.LastSignInTime), "claims stay; today can be claimed again");
                AssertEqual(false, SignInModule.HasSignedToday(Saved(), 1, DateTimeOffset.UtcNow), "the game sees today as unclaimed");
                await Refused("/player/signin/reopen", new JsonObject { ["id"] = 1 }, HttpStatusCode.BadRequest, "not-claimed-today", "reopening twice");
                await Refused("/player/signin/reopen", new JsonObject { ["id"] = 999_999 }, HttpStatusCode.BadRequest, "bad-sign-in", "an unknown sign-in");
                int otherSign = TableReaderV2.Parse<AscNet.Table.V2.share.signin.SignInTable>().First(row => row.Id != 1).Id;
                await Refused("/player/signin/reopen", new JsonObject { ["id"] = otherSign }, HttpStatusCode.BadRequest, "not-started", "a sign-in never used");

                // ---- research pity ----
                await Ok("/player/pity", new JsonObject { ["id"] = noTarget.PityGroupId, ["misses"] = noTarget.PityMax - 1, ["lowerMisses"] = 0 }, "pity just under the limit");
                PlayerDrawPityRound round = Saved().DrawState.PityRounds[noTarget.PityGroupId];
                AssertEqual((noTarget.PityMax - 1, 0, noTarget.PityMax), (round.Misses, round.LowerMisses, round.Limit), "counts change, the limit stays");
                await Refused("/player/pity", new JsonObject { ["id"] = noTarget.PityGroupId, ["misses"] = noTarget.PityMax }, HttpStatusCode.BadRequest, "bad-number", "pity at the limit");
                await Refused("/player/pity", new JsonObject { ["id"] = noTarget.PityGroupId, ["lowerMisses"] = noTarget.LowerPity }, HttpStatusCode.BadRequest,
                    "bad-number", "lower pity at its limit");
                await Refused("/player/pity", new JsonObject { ["id"] = noTarget.PityGroupId, ["guaranteed"] = true }, HttpStatusCode.BadRequest,
                    "not-allowed", "a guarantee where the target cannot be missed");
                await Ok("/player/pity", new JsonObject { ["id"] = withTarget.PityGroupId, ["guaranteed"] = true }, "the next top rank guaranteed as the target");
                AssertEqual(true, Saved().DrawState.PityRounds[withTarget.PityGroupId].GuaranteedTarget, "the guarantee is saved");
                int unused = TableReaderV2.Parse<DrawServerRuleTable>().Select(row => row.PityGroupId)
                    .First(id => id != noTarget.PityGroupId && id != withTarget.PityGroupId);
                await Refused("/player/pity", new JsonObject { ["id"] = unused, ["misses"] = 1 }, HttpStatusCode.BadRequest, "not-started", "a pool never drawn");

                // ---- battle pass (needs an open season) ----
                if (season is null)
                {
                    await Refused("/player/passport/level", new JsonObject { ["level"] = 2 }, HttpStatusCode.BadRequest, "no-season", "no open season");
                }
                else
                {
                    PassportLevelTable level = TableReaderV2.Parse<PassportLevelTable>().Where(row => row.ActivityId == season.Id)
                        .OrderBy(row => row.Level).Skip(4).First();
                    await Ok("/player/passport/level", new JsonObject { ["level"] = level.Level }, "a battle pass level");
                    AssertEqual((long)(level.TotalExp ?? 0), SavedBag().CombinedCount(Inventory.PassportExp, DateTimeOffset.UtcNow), "the experience is that level's total");
                    await Refused("/player/passport/level", new JsonObject { ["level"] = 100_000 }, HttpStatusCode.BadRequest, "bad-level", "a level past the last");
                    PassportTypeInfoTable paid = TableReaderV2.Parse<PassportTypeInfoTable>().First(row => row.ActivityId == season.Id && row.IsFree != 1);
                    long coins = SavedBag().CombinedCount(Inventory.Coin, DateTimeOffset.UtcNow);
                    await Ok("/player/passport/tier", new JsonObject { ["id"] = paid.Id }, "a paid tier opened");
                    AssertEqual(true, Saved().Passport.PassportInfos.Any(x => x.Id == paid.Id), "the tier is owned");
                    AssertEqual(true, SavedBag().AppliedRewardClaims.Contains($"passport-tier:{season.Id}:{paid.Id}") || paid.RewardId is not > 0,
                        "the tier's reward receipt is the purchase's");
                    await Refused("/player/passport/tier", new JsonObject { ["id"] = paid.Id }, HttpStatusCode.BadRequest, "already", "opening it twice");

                    // Claimed rewards become claimable again: the claim list and the receipts go.
                    Player.collection.UpdateOne(x => x.PlayerData.Id == uid, Builders<Player>.Update.Set("passport.passport_infos.$[t].got_reward_list", new BsonArray { 1, 2 }),
                        new UpdateOptions { ArrayFilters = [new BsonDocumentArrayFilterDefinition<BsonDocument>(new BsonDocument("t.id", paid.Id))] });
                    Inventory.collection.UpdateOne(x => x.Uid == uid, Builders<Inventory>.Update.AddToSet(x => x.AppliedRewardClaims, $"passport-reward:{season.Id}:{paid.Id}:1"));
                    await Ok("/player/passport/reset", new JsonObject { ["id"] = paid.Id }, "claims reset");
                    AssertEqual(0, Saved().Passport.PassportInfos.Single(x => x.Id == paid.Id).GotRewardList.Count, "nothing is claimed");
                    AssertEqual(false, SavedBag().AppliedRewardClaims.Any(x => x.StartsWith($"passport-reward:{season.Id}:{paid.Id}:")), "the receipts are gone");
                    AssertEqual(true, SavedBag().CombinedCount(Inventory.Coin, DateTimeOffset.UtcNow) >= coins, "opening a tier costs nothing");
                }

                // ---- nothing changes while someone plays, or before a restart ----
                BsonDocument before = db.GetCollection<BsonDocument>("players").Find(new BsonDocument("player_data._id", uid)).First();
                online = new LoopbackSessionHarness(Character.collection.Find(x => x.Uid == uid).First(), Saved(),
                    Inventory.collection.Find(x => x.Uid == uid).First(), "dbtool-more-online-" + uid, startClientLoop: false);
                Server.Instance.Sessions.TryAdd(online.Session.id, online.Session);
                await Refused("/player/look", new JsonObject { ["gender"] = 2 }, HttpStatusCode.Conflict, "game-online", "a look change while the game is connected");
                await Refused("/player/pity", new JsonObject { ["id"] = withTarget.PityGroupId, ["misses"] = 1 }, HttpStatusCode.Conflict, "game-online", "pity while the game is connected");
                Server.Instance.Sessions.TryRemove(online.Session.id, out _);
                restartFlag.SetValue(null, true);
                try
                {
                    await Refused("/player/signin/reopen", new JsonObject { ["id"] = 1 }, HttpStatusCode.Conflict, "restart-required", "a sign-in change before the restart");
                }
                finally
                {
                    restartFlag.SetValue(null, false);
                }
                AssertEqual(before, db.GetCollection<BsonDocument>("players").Find(new BsonDocument("player_data._id", uid)).First(), "the refused changes change nothing");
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
                await app.StopAsync();
            }
        }
    }
}
