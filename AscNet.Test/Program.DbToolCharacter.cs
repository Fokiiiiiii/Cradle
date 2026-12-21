using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using AscNet.Common.Database;
using AscNet.Common.Database.Transfer;
using AscNet.Common.MsgPack;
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
        /// <summary>
        /// The character screen of the database tool: skill levels stay under the game's cap, the skill in use switches the way
        /// the game switches it, gear moves between characters as the game moves it, resonance takes only what the slot's pool
        /// holds, CUBs follow their tables, nothing changes while someone plays or before a restart, and every step undoes.
        /// </summary>
        private static async Task ValidateDbToolCharacter()
        {
            IMongoDatabase db = AscNet.Common.Common.db;
            long uid = 1_910_000_000 + Random.Shared.Next(1, 1_000_000);
            Player player = CreateDrawCompatibilityPlayer(uid);
            Character character = CreateDrawCompatibilityCharacter(uid);
            Inventory inventory = CreateDrawCompatibilityInventory(uid, [new Item { Id = Inventory.Coin, Count = 100 }]);
            ObjectId accountId = ObjectId.GenerateNewId();
            db.GetCollection<BsonDocument>("accounts").InsertOne(new BsonDocument { { "_id", accountId }, { "uid", uid }, { "username", "dbtool-character" } });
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
                async Task Refused(string path, JsonObject body, HttpStatusCode status, string code, string name)
                {
                    (HttpStatusCode actual, JsonNode answer) = await Post(path, body);
                    AssertEqual(status, actual, name + " is refused: " + answer.ToJsonString());
                    AssertEqual(code, answer["error"]!.GetValue<string>(), name + " says why");
                }
                async Task<JsonNode> Detail(uint id) => (await Get($"/dbtool/api/character?uid={uid}&id={id}"))["character"]!;
                Character Saved() => Character.collection.Find(x => x.Uid == uid).First();

                // A full roster and every piece of equipment, through the build-up steps the player page already has.
                await Ok("/player/character/all", new JsonObject(), "every character is added");
                await Ok("/player/equip/all", new JsonObject(), "every equipment is added");
                Character roster = Saved();

                // ---- skills ----
                // A character whose skill groups include a choice, and one with awaken skills, picked from the real tables.
                CharacterData chooser = roster.Characters.First(c => c.SkillList.Any(skill =>
                    Character.ResolveCharacterSkillIdsForGroupId(GroupOfSkill(skill.Id)).Count > 1));
                await Ok("/player/character/max", new JsonObject { ["id"] = chooser.Id }, "the character is maxed first");
                JsonNode view = await Detail(chooser.Id);
                JsonArray skills = view["skills"]!.AsArray();
                AssertEqual(true, skills.Count > 0, "the screen lists the character's skill groups");
                JsonNode plain = skills.First(s => s!["unlocked"]!.GetValue<bool>() && s["cap"]!.GetValue<int>() >= 2)!;
                int plainSkill = plain["skillId"]!.GetValue<int>();
                int cap = plain["cap"]!.GetValue<int>();
                AssertEqual(true, cap <= Character.SkillEffectMaxLevel(plainSkill) || Character.SkillEffectMaxLevel(plainSkill) == 0,
                    "the cap shown never passes the client's skill effect table");
                await Refused("/character/skill", new JsonObject { ["id"] = chooser.Id, ["skillId"] = plainSkill, ["level"] = cap + 1 },
                    HttpStatusCode.BadRequest, "not-allowed", "a level above the cap");
                await Refused("/character/skill", new JsonObject { ["id"] = chooser.Id, ["skillId"] = plainSkill, ["level"] = 0 },
                    HttpStatusCode.BadRequest, "not-allowed", "level 0");
                await Ok("/character/skill", new JsonObject { ["id"] = chooser.Id, ["skillId"] = plainSkill, ["level"] = 1 }, "a skill is set to 1");
                AssertEqual(1, Saved().Characters.First(c => c.Id == chooser.Id).SkillList.First(s => s.Id == (uint)plainSkill).Level, "the level is saved");

                // Undo puts the level back.
                JsonArray history = (await Get("/dbtool/api/history"))["items"]!.AsArray();
                JsonNode skillEntry = history.First(x => x!["collection"]!.GetValue<string>() == "characters"
                    && x["note"]!.GetValue<string>().Contains($"skill {plainSkill} level 1"))!;
                AssertEqual(HttpStatusCode.OK, (await client.PostAsync("/dbtool/api/history/undo",
                    new StringContent(new JsonObject { ["id"] = skillEntry["id"]!.GetValue<string>() }.ToJsonString(), Encoding.UTF8, "application/json"))).StatusCode,
                    "the skill change is undone");
                AssertEqual(plain["level"]!.GetValue<int>(), Saved().Characters.First(c => c.Id == chooser.Id).SkillList.First(s => s.Id == (uint)plainSkill).Level,
                    "the level is back");

                // The skill in use switches inside its group and keeps the level, as CharacterSwitchSkillRequest does.
                JsonNode choice = (await Detail(chooser.Id))["skills"]!.AsArray()
                    .First(s => s!["unlocked"]!.GetValue<bool>() && s["options"]!.AsArray().Count > 1)!;
                int current = choice["skillId"]!.GetValue<int>();
                int other = choice["options"]!.AsArray().Select(o => o!["id"]!.GetValue<int>()).First(id => id != current);
                await Ok("/character/skill/switch", new JsonObject { ["id"] = chooser.Id, ["skillId"] = other }, "the other skill of the group is chosen");
                CharacterSkill switched = Saved().Characters.First(c => c.Id == chooser.Id).SkillList.Single(s =>
                    choice["options"]!.AsArray().Any(o => o!["id"]!.GetValue<int>() == (int)s.Id));
                AssertEqual((uint)other, switched.Id, "the group now uses the other skill");
                AssertEqual(choice["level"]!.GetValue<int>(), switched.Level, "the level stays");
                await Refused("/character/skill/switch", new JsonObject { ["id"] = chooser.Id, ["skillId"] = 999_999 },
                    HttpStatusCode.BadRequest, "not-allowed", "a skill that is no option");

                // Awakening: a group goes to a level within its own maximum; max opens what it can.
                CharacterData awakener = roster.Characters.First(c =>
                    AscNet.Common.Util.TableReaderV2.Parse<AscNet.Table.V2.share.character.enhanceskill.EnhanceSkillTable>().Any(row => row.CharacterId == c.Id));
                {
                    await Ok("/player/character/max", new JsonObject { ["id"] = awakener.Id }, "the awakening character is maxed");
                    JsonNode awaken = (await Detail(awakener.Id))["awaken"]!.AsArray().First(g => g!["unlocked"]!.GetValue<bool>())!;
                    int groupId = awaken["groupId"]!.GetValue<int>();
                    int max = awaken["max"]!.GetValue<int>();
                    await Refused("/character/awaken", new JsonObject { ["id"] = awakener.Id, ["groupId"] = groupId, ["level"] = max + 1 },
                        HttpStatusCode.BadRequest, "not-allowed", "an awaken level above its maximum");
                    await Ok("/character/awaken", new JsonObject { ["id"] = awakener.Id, ["groupId"] = groupId, ["level"] = 1 }, "an awaken group is set to 1");
                    AssertEqual(1, (await Detail(awakener.Id))["awaken"]!.AsArray().First(g => g!["groupId"]!.GetValue<int>() == groupId)!["level"]!.GetValue<int>(),
                        "the awaken level is saved");
                    await Ok("/character/awaken/max", new JsonObject { ["id"] = awakener.Id }, "awakening is maxed");
                    AssertEqual(max, (await Detail(awakener.Id))["awaken"]!.AsArray().First(g => g!["groupId"]!.GetValue<int>() == groupId)!["level"]!.GetValue<int>(),
                        "max puts it back at its maximum");
                }

                // ---- gear ----
                uint wearer = chooser.Id;
                JsonArray memories = (await Get($"/dbtool/api/character/gear/candidates?uid={uid}&id={wearer}&site=1"))["items"]!.AsArray();
                AssertEqual(true, memories.Count >= 2, "the slot lists memories the character can wear");
                // Two memories that share a slot in the game's sense (same site and type), so the second displaces the first.
                IGrouping<int, JsonNode> sameSlot = memories.Select(m => m!)
                    .GroupBy(m => Character.ResolveEquipTemplate(m["templateId"]!.GetValue<uint>())!.Type).First(g => g.Count() >= 2);
                uint memoryA = sameSlot.ElementAt(0)["id"]!.GetValue<uint>();
                uint memoryB = sameSlot.ElementAt(1)["id"]!.GetValue<uint>();
                await Ok("/character/gear", new JsonObject { ["id"] = wearer, ["equipId"] = memoryA }, "a memory is worn");
                AssertEqual((int)wearer, Saved().Equips.First(e => e.Id == memoryA).CharacterId, "the memory is on the character");
                await Ok("/character/gear", new JsonObject { ["id"] = wearer, ["equipId"] = memoryB }, "another memory replaces it");
                AssertEqual(0, Saved().Equips.First(e => e.Id == memoryA).CharacterId, "the first memory comes off");
                AssertEqual((int)wearer, Saved().Equips.First(e => e.Id == memoryB).CharacterId, "the second memory is on");
                await Ok("/character/gear/off", new JsonObject { ["equipId"] = memoryB }, "the memory is taken off");
                AssertEqual(0, Saved().Equips.First(e => e.Id == memoryB).CharacterId, "and is no longer worn");

                // A weapon cannot come off, only swap; taking another character's weapon gives them this one.
                EquipData myWeapon = Saved().Equips.First(e => e.CharacterId == (int)wearer && Character.ResolveEquipTemplate(e.TemplateId)?.Site == 0);
                await Refused("/character/gear/off", new JsonObject { ["equipId"] = myWeapon.Id }, HttpStatusCode.BadRequest, "not-allowed", "taking a weapon off");
                // Two characters of one weapon type, each holding a weapon either could wear: taking the other's weapon hands them this one.
                List<AscNet.Table.V2.share.character.CharacterTable> characterRows = AscNet.Common.Util.TableReaderV2.Parse<AscNet.Table.V2.share.character.CharacterTable>();
                Character gearNow = Saved();
                EquipData? SharedWeapon(uint characterId) => gearNow.Equips.FirstOrDefault(e => e.CharacterId == (int)characterId
                    && Character.ResolveEquipTemplate(e.TemplateId) is { Site: 0, CharacterId: 0 });
                (uint Taker, uint Giver) pair = gearNow.Characters.Where(c => SharedWeapon(c.Id) is not null)
                    .GroupBy(c => characterRows.First(r => r.Id == c.Id).EquipType).Where(g => g.Count() >= 2)
                    .Select(g => (g.ElementAt(0).Id, g.ElementAt(1).Id)).FirstOrDefault();
                AssertEqual(true, pair.Taker != 0, "two characters wear weapons of the same type");
                EquipData takerWeapon = SharedWeapon(pair.Taker)!;
                EquipData giverWeapon = SharedWeapon(pair.Giver)!;
                await Ok("/character/gear", new JsonObject { ["id"] = pair.Taker, ["equipId"] = giverWeapon.Id }, "another character's weapon is taken");
                AssertEqual((int)pair.Taker, Saved().Equips.First(e => e.Id == giverWeapon.Id).CharacterId, "the weapon moved");
                AssertEqual((int)pair.Giver, Saved().Equips.First(e => e.Id == takerWeapon.Id).CharacterId, "the other character got the replaced weapon");

                // Level and breakthrough stay inside the tables.
                EquipData weapon = Saved().Equips.First(e => e.CharacterId == (int)wearer && Character.ResolveEquipTemplate(e.TemplateId)?.Site == 0);
                await Refused("/equip/progress", new JsonObject { ["equipId"] = weapon.Id, ["breakthrough"] = 99 }, HttpStatusCode.BadRequest, "not-allowed", "an unknown breakthrough");
                await Ok("/equip/progress", new JsonObject { ["equipId"] = weapon.Id, ["breakthrough"] = 0, ["level"] = 1 }, "the weapon is reset");
                AssertEqual(1, Saved().Equips.First(e => e.Id == weapon.Id).Level, "the weapon level is saved");

                // Resonance takes only what the slot's pool holds for the wearer.
                EquipData resonant = Saved().Equips.First(e => e.CharacterId == (int)wearer && Character.ResolveEquipTemplate(e.TemplateId)?.Site == 0);
                JsonArray choices = (await Get($"/dbtool/api/equip/resonance?uid={uid}&equipId={resonant.Id}&slot=1"))["items"]!.AsArray();
                AssertEqual(true, choices.Count > 0, "the weapon's first resonance slot has choices");
                {
                    JsonNode pick = choices[0]!;
                    await Ok("/equip/resonance", new JsonObject { ["equipId"] = resonant.Id, ["slot"] = 1, ["kind"] = pick["kind"]!.GetValue<string>(),
                        ["resonanceId"] = pick["id"]!.GetValue<int>() }, "a pool entry is set");
                    AssertEqual(pick["id"]!.GetValue<int>(), Saved().Equips.First(e => e.Id == resonant.Id).ResonanceInfo.Single(r => r.Slot == 1).TemplateId,
                        "the resonance is saved");
                    await Refused("/equip/resonance", new JsonObject { ["equipId"] = resonant.Id, ["slot"] = 1, ["kind"] = pick["kind"]!.GetValue<string>(),
                        ["resonanceId"] = 987_654 }, HttpStatusCode.BadRequest, "not-allowed", "an entry outside the pool");
                    await Ok("/equip/resonance", new JsonObject { ["equipId"] = resonant.Id, ["slot"] = 1, ["kind"] = "clear" }, "the slot is emptied");
                    AssertEqual(false, Saved().Equips.First(e => e.Id == resonant.Id).ResonanceInfo.Any(r => r.Slot == 1), "the slot is empty");
                }
                await Refused("/equip/resonance", new JsonObject { ["equipId"] = resonant.Id, ["slot"] = 9, ["kind"] = "clear" },
                    HttpStatusCode.BadRequest, "not-allowed", "a slot the equipment does not have");

                // Outfits: the character's own unlocked outfit is worn; another character's is refused.
                long ownOutfit = (await Detail(wearer))["fashions"]!.AsArray().Select(f => f!["id"]!.GetValue<long>()).First();
                await Ok("/character/fashion", new JsonObject { ["id"] = wearer, ["fashionId"] = ownOutfit }, "an unlocked outfit is worn");
                AssertEqual((uint)ownOutfit, Saved().Characters.First(c => c.Id == wearer).FashionId, "the outfit is saved");
                long foreign = AscNet.Common.Util.TableReaderV2.Parse<AscNet.Table.V2.share.fashion.FashionTable>().First(f => f.CharacterId != (int)wearer && f.CharacterId > 0).Id;
                await Refused("/character/fashion", new JsonObject { ["id"] = wearer, ["fashionId"] = foreign }, HttpStatusCode.BadRequest, "not-allowed", "another character's outfit");

                // ---- CUBs ----
                int template = (await Get("/dbtool/api/partners/catalog"))["items"]!.AsArray()[0]!["id"]!.GetValue<int>();
                await Ok("/partner", new JsonObject { ["templateId"] = template }, "a CUB is added");
                await Ok("/partner", new JsonObject { ["templateId"] = template }, "a second CUB is added");
                await Refused("/partner", new JsonObject { ["templateId"] = 1 }, HttpStatusCode.BadRequest, "bad-partner", "an unknown CUB");
                JsonArray partners = (await Get($"/dbtool/api/partners?uid={uid}"))["items"]!.AsArray();
                AssertEqual(2, partners.Count, "both CUBs are listed");
                int cubA = partners[0]!["id"]!.GetValue<int>();
                int cubB = partners[1]!["id"]!.GetValue<int>();
                int limit = partners[0]!["levelLimit"]!.GetValue<int>();
                await Refused("/partner/set", new JsonObject { ["partnerId"] = cubA, ["level"] = limit + 1 }, HttpStatusCode.BadRequest, "not-allowed", "a CUB level above its overclock limit");
                await Ok("/partner/max", new JsonObject { ["partnerId"] = cubA }, "a CUB is maxed");
                JsonNode maxedCub = (await Get($"/dbtool/api/partners?uid={uid}"))["items"]!.AsArray().First(p => p!["id"]!.GetValue<int>() == cubA)!;
                AssertEqual(maxedCub["breakthroughs"]!.AsArray().Max(x => x!.GetValue<int>()), maxedCub["breakthrough"]!.GetValue<int>(), "the overclock is the highest");
                AssertEqual(maxedCub["levelLimit"]!.GetValue<int>(), maxedCub["level"]!.GetValue<int>(), "the level is that overclock's limit");
                AssertEqual(true, maxedCub["skills"]!.AsArray().All(s => s!["level"]!.GetValue<int>() == s["max"]!.GetValue<int>()), "every CUB skill is at its maximum");
                JsonNode cubSkill = maxedCub["skills"]!.AsArray()[0]!;
                await Refused("/partner/skill", new JsonObject { ["partnerId"] = cubA, ["skillId"] = cubSkill["id"]!.GetValue<int>(), ["level"] = cubSkill["max"]!.GetValue<int>() + 1 },
                    HttpStatusCode.BadRequest, "not-allowed", "a CUB skill above its maximum");
                await Ok("/partner/carry", new JsonObject { ["partnerId"] = cubA, ["id"] = wearer }, "a CUB goes with the character");
                AssertEqual((int)wearer, Saved().Partners.First(p => p.Id == cubA).CharacterId, "the CUB is with the character");
                await Ok("/partner/carry", new JsonObject { ["partnerId"] = cubB, ["id"] = wearer }, "the other CUB takes its place");
                AssertEqual((int)wearer, Saved().Partners.First(p => p.Id == cubB).CharacterId, "the second CUB is with the character");
                AssertEqual(0, Saved().Partners.First(p => p.Id == cubA).CharacterId, "the first CUB went back");
                AssertEqual(cubB, (await Detail(wearer))["partner"]!["id"]!.GetValue<int>(), "the character screen shows the CUB");

                // Nothing changes while someone plays, or before a restart that an import asked for.
                Character beforeRefusals = Saved();
                online = new LoopbackSessionHarness(Saved(), player, Inventory.collection.Find(x => x.Uid == uid).First(), "dbtool-character-online-" + uid,
                    startClientLoop: false);
                Server.Instance.Sessions.TryAdd(online.Session.id, online.Session);
                await Refused("/character/skill", new JsonObject { ["id"] = chooser.Id, ["skillId"] = plainSkill, ["level"] = 1 }, HttpStatusCode.Conflict, "game-online",
                    "a skill change while the game is connected");
                await Refused("/character/gear", new JsonObject { ["id"] = wearer, ["equipId"] = memoryA }, HttpStatusCode.Conflict, "game-online", "gear while the game is connected");
                await Refused("/partner/max", new JsonObject { ["partnerId"] = cubB }, HttpStatusCode.Conflict, "game-online", "a CUB change while the game is connected");
                Server.Instance.Sessions.TryRemove(online.Session.id, out _);
                restartFlag.SetValue(null, true);
                try
                {
                    await Refused("/character/skill/max", new JsonObject { ["id"] = chooser.Id }, HttpStatusCode.Conflict, "restart-required", "skills before the restart");
                    await Refused("/equip/overrun", new JsonObject { ["equipId"] = weapon.Id, ["level"] = 1 }, HttpStatusCode.Conflict, "restart-required", "overrun before the restart");
                }
                finally
                {
                    restartFlag.SetValue(null, false);
                }
                AssertEqual(beforeRefusals.ToBsonDocument().ToJson(), Saved().ToBsonDocument().ToJson(), "the refused changes change nothing");
                AssertEqual(false, DbMaintenance.BlocksGame, "the refusals do not keep the game closed");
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

        private static int GroupOfSkill(uint skillId) =>
            AscNet.Common.Util.TableReaderV2.Parse<AscNet.Table.V2.share.character.skill.CharacterSkillGroupTable>()
                .Find(group => group.SkillId.Contains((int)skillId))?.Id ?? 0;
    }
}
