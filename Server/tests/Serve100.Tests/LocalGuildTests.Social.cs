using System.Buffers.Binary;
using Serve100.Game;
using Serve100.Host;
using Serve100.Protocol;

namespace Serve100.Tests;

internal static partial class LocalGuildTests
{
    private static IEnumerable<(string, Func<Task>)> GuildSocialCases()
    {
        yield return ("110CN B451 guild occupied gift ID is skipped", () => PacketIdAdvance(true));
        yield return ("110CN B451 guild available gift ID stays sequential", () => PacketIdAdvance(false));
        yield return ("110CN B452 guild depleted pool cannot generate extra coins", () => PacketPool(true));
        yield return ("110CN B452 guild exact gift minimum pays one share", () => PacketPool(false));
        yield return ("110CN B453 guild listed undated gift can be taken once", () => PacketExpiry(true));
        yield return ("110CN B453 guild expired dated gift remains unavailable", () => PacketExpiry(false));
        yield return ("110CN B454 guild last claim refreshes other online guild members", () => PacketLastShare(true));
        yield return ("110CN B454 guild partial claim refreshes only the claimant", () => PacketLastShare(false));
        yield return ("110CN B455 guild removed character cannot claim through chat", () => PacketMember(true));
        yield return ("110CN B455 guild verified member keeps chat claim access", () => PacketMember(false));
        yield return ("110CN B456 guild gift count excludes a stale guild projection", () => PacketAudience(true));
        yield return ("110CN B456 guild gift count reaches a rostered peer", () => PacketAudience(false));
        yield return ("110CN B457 guild replayed sequence cannot claim next tier", () => SpecSequence(true));
        yield return ("110CN B457 guild new request may claim another tier", () => SpecSequence(false));
        yield return ("110CN B458 guild spec query cannot disclose previous selection claims", () => SpecDisclosure(true));
        yield return ("110CN B458 guild spec query follows an ordinary position save", () => SpecDisclosure(false));
        yield return ("110CN B459 guild missing live roster cannot authorize cached member scores", () => RankHistory(true));
        yield return ("110CN B459 guild current member score uses live roster", () => RankHistory(false));
        yield return ("110CN B460 guild joined ranking cannot cross a transfer", () => RankTransfer(true));
        yield return ("110CN B460 guild joined ranking survives movement", () => RankTransfer(false));
        yield return ("110CN B461 guild leaderboard uses the core emblem when unset", () => RankMark(true));
        yield return ("110CN B461 guild custom emblem still takes priority", () => RankMark(false));
        yield return ("110CN B462 guild departed records do not inflate leaderboard size", () => RankSize(true));
        yield return ("110CN B462 guild current participants count on the leaderboard", () => RankSize(false));
        yield return ("110CN B463 guild ranking compares scores before rounding for display", () => RankScore(true));
        yield return ("110CN B463 guild clearly distinct scores keep their order", () => RankScore(false));
        yield return ("110CN B464 guild overlapping directory pages do not imply disbandment", () => RankDirectory(true));
        yield return ("110CN B464 guild complete directory excludes missing guilds", () => RankDirectory(false));
        yield return ("110CN B465 guild reward details stop when the ACK changes selection", () => RewardFrames(true));
        yield return ("110CN B465 guild reward details continue across a normal save", () => RewardFrames(false));
        yield return ("110CN B466 guild late attendance cannot occupy the new day", () => LateAttendance(true));
        yield return ("110CN B466 guild same day attendance is credited once", () => LateAttendance(false));
        yield return ("110CN B467 guild queued login expires after returning to character list", () => QueuedLogin(true));
        yield return ("110CN B467 guild queued login survives ordinary movement", () => QueuedLogin(false));
        yield return ("110CN B468 guild reconnected member suppresses a queued logout", () => QueuedLogout(true));
        yield return ("110CN B468 guild another character does not cancel the logout", () => QueuedLogout(false));
        yield return ("110CN B469 guild grade name exceeding the display field is not stored", () => GradeWidth(true));
        yield return ("110CN B469 guild grade name fits the full available payload", () => GradeWidth(false));
        yield return ("110CN B470 guild control characters cannot activate gift commands", () => ChatText(true));
        yield return ("110CN B470 guild spaces around valid gift commands are preserved", () => ChatText(false));
        yield return ("110CN B471 guild other hall station cannot trigger trainer cooldown", () => TrainerStation(true));
        yield return ("110CN B471 guild trainer still accepts native zero station", () => TrainerStation(false));
        yield return ("110CN B472 guild leaving town eight stops delayed hall entry", () => HallEntry(true));
        yield return ("110CN B472 guild position change in hall keeps entry sync", () => HallEntry(false));
        yield return ("110CN B473 guild hall payload stops when the member switches during refresh", () => HallFrames(true));
        yield return ("110CN B473 guild hall payload survives movement between frames", () => HallFrames(false));
        yield return ("110CN B474 guild stale master projection cannot replace current grade", () => GradeProjection(true));
        yield return ("110CN B474 guild rostered officer still receives management updates", () => GradeProjection(false));
        yield return ("110CN B475 guild multi recipient gift counts share one detached snapshot", () => PacketReads(true));
        yield return ("110CN B475 guild single recipient count needs only one read", () => PacketReads(false));
    }

    private static void ChangeAfterFirstFrame(GuildClient player, bool switchActor)
    {
        var actor = player.Account.Selected!;
        var next = switchActor ? actor with { Id = 4, Name = "Another" } : actor with { X = 115 };
        var send = player.Context.SendAsync;
        player.Context = player.Context with { SendAsync = async (bytes, token) =>
        {
            await send(bytes, token);
            if (player.Frames.Count == 1)
                await player.Select(player.Account with { Selected = next, Characters = [next] });
        }};
    }

    private sealed class GiftSnapshots : IClient110GuildPersistence
    {
        private Client110GuildPersistenceSnapshot _state = new();
        public int Reads { get; private set; }
        public void Initialize(Func<Client110GuildPersistenceSnapshot> import) => _state = import();
        public Client110GuildPersistenceSnapshot Read()
        {
            Reads++;
            return Client110GuildSnapshotDocument.Read(Client110GuildSnapshotDocument.Write(_state));
        }
        public T Mutate<T>(Func<Client110GuildPersistenceSnapshot, T> mutator) => mutator(_state);
    }

    private static async Task PacketIdAdvance(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        player.Store.Mutate(7, GuildNow, rec => rec.NextHongbaoId = changed ? 15u : 16u);
        await Social(player, 1297, GiftRequest());
        var ids = player.Store.Read(7, GuildNow, rec => rec.Hongbaos.Select(h => h.HongbaoId).ToArray());
        Check.True(ids.SequenceEqual(new uint[] { 15, 16 }));
        Check.Equal(17u, player.Store.Read(7, GuildNow, rec => rec.NextHongbaoId));
    }

    private static async Task PacketPool(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        player.Store.Mutate(7, GuildNow, rec =>
        {
            var gift = rec.Hongbaos.Single();
            gift.Takers.Add(new() { CharacterId = 4, Amount = changed ? 211u : 210u });
            return gift.RemainingShares = 4;
        });
        var result = await Client110GuildSocialExtModule.TryTakeLatestHongbaoAsync(player.Context, player.Store, 11, default, GuildNow);
        Check.Equal(!changed, result.Success);
        Check.Equal(changed ? 0u : 10u, result.NewGuildCoinBalance);
        Check.Equal(0, result.RemainingTakableCount);
        Check.Equal(changed ? 0 : 1, result.TodayTakenCount);
        Check.Equal(changed ? 4 : 3, player.Store.Read(7, GuildNow, rec => (int)rec.Hongbaos.Single().RemainingShares));
    }

    private static async Task PacketExpiry(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        player.Store.Mutate(7, GuildNow, rec => rec.Hongbaos.Single().ExpiresAt = changed ? 0 : GuildNow.ToUnixTimeSeconds());
        var result = await Client110GuildSocialExtModule.TryTakeLatestHongbaoAsync(player.Context, player.Store, 11, default, GuildNow, 15);
        Check.Equal(changed, result.Success);
        Check.Equal(0, result.RemainingTakableCount);
        var repeat = await Client110GuildSocialExtModule.TryTakeLatestHongbaoAsync(player.Context, player.Store, 12, default, GuildNow);
        Check.False(repeat.Success);
    }

    private static async Task PacketLastShare(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        await using var peer = new GuildClient();
        await SelectPeer(peer);
        player.Context = player.Context with { OnlinePeers = () => [peer.Context, player.Context] };
        SeedHongbao(player);
        if (changed) player.Store.Mutate(7, GuildNow, rec =>
        {
            var gift = rec.Hongbaos.Single();
            for (ushort id = 10; id < 14; id++) gift.Takers.Add(new() { CharacterId = id, Amount = 50 });
            return gift.RemainingShares = 1;
        });
        var result = await Client110GuildSocialExtModule.TryTakeLatestHongbaoAsync(player.Context, player.Store, 11, default, GuildNow);
        Check.True(result.Success);
        Check.Equal(1, player.Frames.Count(f => f.Opcode == 1256));
        Check.Equal(changed ? 1 : 0, peer.Frames.Count(f => f.Opcode == 1256));
        if (changed) Check.Bytes(Client110GuildSocialExtPackets.TakableHongbaoCountNotice(0, 0), peer.Frames.Single().Body);
    }

    private static async Task PacketMember(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        var guild = changed ? player.Guild with { Members = [new(3, "Peer", 0, 0, 22, 1)] } : player.Guild;
        var builder = new RouteTableBuilder();
        builder.AddUnique(RouteTableBuilder.GameKey(17), new InnerRoute(() => Task.CompletedTask, "Unused"), "Chat");
        Client110GuildRuntimeBridge.Apply(builder, player.Store, new SelectedGuildStore(guild));
        await builder.Build().Single(r => r.Key.Opcode == 17).Value.HandleAsync(
            LocalGuildGrowthHostTests.Packet(17, 10, LocalGuildGrowthHostTests.ChatBody("/抢红包 15", 6)), player.Context, default);
        Check.Equal(changed ? 5 : 4, player.Store.Read(7, GuildNow, rec => (int)rec.Hongbaos.Single().RemainingShares));
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1298));
    }

    private static async Task PacketAudience(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        await using var peer = new GuildClient();
        await SelectPeer(peer);
        player.Context = player.Context with { OnlinePeers = () => [peer.Context] };
        var guild = player.Guild;
        if (!changed) guild = guild with { Members = guild.Members.Add(new(3, "Peer", 0, 0, 22, 4)) };
        await Social(player, 1297, GiftRequest(), guild);
        Check.Equal(changed ? 0 : 1, peer.Frames.Count(f => f.Opcode == 1256));
        Check.Equal(1, player.Frames.Count(f => f.Opcode == 1256));
    }

    private static async Task SpecSequence(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        var seq = new NativeRequestSequence();
        var handler = Client110GuildSocialExtModule.Routes(player.Store, null, () => GuildNow).Single(r => r.Key.Opcode == 1299).Value;
        for (ushort tier = 0; tier < 2; tier++)
        {
            ushort id = changed ? (ushort)10 : (ushort)(10 + tier);
            long position = seq.Observe(id);
            await handler.HandleAsync(LocalGuildGrowthHostTests.Packet(1299, id, new PacketWriter().U16(tier).Bytes()),
                player.Context with { NativeRequestPosition = position, NativeRequestIsNew = seq.IsNew }, default);
        }
        Check.Equal(changed ? 100u : 300u, player.Store.Read(7, GuildNow, rec => rec.Members[2].GuildCoin));
        Check.Equal(!changed, player.Store.Read(7, GuildNow, rec => rec.Members[2].ClaimedSpecRewards.Contains(1)));
    }

    private static async Task SpecDisclosure(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).ClaimedSpecRewards.Add(0));
        await WithRoster(player, SwitchingRoster(player, changed), 1300, []);
        Check.Equal(1, player.Frames.Count(f => f.Opcode == 1300));
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1241));
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1242));
    }

    private static async Task RankHistory(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).TotalContribution = 12345);
        await WithRoster(player, new SelectedGuildStore(changed ? null : player.Guild), 1500,
            new PacketWriter().U32(0).U8(1).Block("Cinema"u8).Bytes());
        Check.Equal(!changed, player.Frames.Single().Body[0] == 1);
    }

    private static async Task RankTransfer(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        var actor = player.Account.Selected!;
        var next = changed ? actor with { Gameplay = actor.Gameplay with { Guild = new(9, "Other", 4, 1) } } : actor with { X = 37 };
        var store = new SelectedGuildStore(player.Guild,
            () => player.Select(player.Account with { Selected = next, Characters = [next] }), [7, 9]);
        await WithRoster(player, store, 1498, [0, 0]);
        Check.Equal(!changed, player.Frames.Single().Body[0] == 1);
    }

    private static async Task RankMark(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec => rec.Mark32 = changed ? 0u : 1234u);
        var store = new SelectedGuildStore(player.Guild with { Mark = 9 }, directory: [7]);
        await WithRoster(player, store, 1499, [0, 0, 1, 0]);
        Check.Equal(changed ? 9u : 1234u, BinaryPrimitives.ReadUInt32LittleEndian(player.Frames.Single().Body.AsSpan(22)));
    }

    private static async Task RankSize(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
        {
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow);
            return Client110GuildStateStore.EnsureMember(rec, 3, "Peer", GuildNow);
        });
        var guild = player.Guild;
        if (!changed) guild = guild with { Members = guild.Members.Add(new(3, "Peer", 0, 0, 22, 4)) };
        await WithRoster(player, new SelectedGuildStore(guild, directory: [7]), 1499, [0, 0, 1, 0]);
        Check.Equal((ushort)(changed ? 1 : 2), BinaryPrimitives.ReadUInt16LittleEndian(player.Frames.Single().Body.AsSpan(80)));
    }

    private static async Task RankScore(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec => rec.WeeklyContribution = 1000001);
        player.Store.Mutate(8, GuildNow, rec =>
        {
            rec.WeeklyContribution = 1000000;
            return rec.Experience = changed ? 990ul : 500ul;
        });
        await WithRoster(player, new SelectedGuildStore(player.Guild, directory: [7, 8]), 1499, [0, 0, 1, 0]);
        var ack = player.Frames.Single().Body;
        Check.Equal(7u, BinaryPrimitives.ReadUInt32LittleEndian(ack.AsSpan(6)));
        Check.Equal(1000001f, BinaryPrimitives.ReadSingleLittleEndian(ack.AsSpan(14)));
    }

    private static async Task RankDirectory(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        var ids = Enumerable.Range(1, LocalGuildSearch.PageSize).Select(i => (uint)i)
            .Append(changed ? 1u : 77u).ToArray();
        var store = new SelectedGuildStore(player.Guild, directory: ids);
        player.Store.Mutate(99, GuildNow, rec => rec.Experience = 50000);
        await WithRoster(player, store, 1499, [0, 0, 1, 0]);
        Check.Equal(changed ? 99u : 7u, BinaryPrimitives.ReadUInt32LittleEndian(player.Frames.Single().Body.AsSpan(6)));
    }

    private static async Task RewardFrames(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        ChangeAfterFirstFrame(player, changed);
        await Social(player, 1299, [0, 0]);
        Check.Equal(1, player.Frames.Count(f => f.Opcode == 1299));
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1241));
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1242));
        Check.Equal(100u, player.Store.Read(7, GuildNow, rec => rec.Members[2].GuildCoin));
    }

    private static async Task LateAttendance(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        var today = GuildNow.AddDays(1);
        player.Store.Mutate(7, today, rec => rec.TodayAttendedMembers.Add(3));
        await Client110GuildManageModule.ProjectTownEntryAsync(player.Context, player.Guild, player.Store, 1, default, changed ? GuildNow : today);
        Check.Equal(!changed, player.Store.Read(7, today, rec => rec.TodayAttendedMembers.Contains(2)));
        await Client110GuildManageModule.ProjectTownEntryAsync(player.Context, player.Guild, player.Store, 2, default, today);
        var saved = player.Store.Read(7, today, rec => rec);
        Check.Equal(Client110GuildRules.CurrentDayKey(today), saved.Members[2].TodayAttendanceDay);
        Check.Equal(1, saved.MileageHistory.Count);
        Check.Equal(today.ToUnixTimeSeconds(), saved.MileageHistory.Single().Timestamp);
    }

    private static async Task QueuedLogin(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        await using var peer = new GuildClient();
        await SelectPeer(peer);
        var guards = new List<Func<bool>>();
        peer.Context = peer.Context with { TrySendProjection = (_, guard, _) => { guards.Add(guard); return true; } };
        player.Context = player.Context with { OnlinePeers = () => [peer.Context] };
        await Client110GuildManageModule.ProjectTownEntryAsync(player.Context, null, player.Store, 1, default, GuildNow);
        Check.True(guards.Single()());
        await player.Select(changed ? player.Account with { Phase = LocalEntryPhase.CharacterList, Selected = null }
            : player.Account with { Selected = player.Account.Selected! with { X = 99 } });
        Check.Equal(!changed, guards.Single()());
    }

    private static async Task QueuedLogout(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        await using var peer = new GuildClient();
        await SelectPeer(peer);
        var guards = new List<Func<bool>>();
        peer.Context = peer.Context with { TrySendProjection = (_, guard, _) => { guards.Add(guard); return true; } };
        var builder = new RouteTableBuilder();
        builder.AddUnique(RouteTableBuilder.GameKey(7), new InnerRoute(
            () => player.Select(player.Account with { Phase = LocalEntryPhase.CharacterList, Selected = null }), "Returned"), "Roster");
        Client110GuildRuntimeBridge.Apply(builder, player.Store, null);
        await builder.Build().Single(r => r.Key.Opcode == 7).Value.HandleAsync(LocalGuildGrowthHostTests.Packet(7, 1, []),
            player.Context with { OnlinePeers = () => [peer.Context] }, default);
        Check.True(guards.Single()());
        if (changed) await player.Select();
        else
        {
            var next = player.Account.Selected! with { Id = 4, Name = "Other" };
            await player.Select(player.Account with { Selected = next, Characters = [next] });
        }
        Check.Equal(!changed, guards.Single()());
    }

    private static async Task GradeWidth(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        var initial = player.Store.Read(7, GuildNow, rec => rec.GradeNames[3]);
        string name = new('X', changed ? 24 : 23);
        byte[] text = System.Text.Encoding.ASCII.GetBytes(name);
        await Manage(player, player.Guild, 741, new PacketWriter().U8(3).Block(text).Bytes());
        Check.Equal(!changed, player.Frames.Single(f => f.Opcode == 741).Body[0] == 1);
        Check.Equal(changed ? initial : name, player.Store.Read(7, GuildNow, rec => rec.GradeNames[3]));
        if (!changed) Check.True(player.Frames.Single(f => f.Opcode == 70).Body.AsSpan().IndexOf(text) >= 0);
    }

    private static async Task ChatText(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        await player.Chat(changed ? "/抢红包 15\n" : " /抢红包 15 ", 6);
        Check.Equal(!changed, player.Frames.Single(f => f.Opcode == 17).Body[0] == 1);
        Check.Equal(changed ? 5 : 4, player.Store.Read(7, GuildNow, rec => (int)rec.Hongbaos.Single().RemainingShares));
    }

    private static async Task TrainerStation(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).TrainerBuffStates[0] = 2);
        await Hall(player, 6, 5001, npc: changed ? Client110GuildRules.RefineFurnaceNpcId : 0u);
        var member = player.Store.Read(7, GuildNow, rec => rec.Members[2]);
        Check.Equal(changed ? (byte)2 : (byte)3, member.TrainerBuffStates[0]);
        Check.Equal(changed ? 0L : GuildNow.ToUnixTimeSeconds(), member.LastTrainerSwitchAt);
    }

    private static async Task HallEntry(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        var atHall = player.Account.Selected! with { Town = 8 };
        await player.Select(player.Account with { Selected = atHall, Characters = [atHall] });
        var next = atHall with { Town = changed ? (ushort)1 : (ushort)8, X = 88 };
        var store = new SelectedGuildStore(player.Guild,
            () => player.Select(player.Account with { Selected = next, Characters = [next] }));
        var builder = new RouteTableBuilder();
        builder.AddUnique(RouteTableBuilder.GameKey(36), new InnerRoute(() => Task.CompletedTask, "LocalEntryTownAreaChanged"), "Area");
        Client110GuildRuntimeBridge.Apply(builder, player.Store, store);
        await builder.Build().Single(r => r.Key.Opcode == 36).Value.HandleAsync(
            LocalGuildGrowthHostTests.Packet(36, 8, new byte[25]), player.Context, default);
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1819));
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1822));
    }

    private static async Task HallFrames(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        ChangeAfterFirstFrame(player, changed);
        await Client110GuildHallModule.ProjectTownHallAsync(player.Context, player.Guild, player.Store, 1, default, GuildNow);
        Check.Equal(1, player.Frames.Count(f => f.Opcode == 70));
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1822));
        Check.Equal(changed ? 1 : 5, player.Frames.Count);
        await player.Select();
        player.Frames.Clear();
        player.Store.Mutate(7, GuildNow, rec =>
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).GuildCoin = 200);
        await Hall(player, 3, 5001);
        Check.Equal(!changed, player.Frames.Any(f => f.Opcode == 1822));
        Check.Equal(0u, player.Store.Read(7, GuildNow, rec => rec.Members[2].GuildCoin));
    }

    private static async Task GradeProjection(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        await using var peer = new GuildClient();
        await SelectPeer(peer, grade: changed ? (byte)1 : (byte)2);
        player.Context = player.Context with { OnlinePeers = () => [peer.Context] };
        var guild = player.Guild with { Members = player.Guild.Members.Add(new(3, "Peer", 0, 0, 22, 2)) };
        await Manage(player, guild, 740, [3, 52, 18, 0, 0]);
        Check.Equal(!changed, peer.Frames.Any(f => f.Opcode == 70));
        Check.Equal(1, player.Frames.Count(f => f.Opcode == 70));
    }

    private static async Task PacketReads(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        await using var peer = new GuildClient();
        await SelectPeer(peer);
        if (changed) player.Context = player.Context with { OnlinePeers = () => [peer.Context] };
        var snapshots = new GiftSnapshots();
        var ext = new Client110GuildStateStore(persistence: snapshots);
        ext.Mutate(7, GuildNow, rec =>
        {
            rec.Hongbaos.Add(new() { HongbaoId = 81, TotalRewardAmount = 250, TotalShares = 5, RemainingShares = 4,
                Takers = [new() { CharacterId = 3, Amount = 50 }], ExpiresAt = uint.MaxValue });
            return Client110GuildStateStore.EnsureMember(rec, 3, "Peer", GuildNow).HongbaoTodayTakenCount = 2;
        });
        var handler = Client110GuildSocialExtModule.Routes(ext, null, () => GuildNow).Single(r => r.Key.Opcode == 1297).Value;
        await handler.HandleAsync(LocalGuildGrowthHostTests.Packet(1297, 11, GiftRequest()), player.Context, default);
        Check.Equal(1, snapshots.Reads);
        Check.Bytes(Client110GuildSocialExtPackets.TakableHongbaoCountNotice(2, 0), player.Frames.Single(f => f.Opcode == 1256).Body);
        if (changed) Check.Bytes(Client110GuildSocialExtPackets.TakableHongbaoCountNotice(1, 2), peer.Frames.Single().Body);
    }
}
