using System.Reflection;
using Serve100.Game;
using Serve100.Host;
using Serve100.Protocol;
using Coord = Serve100.Host.Client110BakalRaidModule.Client110BakalRaidCoordinator;
using Packets = Serve100.Protocol.Client110BakalRaidPackets;

namespace Serve100.Tests;

public static partial class Client110BakalRound2AuctionTests
{
    private static WirePacket Request(ushort opcode, byte[] body)
        => new(TransportKind.Game, PacketDirection.ClientToServer, 1, opcode, 7, false, body, []);

    private static async ValueTask SwitchCharacter(Player player)
    {
        var session = player.Context.Session;
        var account = session.Snapshot.Get<LocalAccountSnapshot>()!;
        var other = account.Selected! with { Id = 2001 };
        await session.SubmitAsync(new Seed(account with { Selected = other, Characters = [other] }));
    }

    private static async Task AuctionWallet(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var lot = f.Clear().CurrentLot!;
        var session = f.Anchor.Context.Session;
        var wallet = session.Snapshot.Get<LocalAssetsSnapshot>()!;
        if (changed) await session.SubmitAsync(new Seed(wallet with { Epoch = wallet.Epoch + 1 }));
        var outcome = await f.Bid(f.Anchor, 0, lot.StartPrice);
        Check.Equal(changed ? "Client110BakalBidRejected" : "Client110BakalBidAccepted", outcome.Outcome);
        Check.Equal(changed ? 0u : lot.StartPrice, lot.HighestPrice);
    }

    private static async Task PendingAuction(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var auction = f.Clear();
        var lot = auction.CurrentLot!;
        if (changed) f.Raid.PendingEndingAuctionSessions.Add(f.Anchor.Context.Session.Id);
        long due = auction.LotDueUtcMs;
        f.Clock.AdvanceSeconds(1);
        var outcome = await f.Bid(f.Anchor, 0, lot.StartPrice);
        Check.Equal(changed ? "Client110BakalBidRejected" : "Client110BakalBidAccepted", outcome.Outcome);
        Check.Equal(changed, auction.LotDueUtcMs == due);
    }

    private static ValueTask Replay(Fixture f, RouteContext context)
        => (ValueTask)typeof(Coord).GetMethod("ReplayAuctionIfOpenAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(f.Coordinator, [f.Raid.WireRaidId, context, (ushort)7, CancellationToken.None, true])!;

    private static async Task ReplaySelection(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        f.Clear();
        Func<bool>? guard = null;
        var peer = f.Anchor.Context with { TrySendBatch = (_, current) => { guard = current; return true; } };
        await Replay(f, peer);
        Check.True(guard is not null && guard());
        if (changed) await Reselect(f.Anchor);
        Check.Equal(!changed, guard!());
    }

    private static async Task ReplayRefusal(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        f.Clear();
        var session = f.Anchor.Context.Session;
        await session.SubmitAsync(new Seed(new LocalChannelState(LocalChannelKind.Town, Ready: true)));
        f.Raid.PendingEndingAuctionSessions.Add(session.Id);
        int attempts = 0, direct = 0;
        f.Anchor.OnSend = _ => { direct++; return ValueTask.CompletedTask; };
        var peer = f.Anchor.Context with { TrySendBatch = (_, _) => { attempts++; return !changed; } };
        await Replay(f, peer);
        Check.Equal(1, attempts);
        Check.Equal(0, direct);
        Check.Equal(changed, f.Raid.PendingEndingAuctionSessions.Contains(session.Id));
    }

    private static async Task HeldAuctionRoster(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        long now = f.Clock.GetUtcNow().ToUnixTimeSeconds();
        f.HoldMember(1003, 2, changed ? now + 10 : now);
        var notices = new List<(ushort Opcode, byte[] Body)>();
        typeof(Coord).GetMethod("CompleteRaidAndOpenAuctionLocked", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(f.Coordinator, [f.Raid, notices, false]);
        var expected = f.Raid.GetRewardParticipants(now).Select(m => new LocalRaidBiddingJoinView(m.CharacterId, true)).ToArray();
        Check.Equal(changed ? 3 : 2, expected.Length);
        Check.Bytes(Packets.BiddingJoinState(expected), notices.Single(x => x.Opcode == Packets.BiddingJoinStateNoticeOpcode).Body);
    }

    private static Coord.BakalCardCompletion PendingCard(Fixture f)
    {
        f.Raid.StateRaw = Client110BakalRaidModule.RaidStateCleared;
        var state = f.SetLastStrikeCompletion();
        state.CampReturned.UnionWith(f.Raid.Members.Select(m => m.SessionId));
        state.CardRecipients.Add(f.Anchor.Context.Session.Id);
        state.PendingSessions.Add(f.Anchor.Context.Session.Id);
        state.CardsStarted = true;
        state.CardsDueUnixSec = f.Clock.GetUtcNow().ToUnixTimeSeconds() + 20;
        return state;
    }

    private static ValueTask<RouteResult> ConfirmCards(Fixture f)
        => f.Coordinator.HandleSelectRewardCardAsync(Request(652, [0xFE, 0]), f.Anchor.Context, default);

    private static async Task CardOwner(bool changed)
    {
        await using var f = await Fixture.CreateAsync(ending: true);
        var completion = PendingCard(f);
        if (changed) f.Anchor.OnSend = async _ => await Reselect(f.Anchor);
        await ConfirmCards(f);
        Check.Equal(!changed, completion.CardsDone.Contains(f.Anchor.Context.Session.Id));
        Check.Equal(changed, completion.PendingSessions.Contains(f.Anchor.Context.Session.Id));
    }

    private static async Task CardRound(bool changed)
    {
        await using var f = await Fixture.CreateAsync(ending: true);
        var original = PendingCard(f);
        if (changed) f.Anchor.OnSend = _ => { PendingCard(f); return ValueTask.CompletedTask; };
        var result = await ConfirmCards(f);
        Check.Equal(changed ? "Client110BakalCardCompletionIgnored" : "Client110BakalCardCompletionRecorded", result.Outcome);
        Check.Equal(changed, f.Raid.CardCompletion!.PendingSessions.Contains(f.Anchor.Context.Session.Id));
        Check.Equal(!changed, original.CardsDone.Contains(f.Anchor.Context.Session.Id));
    }

    private static async Task MovieConfirm(bool changed)
    {
        await using var f = await Fixture.CreateAsync(ending: true);
        var state = PendingCard(f);
        state.MovieRecipients.Add(f.Anchor.Context.Session.Id);
        if (changed) f.Anchor.OnSend = async _ => await Reselect(f.Anchor);
        await f.Coordinator.HandleEndingMovieAsync(Request(651, [1]), f.Anchor.Context, default);
        Check.Equal(!changed, state.MovieFinishRequested);
    }

    private static async Task MovieSequence(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var state = PendingCard(f);
        int count = 0;
        f.Anchor.OnSend = async _ => { if (++count == 1 && changed) await Reselect(f.Anchor); };
        await (ValueTask)typeof(Coord).GetMethod("PublishEndingMovieToMemberAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(f.Coordinator, [f.Raid.WireRaidId, state, f.Anchor.Context])!;
        Check.Equal(changed ? 1 : state.MovieNotices.Count, count);
        Check.Equal(!changed, state.MovieRecipients.Contains(f.Anchor.Context.Session.Id));
        Check.Equal(!changed, state.MovieDueUnixSec.HasValue);
    }

    private static async Task<Coord.BakalCardCompletion> EndingAtCamp(Fixture f)
    {
        var notices = new List<(ushort, byte[])>();
        typeof(Coord).GetMethod("CompleteRaidAndOpenAuctionLocked", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(f.Coordinator, [f.Raid, notices, true]);
        var completion = f.Raid.CardCompletion!;
        completion.MovieEnded = true;
        completion.CampReturned.UnionWith(f.Raid.Members.Select(m => m.SessionId));
        completion.CampReady.Add(f.Anchor.Context.Session.Id);
        await f.Anchor.Context.Session.SubmitAsync(new Seed(new LocalChannelState(LocalChannelKind.SpecialLobby,
            Ready: true, Position: new LocalTownPoint(Packets.TownId, Packets.MainBaseAreaId, 500, 220, 0))));
        return completion;
    }

    private static ValueTask AdvanceEnding(Fixture f)
        => (ValueTask)typeof(Coord).GetMethod("AdvanceEndingPresentationAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(f.Coordinator, [f.Raid.WireRaidId, f.Anchor.Context])!;

    private static async Task CardsSequence(bool changed)
    {
        await using var f = await Fixture.CreateAsync(ending: true);
        var state = await EndingAtCamp(f);
        int cards = 0;
        f.Anchor.OnSend = async frame =>
        {
            if (frame.Opcode == Packets.RewardCardsNoticeOpcode && ++cards == 1 && changed)
                await Reselect(f.Anchor);
        };
        await AdvanceEnding(f);
        Check.Equal(changed ? 1 : 2, cards);
        Check.Equal(!changed, state.CardRecipients.Contains(f.Anchor.Context.Session.Id));
        Check.Equal(!changed, state.CardsStarted);
        Check.True(state.CardsSending.Count == 0);
    }

    private static async Task<Coord.BakalCardCompletion> ReadyForOpening(Fixture f)
    {
        var state = await EndingAtCamp(f);
        state.CardRecipients.Add(f.Anchor.Context.Session.Id);
        state.CardsStarted = true;
        state.CardsDueUnixSec = f.Clock.GetUtcNow().ToUnixTimeSeconds();
        return state;
    }

    private static ValueTask OpenAfterCards(Fixture f)
        => (ValueTask)typeof(Coord).GetMethod("TryOpenAuctionAfterCardsAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(f.Coordinator, [f.Raid.WireRaidId, f.Anchor.Context, CancellationToken.None])!;

    private static async Task OpenReadiness(bool changed)
    {
        await using var f = await Fixture.CreateAsync(ending: true);
        var state = await ReadyForOpening(f);
        if (changed) await Reselect(f.Anchor);
        await OpenAfterCards(f);
        Check.Equal(changed, ReferenceEquals(state, f.Raid.CardCompletion));
        Check.Equal(!changed, f.Raid.Auction is not null);
    }

    private static async Task OpenRecipients(bool changed)
    {
        await using var f = await Fixture.CreateAsync(ending: true);
        await ReadyForOpening(f);
        Func<bool>? current = null;
        f.Anchor.Context = f.Anchor.Context with { TrySendBatch = (_, guard) => { current = guard; return true; } };
        await OpenAfterCards(f);
        Check.True(current is not null && current());
        if (changed) await Reselect(f.Anchor);
        Check.Equal(!changed, current!());
    }

    private static async Task OpenRefusal(bool changed)
    {
        await using var f = await Fixture.CreateAsync(ending: true);
        await ReadyForOpening(f);
        int attempts = 0, direct = 0;
        f.Anchor.Context = f.Anchor.Context with { TrySendBatch = (_, _) => { attempts++; return !changed; } };
        f.Anchor.OnSend = _ => { direct++; return ValueTask.CompletedTask; };
        await OpenAfterCards(f);
        Check.Equal(1, attempts);
        Check.Equal(0, direct);
        Check.Equal(changed, f.Raid.PendingEndingAuctionSessions.Contains(f.Anchor.Context.Session.Id));
        if (changed)
        {
            await Replay(f, f.Anchor.Context with { TrySendBatch = (_, _) => true });
            Check.True(!f.Raid.PendingEndingAuctionSessions.Contains(f.Anchor.Context.Session.Id));
        }
    }

    private static async Task CampBanner(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var state = f.SetLastStrikeCompletion();
        Func<bool>? guard = null;
        var route = f.Anchor.Context with
        {
            SendCompletedAsync = (_, check, _) =>
            {
                guard = check;
                throw new IOException("banner writer disconnected");
            },
            TrySendProjection = (_, _, _) => throw new InvalidOperationException("unexpected camp projection")
        };
        await Check.ThrowsAsync<IOException>(() => f.TeleportLastStrike(route, state));
        Check.True(guard is not null && guard());
        if (changed) await Reselect(f.Anchor);
        Check.Equal(!changed, guard!());
        Check.True(state.MovieRecipients.Count == 0 && state.CampReturned.Count == 0);
    }

    private static async Task RewardOwner(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        f.Clear();
        var session = f.Anchor.Context.Session;
        var account = session.Snapshot.Get<LocalAccountSnapshot>()!;
        if (changed) await session.SubmitAsync(new Seed(account with { Phase = LocalEntryPhase.Exited }));
        await f.Coordinator.FlushPendingRewardsIfReadyAsync(f.Anchor.Context, 0, default);
        Check.Equal(changed ? 0 : 1, f.Delivered.Count);
        if (changed) await session.SubmitAsync(new Seed(account));
        await f.Coordinator.FlushPendingRewardsIfReadyAsync(f.Anchor.Context, 0, default);
        Check.Equal(1, f.Delivered.Count);
        Check.Equal("bakal_raid_flip", f.Delivered.Single().ContentCode);
    }

    private static async Task TargetBounds(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        f.Raid.PartyTargetLocations[0] = 24;
        var body = new PacketWriter().U32(0).U32(0).U32(changed ? 55u : 54u).Bytes();
        int sent = 0;
        f.Anchor.OnSend = _ => { sent++; return ValueTask.CompletedTask; };
        await f.Coordinator.HandleLeaderTargetMarkAsync(Request(1634, body), f.Anchor.Context, default);
        Check.Equal(changed ? 24u : 54u, f.Raid.PartyTargetLocations[0]);
        Check.Equal(changed ? 0 : 1, sent);
    }

    private static ValueTask<RouteResult> Support(Fixture f, uint id)
        => f.Coordinator.HandleUseBuffAsync(Request(2071, new PacketWriter().Raw(new byte[13]).U32(id).Bytes()), f.Anchor.Context, default);

    private static async Task SupportOwner(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        f.Raid.InitialOptionsApplied = true;
        f.Raid.ConsumableStocks[1] = 1;
        if (changed) await SwitchCharacter(f.Anchor);
        await Support(f, Packets.RaidBuffAddCoin);
        Check.Equal(changed ? 1 : 0, (int)f.Raid.ConsumableStocks[1]);
        Check.Equal(changed ? 0u : 3u, f.Raid.Parties[0].BonusReviveCoins);
    }

    private static async Task ExpiredSlot(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var slots = f.Raid.Parties[0].BuffSlots;
        uint now = (uint)f.Clock.GetUtcNow().ToUnixTimeSeconds();
        for (int i = 0; i < slots.Length; i++) slots[i] = new((uint)i + 5, now + 90);
        slots[1] = changed ? new Client110BakalBuffSlot(6, now) : Client110BakalBuffSlot.Empty;
        f.Raid.InitialOptionsApplied = true;
        f.Raid.ConsumableStocks[2] = 1;
        await Support(f, Packets.RaidBuffAddDamage);
        Check.Equal(5u, slots[0].BuffId);
        Check.Equal(Packets.RaidBuffAddDamage, slots[1].BuffId);
        Check.Equal(now + 30, slots[1].ExpireUnixSec);
    }

    private static async Task ClearedHp(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var monster = new Coord.BakalMonsterState(changed ? 0u : 12u, 19, 0, changed ? 0u : 9900u);
        f.Raid.MonstersByLocation[19] = monster;
        var body = new PacketWriter().Raw(new byte[13]).U8(1).U32(19).U32(3456).U8(4).Bytes();
        int sent = 0;
        f.Anchor.OnSend = _ => { sent++; return ValueTask.CompletedTask; };
        await f.Coordinator.HandleMonsterHpReportAsync(Request(2070, body), f.Anchor.Context, default);
        Check.Equal(changed ? 0u : 3456u, monster.HpPer10000);
        Check.Equal(changed ? 0 : 1, sent);
    }

    private static async Task DamageRemoval(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var raid = f.Raid;
        raid.Symbols[217] = 250;
        raid.LastPublishedSymbols[217] = 250;
        raid.Symbols[218] = 500;
        var body = new PacketWriter().U32(217).U32(1000).U8((byte)(changed ? 2 : 0)).Bytes();
        await f.Coordinator.HandleSymbolAsync(Request(654, body), f.Anchor.Context, default);
        Check.Equal(!changed, raid.Symbols.ContainsKey(217));
        Check.Equal(!changed, raid.LastPublishedSymbols.ContainsKey(217));
        Check.Equal(500u, raid.Symbols[218]);
        Check.Equal(changed ? 9500u : 8500u, raid.MonstersByLocation[24].HpPer10000);
    }

    private static async Task CombatOwner(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        if (changed) await SwitchCharacter(f.Anchor);
        byte[] stats = new byte[121];
        stats[25] = 43;
        int sent = 0;
        f.Anchor.OnSend = _ => { sent++; return ValueTask.CompletedTask; };
        await f.Coordinator.HandleCombatReportAsync(Request(2068, stats), f.Anchor.Context, default);
        Check.Equal(changed ? 0ul : 43ul, f.Raid.Members[0].CombatStats[0]);
        Check.Equal(changed ? 0 : 1, sent);
    }

    private static async Task HeldReport(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        long now = f.Clock.GetUtcNow().ToUnixTimeSeconds();
        f.HoldMember(1003, 2, changed ? now + 10 : now);
        f.Raid.DisconnectedSlots.Values.Single().Member.CombatStats[0] = 87;
        var notices = new List<(ushort Opcode, byte[] Body)>();
        typeof(Coord).GetMethod("CompleteRaidAndOpenAuctionLocked", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(f.Coordinator, [f.Raid, notices, false]);
        var body = notices.Single(x => x.Opcode == Packets.CombatReportResultNoticeOpcode).Body;
        Check.Equal(1296, body.Length);
        Check.Equal(changed ? 1003u : 0u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(216)));
        Check.Equal(changed ? 87uL : 0uL, System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(body.AsSpan(228)));
    }

    private static async Task PotionProjection(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var member = f.Raid.Members[1];
        member.RemainingPotionCount = 10;
        Func<bool>? valid = null;
        var peer = f.Peer.Context with { TrySendBatch = (_, check) => { valid = check; return true; } };
        var sender = f.Anchor.Context with { FindOnlinePeer = id => id == member.SessionId ? peer : null };
        var counts = new (Guid, uint)[] { (member.SessionId, 10) };
        await (ValueTask)typeof(Coord).GetMethod("SyncPartyPotionCountsAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(f.Coordinator, [sender, (ushort)7, counts, CancellationToken.None])!;
        Check.True(valid is not null && valid());
        if (changed) member.RemainingPotionCount--;
        Check.Equal(!changed, valid!());
    }

    private static async Task VoteSelection(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        if (changed) await SwitchCharacter(f.Anchor);
        var body = new PacketWriter().Raw(new byte[13]).U8(0).U32(0).Bytes();
        await f.Coordinator.HandleVoteAsync(Request(2088, body), f.Anchor.Context, default);
        Check.Equal(!changed, f.Raid.ActiveVote is not null);
        Check.Equal(changed ? 0u : 1u, f.Raid.NextVoteId);
    }

    private static async Task VoteRoomCleanup(bool changed)
    {
        await using var f = await Fixture.CreateAsync();
        var party = f.Raid.Parties[0];
        Guid id = f.Anchor.Context.Session.Id;
        Guid runId = Guid.NewGuid();
        party.ActiveDungeonId = 100003149;
        party.ResetCreatedRoomsForRun(runId, (1, 1), [id]);
        party.PendingPeerMovesBySession[id] = new(runId, 1, 2, []);
        party.PendingPhase2PublishRunId = runId;
        party.PendingPhase2ExpectedSessions.Add(id);
        var vote = new Coord.BakalVoteSession(7);
        vote.MemberStates[1001] = 1;
        vote.MemberStates[1002] = 0;
        f.Raid.ActiveVote = vote;
        var body = new PacketWriter().Raw(new byte[13]).U8((byte)(changed ? 1 : 2)).U32(7).Bytes();
        await f.Coordinator.HandleVoteAsync(Request(2088, body), f.Peer.Context, default);
        Check.Equal(changed ? Guid.Empty : runId, party.ActiveRunId);
        Check.Equal(changed ? Guid.Empty : runId, party.PendingPhase2PublishRunId);
        Check.Equal(!changed, party.CreatedRoomsBySession.ContainsKey(id));
        Check.Equal(!changed, party.PendingPeerMovesBySession.ContainsKey(id));
        Check.Equal(!changed, party.PendingPhase2ExpectedSessions.Contains(id));
    }
}
