using Serve100.Game;
using Serve100.Host;
using Serve100.Protocol;
using Coordinator = Serve100.Host.Client110BakalRaidModule.Client110BakalRaidCoordinator;

namespace Serve100.Tests;

public static partial class Client110BakalRaidTests
{

    private static async Task<BakalHarness> RosterLeader(Coordinator coordinator, Client110BakalRaidOptions options)
    {
        var a = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await a.SendAsync(656, BuildC656(8, "Roster"), 1);
        return a;
    }

    private static byte[] RosterOrder(uint action, uint uid, uint value)
        => new PacketWriter(12).U32(action).U32(uid).U32(value).Bytes();

    private static Coordinator.BakalMemberRecord RosterMember(ushort uid, byte team, byte slot)
        => new(Guid.NewGuid(), $"cloud:{uid}", uid, $"P{uid}", "P"u8.ToArray(), 0, 0, 110, team, slot);

    private static Client110BakalRaidOptions RosterOptions()
        => new(StrictGates: false, EnableInvaderWaveTimer: false);

    private static async Task MissingMember376(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        var reply = await a.SendAsync(661, RosterOrder(0, changed ? 1042u : leader.CharacterId, 2), 2);
        Check.Equal((byte)(changed ? 0 : 2), leader.PartyIndex);
        Check.Equal((byte)(changed ? 0 : 1), reply.Single(x => x.Opcode == 661).Body[0]);
    }

    private static async Task UnknownOrder377(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        var reply = await a.SendAsync(661, RosterOrder(changed ? uint.MaxValue : 2u, leader.CharacterId, changed ? 2u : 21u), 2);
        Check.Equal((byte)(changed ? 0 : 2), leader.PartyIndex);
        Check.Equal((byte)(changed ? 0 : 1), reply.Single(x => x.Opcode == 661).Body[0]);
    }

    private static async Task TransferSlot378(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        leader.PartyIndex = 1;
        if (!changed) raid.Members.Add(RosterMember(1010, 2, 0));
        raid.StartRaid(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 3600);
        await a.SendAsync(661, RosterOrder(0, leader.CharacterId, 2), 2);
        Check.Equal((byte)2, leader.PartyIndex);
        Check.Equal((byte)(changed ? 0 : 1), leader.PartySlot);
    }

    private static async Task ReservedSlot379(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        leader.PartyIndex = 1;
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        raid.StartRaid(now, 3600);
        for (byte n = 0; n < 3; n++) raid.Members.Add(RosterMember((ushort)(1100 + n), 2, n));
        var held = RosterMember(1110, 2, 3);
        raid.DisconnectedSlots.Add((held.Account, held.CharacterId), new(held, now + (changed ? 300 : -1)));
        await a.SendAsync(661, RosterOrder(1, leader.CharacterId, 2), 2);
        Check.Equal((byte)(changed ? 1 : 2), leader.PartyIndex);
        Check.Equal((byte)(changed ? 0 : 3), leader.PartySlot);
    }

    private static async Task ClearedRoster380(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        var target = RosterMember(1002, 2, 0);
        raid.Members.Add(target);
        if (changed) raid.StateRaw = Client110BakalRaidModule.RaidStateCleared;
        var reply = await a.SendAsync(661, RosterOrder(5, target.CharacterId, 0), 2);
        Check.Equal(changed, raid.Members.Contains(target));
        Check.Equal((byte)(changed ? 0 : 1), reply.Single(x => x.Opcode == 661).Body[0]);
    }

    private static async Task RefreshBuff381(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        var party = raid.Parties[0];
        party.AddOrRefreshBuff(1, 110);
        party.AddOrRefreshBuff(2, 140);
        Check.True(party.PurgeExpiredBuffs(110));
        party.AddOrRefreshBuff(changed ? 2u : 3u, 200);
        Check.Equal(1, party.BuffSlots.Count(s => s.BuffId == 2));
        Check.Equal(changed ? 200u : 140u, party.BuffSlots[1].ExpireUnixSec);
        Check.Equal(changed ? Client110BakalRaidPackets.BuffIdNone : 3u, party.BuffSlots[0].BuffId);
    }

    private static async Task RestartBuff382(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        raid.StartRaid(1000, 3600);
        var party = raid.Parties[2];
        party.AddOrRefreshBuff(3, 1080);
        if (changed) raid.StartRaid(1010, 3600);
        Check.Equal(changed ? Client110BakalRaidPackets.BuffIdNone : 3u, party.BuffSlots[0].BuffId);
    }

    private static async Task ForeignUpdate383(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        var oldTitle = raid.TitleBytes;
        var reply = await a.SendAsync(662, BuildC662((byte)(changed ? 7 : 8), "Revised"), 2);
        Check.Equal(!changed, raid.IsHard);
        Check.Equal(changed, oldTitle.SequenceEqual(raid.TitleBytes));
        Check.Equal((byte)(changed ? 0 : 1), reply.Single(x => x.Opcode == 662).Body[0]);
    }

    private static async Task AdmissionMode384(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        raid.PendingAdmissionId = Guid.NewGuid();
        if (!changed) raid.PendingAdmissionId = Guid.Empty;
        var reply = await a.SendAsync(662, BuildC662(8, "Difficulty"), 2);
        Check.Equal(!changed, raid.IsHard);
        Check.Equal((byte)(changed ? 0 : 1), reply.Single(x => x.Opcode == 662).Body[0]);
    }

    private static async Task CountdownRoster385(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        leader.PartyIndex = 1;
        if (changed) raid.StartRaid(1000, 3600, startInPreparingState: true);
        await a.SendAsync(661, RosterOrder(0, leader.CharacterId, 0), 2);
        Check.Equal((byte)(changed ? 1 : 0), leader.PartyIndex);
    }

    private static async Task AbortAction386(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        leader.PartyIndex = 1;
        raid.StartRaid(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 3600);
        await a.SendAsync(2088, BuildLifecycleVote((byte)(changed ? 255 : 1), 0), 2);
        Check.Equal(changed ? Client110BakalRaidModule.RaidStateRunning : Client110BakalRaidModule.RaidStateRecruiting, raid.StateRaw);
    }

    private static async Task VoteChoice387(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        leader.PartyIndex = 1;
        raid.Members.Add(RosterMember(1020, 1, 1));
        raid.Members.Add(RosterMember(1021, 1, 2));
        raid.Members.Add(RosterMember(1022, 1, 3));
        raid.StartRaid(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 3600);

        var vote = new Coordinator.BakalVoteSession(7);
        foreach (var member in raid.Members) vote.MemberStates[member.CharacterId] = 0;
        vote.MemberStates[1020] = 1;
        raid.ActiveVote = vote;
        var frames = await a.SendAsync(2088, BuildLifecycleVote((byte)(changed ? 3 : 2), 7), 2);
        Check.Equal(changed ? 0u : 2u, vote.MemberStates[leader.CharacterId]);
        Check.Equal(!changed, frames.Any(p => p.Opcode == Client110BakalRaidPackets.VoteUpdateNoticeOpcode));
    }

    private static async Task BallotRetry388(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        leader.PartyIndex = 1;
        raid.Members.Add(RosterMember(1020, 1, 1));
        raid.Members.Add(RosterMember(1021, 1, 2));
        raid.Members.Add(RosterMember(1022, 1, 3));
        raid.StartRaid(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 3600);

        await a.SendAsync(2088, BuildLifecycleVote(1, 0), 2);
        var first = raid.ActiveVote!;
        if (!changed) raid.Members.RemoveRange(2, 2);
        await a.SendAsync(2088, BuildLifecycleVote(1, 0), 3);
        Check.Equal(changed, ReferenceEquals(first, raid.ActiveVote));
        Check.Equal(changed ? 4 : 2, raid.ActiveVote!.MemberStates.Count);
    }

    private static async Task BallotReplay389(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        leader.PartyIndex = 1;
        raid.Members.Add(RosterMember(1020, 1, 1));
        raid.Members.Add(RosterMember(1021, 1, 2));
        raid.Members.Add(RosterMember(1022, 1, 3));
        raid.StartRaid(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 3600);

        await a.SendAsync(2088, BuildLifecycleVote(1, 0), 2);
        var ballot = raid.ActiveVote!;
        if (!changed) raid.ActiveVote = null;
        var frames = await a.SendAsync(660, new PacketWriter(4).U32(raid.WireRaidId).Bytes(), 3);
        var expected = Client110BakalRaidPackets.BakalVoteOpenN2351(ballot.ToView(voteStatus: 0));
        Check.Equal(changed, frames.Any(p => p.Opcode == Client110BakalRaidPackets.VoteOpenNoticeOpcode && p.Body.SequenceEqual(expected)));
    }

    private static async Task LeaveTarget390(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        var reply = await a.SendAsync(657, new PacketWriter(2).U16(changed ? (ushort)1010 : leader.CharacterId).Bytes(), 2);
        Check.Equal(changed, coordinator.TryGetRaidId(a.Context.Session.Id).HasValue);
        Check.Equal((byte)(changed ? 0 : 1), reply.Single(x => x.Opcode == 657).Body[0]);
    }

    private static async Task RosterSelect(BakalHarness player, ushort id, long generation)
    {
        var session = player.Context.Session;
        var before = session.Snapshot.Get<LocalAccountSnapshot>()!;
        var actor = before.Selected! with { Id = id, Name = $"P{id}" };
        var owner = before with { Account = $"cloud:{id}", Selected = actor, Characters = [actor] };
        var channel = session.Snapshot.Get<LocalChannelState>()! with { SelectionGeneration = generation };
        await session.SubmitAsync(new SeedStateCommand(owner, channel));
    }

    private sealed class BakalRosterPeers
    {
        public readonly List<RouteContext> All = [];
        public readonly List<(Guid Session, ushort Opcode, Func<bool> Guard)> Queued = [];
        public bool Accept { get; set; } = true;

        public RouteContext Connect(BakalHarness player)
        {
            var peer = player.Context with
            {
                OnlinePeers = () => All,
                FindOnlinePeer = sid => All.FirstOrDefault(x => x.Session.Id == sid),
                TrySendBatch = (frames, guard) =>
                {
                    if (!Accept || !guard()) return false;
                    foreach (var frame in frames)
                        Queued.Add((player.Context.Session.Id,
                            PacketCodec.Decode(frame, TransportKind.Game, PacketDirection.ServerToClient).Opcode, guard));
                    return true;
                }
            };
            All.Add(peer);
            return peer;
        }
    }

    private static Task<RouteResult> RosterRequest(Coordinator coordinator, RouteContext sender, ushort target)
    {
        var body = new PacketWriter(15).U16(target).U8(10).U32(55000).U32(1).U32(0).Bytes();
        return coordinator.HandleRecruitApplyAsync(
            new(TransportKind.Game, PacketDirection.ClientToServer, 1, 10, 2, false, body, body),
            sender, CancellationToken.None).AsTask();
    }

    private static Task<RouteResult> RosterReply(Coordinator coordinator, RouteContext sender, ushort target, bool accept = true)
    {
        var writer = new PacketWriter(9).U16(target).U8(10).U32(0);
        if (!accept) writer.U16(0x85);
        var body = writer.Bytes();
        return coordinator.HandleRecruitReplyAsync(
            new(TransportKind.Game, PacketDirection.ClientToServer, 1, 11, 3, false, body, body),
            sender, CancellationToken.None).AsTask();
    }

    private static async Task ApplicantScope391(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        await RosterRequest(coordinator, other, leader.CharacterId);
        Check.True(raid.PendingApplicants.ContainsKey(1002));
        if (changed) await RosterSelect(b, 1002, 2);
        await RosterReply(coordinator, captain, 1002);
        Check.Equal(!changed, raid.FindMember(other.Session.Id) is not null);
        Check.True(!raid.PendingApplicants.ContainsKey(1002));
    }

    private static async Task InviteScope392(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        await RosterRequest(coordinator, captain, 1002);
        Check.True(raid.PendingApplicants[1002].IsInvite);
        if (changed) await RosterSelect(b, 1002, 2);
        await RosterReply(coordinator, other, leader.CharacterId);
        Check.Equal(!changed, raid.FindMember(other.Session.Id) is not null);
        Check.True(!raid.PendingApplicants.ContainsKey(1002));
    }

    private static async Task InvitationExit393(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        if (changed)
        {
            await b.SendAsync(656, BuildC656(8, "Rewards"), 4);
            var existing = GetLifecycleRaid(coordinator, b);
            existing.StateRaw = Client110BakalRaidModule.RaidStateCleared;
            await RosterRequest(coordinator, captain, 1002);
            Check.Equal(existing.WireRaidId, coordinator.TryGetRaidId(other.Session.Id));
            Check.True(!raid.PendingApplicants.ContainsKey(1002));
        }
        else
        {
            await RosterRequest(coordinator, captain, 1002);
            Check.True(raid.PendingApplicants[1002].IsInvite);
        }
    }

    private static async Task CreateRaid394(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        await RosterRequest(coordinator, other, leader.CharacterId);
        if (changed)
        {
            await b.SendAsync(656, BuildC656(8, "Second"), 4);
            await b.SendAsync(657, new PacketWriter(2).U16(1002).Bytes(), 5);
        }
        Check.Equal(!changed, raid.PendingApplicants.ContainsKey(1002));
    }

    private static async Task QueueRefusal395(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        peers.Accept = !changed;
        var result = await RosterRequest(coordinator, other, leader.CharacterId);
        Check.Equal(changed ? "Client110BakalApplyRejected" : "Client110BakalApplied", result.Outcome);
        Check.Equal(!changed, raid.PendingApplicants.ContainsKey(1002));
    }

    private static async Task RecruitFrame396(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        await RosterRequest(coordinator, other, leader.CharacterId);
        var first = peers.Queued.Single(x => x.Opcode == 7).Guard;
        if (changed) await RosterRequest(coordinator, other, leader.CharacterId);
        Check.Equal(!changed, first());
        Check.True(peers.Queued.Last(x => x.Opcode == 7).Guard());
    }

    private static async Task DeclineRecipient397(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        await RosterRequest(coordinator, other, leader.CharacterId);
        await RosterReply(coordinator, captain, 1002, accept: false);
        var decline = peers.Queued.Single(x => x.Opcode == 8).Guard;
        if (changed) await RosterSelect(b, 1002, 2);
        Check.Equal(!changed, decline());
    }

    private static async Task JoinedRoster398(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        await RosterRequest(coordinator, other, leader.CharacterId);
        await RosterReply(coordinator, captain, 1002);
        var joined = peers.Queued.Single(x => x.Session == other.Session.Id && x.Opcode == 578).Guard;
        if (changed) await b.SendAsync(657, new PacketWriter(2).U16(1002).Bytes(), 5);
        Check.Equal(!changed, joined());
    }

    private static async Task LeadershipChange399(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        raid.Members.Add(RosterMember(1003, 1, 0));
        if (changed) await RosterRequest(coordinator, captain, 1002);
        else await RosterRequest(coordinator, other, leader.CharacterId);
        Check.True(raid.PendingApplicants.ContainsKey(1002));
        await a.SendAsync(661, RosterOrder(4, 1003, 0), 3);
        Check.Equal(raid.FindMemberByUid(1003)!.SessionId, raid.LeaderSessionId);
        Check.Equal(!changed, raid.PendingApplicants.ContainsKey(1002));
    }

    private static async Task RaidIndex400(bool changed)
    {
        var options = RosterOptions();
        var coordinator = new Coordinator(options);
        await using var a = await RosterLeader(coordinator, options);
        var raid = GetLifecycleRaid(coordinator, a);
        var leader = raid.Members.Single();

        await using var b = await CreateHarnessAsync(82, 152, 2, options, coordinator);
        await RosterSelect(b, 1002, 1);
        var peers = new BakalRosterPeers();
        var captain = peers.Connect(a);
        var other = peers.Connect(b);

        if (changed)
            typeof(Coordinator).GetField("_nextRaidIndex", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic)!.SetValue(coordinator, (ushort)1);
        await b.SendAsync(656, BuildC656(8, "Next"), 4);
        Check.True(ReferenceEquals(raid, GetLifecycleRaid(coordinator, a)));
        Check.Equal(raid.WireRaidId + 1, coordinator.TryGetRaidId(other.Session.Id));
    }
}
