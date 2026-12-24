using AscNet.Common.Database;
using AscNet.Common.MsgPack;
using AscNet.GameServer;
using AscNet.GameServer.Handlers;
using System.Reflection;

namespace AscNet.Test;

internal partial class Program
{
    /// <summary>One broken mode must not keep a player out, a failed login must not touch the save, and receipts must not grow for ever.</summary>
    private static void ValidateLoginResilience()
    {
        using MongoCollectionOverride scratch = MongoCollectionOverride.InstallScratchDatabase(out Action dropScratch);
        try
        {
            MethodInfo doLogin = RequiredMethod(RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule"),
                "DoLogin", BindingFlags.Static | BindingFlags.NonPublic, [typeof(Session)]);
            long uid = 88_900;
            Session Open(long id)
            {
                Player player = Player.FromPlayerId(id);
                Session session = new($"login-resilience-{id}", new System.Net.Sockets.TcpClient());
                session.MarkHandshaken("4.9.0", "4.9.0");
                session.Authenticate(player, Character.FromUid(id, player.GatherRewards), Stage.FromUid(id), Inventory.FromUid(id));
                return session;
            }
            // Registered only now: a session without a client is dropped as soon as the server knows it and sends something.
            void Leave(Session session)
            {
                Server.Instance.Sessions[session.id] = session;
                session.DisconnectProtocol();
            }

            // Saved operations that can never complete: without the item, the partner, the currency, or a readable intent.
            foreach ((string name, Action<Player> damage, Func<Player, bool> cleared) in new (string, Action<Player>, Func<Player, bool>)[]
            {
                ("item use", p => p.PendingItemUse = new() { ClaimKey = "item-use:lost", ItemId = 1, Count = int.MaxValue }, p => p.PendingItemUse is null),
                ("asset purchase", p => p.PendingBuyAsset = new(), p => p.PendingBuyAsset is null),
                ("partner decomposition", p => p.PendingPartnerDecompose = new() { ClaimKey = "partner-decompose:lost", PartnerIds = [987_654] }, p => p.PendingPartnerDecompose is null),
                ("mine sweeping start", p => p.MineSweeping = new() { Pending = new() { ClaimKey = "minesweeping:lost", CostItemId = 1, CostCount = int.MaxValue } }, p => p.MineSweeping?.Pending is null),
            })
            {
                Player saved = Player.FromPlayerId(++uid);
                damage(saved);
                saved.SaveChecked();
                Session session = Open(uid);
                doLogin.Invoke(null, [session]);
                AssertEqual(true, cleared(session.player), $"login gives up an impossible {name}");
                Leave(session);
                AssertEqual(true, cleared(Player.FromPlayerId(uid)), $"an impossible {name} does not come back");
            }

            // A login that failed half way must leave the documents alone; a normal departure saves and is noticed by a racing login.
            Session failed = Open(++uid);
            string name0 = Player.FromPlayerId(uid).PlayerData.Name;
            failed.player.PlayerData.Name = "half done";
            failed.SkipSaveOnDisconnect = true;
            Leave(failed);
            AssertEqual(name0, Player.FromPlayerId(uid).PlayerData.Name, "failed login is not written back");

            long before = System.Diagnostics.Stopwatch.GetTimestamp();
            AssertEqual(false, Session.SavedByDisconnectSince(uid, before), "no departure yet");
            Session leaving = Open(uid);
            leaving.player.PlayerData.Name = "saved name";
            Leave(leaving);
            AssertEqual("saved name", Player.FromPlayerId(uid).PlayerData.Name, "a departing session is saved");
            AssertEqual(true, Session.SavedByDisconnectSince(uid, before), "a login that read before the departure reads again");
            AssertEqual(false, Session.SavedByDisconnectSince(uid, System.Diagnostics.Stopwatch.GetTimestamp()), "a later login does not");
        }
        finally { dropScratch(); }

        // ---- receipts ----
        List<string> claims = ["mail:1", "guide:7"];
        for (int index = 0; index < 1199; index++) claims.Add($"paid-draw:1:{index:x32}");
        AssertEqual(0, RewardHandler.TrimSpentClaims(claims).Count, "receipts below the limit are kept");
        claims.Add("theatre4:1:0:1:2:0");
        AssertEqual(200, RewardHandler.TrimSpentClaims(claims).Count, "the oldest single-use receipts go");
        AssertEqual(1002, claims.Count, "receipts kept");
        AssertEqual(true, claims[0] == "mail:1" && claims[1] == "guide:7", "lasting claims are never dropped");
        AssertEqual($"paid-draw:1:{200:x32}", claims[2], "the oldest kept receipt");
        AssertEqual("theatre4:1:0:1:2:0", claims[^1], "the newest receipt");

        // ---- the error log names the place, not the message ----
        try { throw new InvalidOperationException("client text"); }
        catch (InvalidOperationException exception)
        {
            string site = Session.ErrorSite(exception);
            AssertEqual(true, site.Contains(nameof(ValidateLoginResilience), StringComparison.Ordinal) && !site.Contains("client text", StringComparison.Ordinal), $"error site {site}");
        }
        Console.WriteLine("Login resilience validation passed.");
    }
}
