using Serve100.Host;
using Serve100.Protocol;
using Serve100.Game;
using Serve100.Infrastructure.Resources;
using Serve100.Infrastructure.Storage;
using System.Collections.Immutable;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;

namespace Serve100.Tests;

internal static partial class LocalGuildTests
{
    public static IEnumerable<(string,Func<Task>)> Cases()
    {
        foreach (var test in GuildSocialCases()) yield return test;
        yield return("110CN B161 guild history includes accepted guild messages",()=>GuildHistory(6, "hello", 1));
        yield return("110CN B161 guild history excludes area messages",()=>GuildHistory(3, "hello", 0));
        yield return("110CN B161 guild history excludes rejected guild messages",()=>GuildHistory(6, " ", 0));
        yield return("110CN B162 guild invalid explicit packet id never takes newest",()=>TakeByChat("/抢红包 bad", 3, false));
        yield return("110CN B162 guild zero packet id never takes newest",()=>TakeByChat("/抢红包 0", 6, false));
        yield return("110CN B162 guild valid explicit packet id claims selected share",()=>TakeByChat("/抢红包 15", 3, true));
        yield return("110CN B163 guild whispering a packet command keeps the share",()=>TakeByChat("/抢红包", 1, false));
        yield return("110CN B163 guild guild command without id takes newest",()=>TakeByChat("/抢红包", 6, true));
        yield return("110CN B164 guild packet command cannot reward another selection during ACK",()=>ChatSelection(true));
        yield return("110CN B164 guild packet command tolerates an ordinary revision",()=>ChatSelection(false));
        yield return("110CN B165 guild rejected roster return keeps online presence",()=>GuildLogout(false));
        yield return("110CN B165 guild completed roster return notifies the peer",()=>GuildLogout(true));
        yield return("110CN B166 guild full width donation credits the same extension",()=>Donation("１０００", true));
        yield return("110CN B166 guild ordinary donation still credits the extension",()=>Donation("1000", true));
        yield return("110CN B166 guild replayed donation cannot award twice",()=>Donation("1000", false));
        yield return("110CN B167 guild completed donation cannot credit another guild",()=>DonationSelection(true));
        yield return("110CN B167 guild donation survives a stationary revision",()=>DonationSelection(false));
        yield return("110CN B168 guild demoted master cannot change grade permissions",()=>GradeAuthority(4));
        yield return("110CN B168 guild current master may change grade permissions",()=>GradeAuthority(1));
        yield return("110CN B169 guild title cannot be assigned to former member",()=>MemberTitle(false));
        yield return("110CN B169 guild title can be assigned to current member",()=>MemberTitle(true));
        yield return("110CN B170 guild hall cannot spend on a mismatched roster",()=>HallRoster(false));
        yield return("110CN B170 guild hall spends for a verified member",()=>HallRoster(true));
        yield return("110CN B171 guild trainer cannot switch before cooldown",()=>TrainerSwitch(179, false));
        yield return("110CN B171 guild trainer can switch at cooldown boundary",()=>TrainerSwitch(180, true));
        yield return("110CN B172 guild common craft start and cancel refresh peers",()=>CraftDelivery(true));
        yield return("110CN B172 guild individual craft stays private",()=>CraftDelivery(false));
        yield return("110CN B173 guild repeated hall input cannot debit twice",()=>HallReplay(false));
        yield return("110CN B173 guild fresh hall purchase remains available",()=>HallReplay(true));
        yield return("110CN B174 guild management refresh preserves extended permission mask",()=>GradeNotice(true));
        yield return("110CN B174 guild management refresh preserves legacy layout",()=>GradeNotice(false));
        yield return("110CN B175 guild queued member notices expire after guild switch",()=>QueuedGuildNotices(true));
        yield return("110CN B175 guild queued member notices survive an ordinary revision",()=>QueuedGuildNotices(false));
        yield return("110CN B176 guild entry ignores a different core guild before attendance",()=>GuildEntry(false));
        yield return("110CN B176 guild entry projects current guild and records attendance",()=>GuildEntry(true));
        yield return("110CN B177 guild member ranking excludes former high scorers",()=>MemberScore(false));
        yield return("110CN B177 guild member ranking keeps current high scorers",()=>MemberScore(true));
        yield return("110CN B178 guild repeated give request cannot create another packet",()=>GiveAgain(false));
        yield return("110CN B178 guild fresh give request creates a distinct packet",()=>GiveAgain(true));
        yield return("110CN B179 guild packet cannot consume a share beyond the coin cap",()=>PacketCapacity(49));
        yield return("110CN B179 guild last packet share may fill the coin cap exactly",()=>PacketCapacity(50));
        yield return("110CN B180 guild insufficient coin room preserves one-time reward",()=>SpecCapacity(99));
        yield return("110CN B180 guild one-time reward fills exact coin room",()=>SpecCapacity(100));
        yield return("110CN B241 guild replayed take leaves the other packet untouched",()=>RepeatTake(false));
        yield return("110CN B241 guild two separate takes claim different packets",()=>RepeatTake(true));
        yield return("110CN B242 guild former officer cannot issue a packet or collect the tier",()=>PayoutRoster(false));
        yield return("110CN B242 guild current member can issue a packet and collect the tier",()=>PayoutRoster(true));
        yield return("110CN B243 guild selection changed during the reward lookup blocks the old write",()=>PayoutSelection(true));
        yield return("110CN B243 guild movement during the reward lookup preserves the claim",()=>PayoutSelection(false));
        yield return("110CN B244 guild packet list does not reveal another selection history",()=>PacketPrivacy(true));
        yield return("110CN B244 guild packet list includes current guild details",()=>PacketPrivacy(false));
        yield return("110CN B245 guild zero score peers are ranked by ID before their first action",()=>EmptyRank(3, 3));
        yield return("110CN B245 guild positive scores precede absent extension rows",()=>EmptyRank(1, 2));
        yield return("110CN B246 guild member lookup follows the character name key",()=>NameLookup("cINema"));
        yield return("110CN B246 guild exact member name still resolves",()=>NameLookup("Cinema"));
        yield return("110CN B247 guild spec count excludes departed members retained for history",()=>SpecRoster(false));
        yield return("110CN B247 guild spec count includes new members with no history",()=>SpecRoster(true));
        yield return("110CN B248 guild attendance detail prefers the name after a rename",()=>AttendanceName("Previous"));
        yield return("110CN B248 guild attendance detail preserves an unchanged member",()=>AttendanceName("Cinema"));
        yield return("110CN B249 guild ranking retains the first guild beyond page ten",()=>DirectoryRank(301));
        yield return("110CN B249 guild ranking retains the last guild on page ten",()=>DirectoryRank(300));
        yield return("110CN B250 guild my rank skips disbanded high scorers",()=>JoinedRank(false));
        yield return("110CN B250 guild my rank keeps active high scorers",()=>JoinedRank(true));
        yield return("110CN B251 guild recommendations omit a deleted guild before taking top rows",()=>Recommendations(false));
        yield return("110CN B251 guild recommendations retain an existing guild",()=>Recommendations(true));
        yield return("110CN B252 guild first ranking query includes guild with no extension row",()=>DetachedRanking(false));
        yield return("110CN B252 guild existing ranking entry appears once",()=>DetachedRanking(true));
        yield return("110CN B253 guild attendance history reports only the room left under both caps",()=>AttendanceCredit(7));
        yield return("110CN B253 guild attendance with room reports the full award",()=>AttendanceCredit(100));
        yield return("110CN B254 guild late officer request cannot restore superseded permissions",()=>PermissionReplay(false));
        yield return("110CN B254 guild new officer request may change the same grade again",()=>PermissionReplay(true));
        yield return("110CN B255 guild cargo history keeps the original guild across a response switch",()=>CargoActor(true));
        yield return("110CN B255 guild cargo history records the current depositor once",()=>CargoActor(false));
        yield return("110CN B256 guild queued packet count expires when a character ID is reused",()=>PacketNotice(true));
        yield return("110CN B256 guild queued packet count tolerates movement",()=>PacketNotice(false));
        yield return("110CN B257 guild cancel cannot remove another hall station craft",()=>StationCancel(false));
        yield return("110CN B257 guild cancel accepts the station that started the craft",()=>StationCancel(true));
        yield return("110CN B258 guild hall refresh with another guild snapshot withholds member data",()=>RefreshHall(false));
        yield return("110CN B258 guild hall refresh with a current roster sends member data",()=>RefreshHall(true));
        yield return("110CN B259 guild a role switch during contribution lookup prevents stale rewards",()=>ClearCredit(true));
        yield return("110CN B259 guild a stable selection earns the contribution and coins",()=>ClearCredit(false));
        yield return("110CN B260 guild late prior-week request cannot reset new contributions and daily limits",()=>LateReset(true));
        yield return("110CN B260 guild forward reset clears old contributions and limits",()=>LateReset(false));
        foreach(var test in LocalGuildProgressPacketTests.Cases())yield return test;
        yield return("Native100 guild verified entry routes exist without obsolete90 search opcodes",Registration);
        yield return("Native100 guild request exact widths names and complete info member boundaries",Wire);
        yield return("Guild C339 and C1761 send hall state without enumerating online members",QueryChannels);
        yield return("Guild selected character read-only info does not require a ready town",SelectedReadOnly);
        yield return("Guild management roster uses native C1447 with durable grades and bounded continuation pages",ManagementRoster);
        yield return("Guild PVF creation gold and single founder proof preserve unrelated assets",Rules);
    }
    public static IEnumerable<(string,Func<Task>)> MySqlCases()
    {
        yield return("Guild MySQL creation fee member index rollback read-only replay and cold owner recovery",Lifecycle);
        yield return("Guild MySQL exact old-schema upgrade resumes creation prefix and rejects missing marked tables",SchemaUpgrade);
        yield return("Guild MySQL active published raid database upgrade preserves raid schemas and account facts",ActiveRaidUpgrade);
        yield return("Guild MySQL published78310 guild-v1 and five raid ledgers upgrade preserves old facts and retries idempotently",PublishedRaidUpgrade);
        yield return("Guild native real TCP opening and checked names never fabricate certification or permit unapproved creation",Tcp);
        yield return("PreGuild pristine first writer cloud authentication preflights old tables before upgrading guild schema",PreGuildAuthentication);
    }
    private static readonly DateTimeOffset GuildNow = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private sealed class GuildClient : IAsyncDisposable
    {
        public readonly GameSession Session;
        public readonly LocalGuildSnapshot Guild;
        public readonly LocalAccountSnapshot Account;
        public readonly Client110GuildStateStore Store = new();
        public readonly List<WirePacket> Frames = [];
        public RouteContext Context;

        public GuildClient()
        {
            Session = new GameSession(16, new QueryExecutor(LocalGuildGrowthHostTests.Fixture(Guid.NewGuid()).Guild));
            (Account, _, Guild) = LocalGuildGrowthHostTests.Fixture(Session.Id);
            Context = LocalGuildGrowthHostTests.Context(Session, Frames) with { Client110Bridge = true };
        }

        public async Task Select(LocalAccountSnapshot? account = null)
            => await Session.SubmitAsync(new SeedQueryAccount(account ?? Account));
        public ValueTask DisposeAsync() => Session.DisposeAsync();

        public ValueTask<RouteResult> Chat(string text, byte kind, IFrameHandler? inner = null)
        {
            var builder = new RouteTableBuilder();
            builder.AddUnique(RouteTableBuilder.GameKey(17),
                inner ?? Client110SocialModule.CommandRoutes().Single(r => r.Key.Opcode == 17).Value, "Chat");
            Client110GuildRuntimeBridge.Apply(builder, Store, null);
            return builder.Build().Single(r => r.Key.Opcode == 17).Value.HandleAsync(
                LocalGuildGrowthHostTests.Packet(17, 10, LocalGuildGrowthHostTests.ChatBody(text, kind)), Context, default);
        }
    }

    private static async Task GuildHistory(byte kind, string text, int expected)
    {
        await using var player = new GuildClient();
        await player.Select();
        var result = await player.Chat(text, kind);
        if (expected == 1) Check.Equal("Client110GuildChatDelivered", result.Outcome);
        var history = player.Store.Read(7, GuildNow, rec => rec.ChatHistory);
        Check.Equal(expected, history.Count);
        if (expected == 1) Check.Equal(text, history.Single().Text);
    }

    private static void SeedHongbao(GuildClient player)
        => player.Store.Mutate(7, GuildNow, rec =>
        {
            rec.Hongbaos.Add(new() { HongbaoId = 15, SenderName = "Peer", SenderCharacterId = 3,
                TotalShares = 5, RemainingShares = 5, TotalRewardAmount = 250, ExpiresAt = uint.MaxValue });
            return true;
        });

    private static async Task TakeByChat(string text, byte kind, bool accepted)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        await player.Chat(text, kind);
        Check.Equal(accepted ? 4 : 5, (int)player.Store.Read(7, GuildNow, rec => rec.Hongbaos.Single().RemainingShares));
        Check.Equal(accepted, player.Frames.Any(f => f.Opcode == 1298));
    }

    // 聊天命令使用同一份红包，私聊仍由原聊天处理器处理。

    private static async Task ChatSelection(bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        var actor = player.Account.Selected!;
        var next = changed ? actor with { Id = 4, Name = "Another" } : actor with { X = 55 };
        var send = player.Context.SendAsync;
        player.Context = player.Context with { SendAsync = async (bytes, token) =>
        {
            await send(bytes, token);
            if (player.Frames.Count == 1)
                await player.Select(player.Account with { Selected = next, Characters = [next] });
        }};
        await player.Chat("/抢红包", 6);
        Check.Equal(changed ? 0 : 1, player.Store.Read(7, GuildNow, rec => rec.Hongbaos.Single().Takers.Count));
    }

    private sealed class InnerRoute(Func<Task> run, string result) : IFrameHandler
    {
        public async ValueTask<RouteResult> HandleAsync(WirePacket packet, RouteContext context, CancellationToken token)
        {
            await run();
            return new(result);
        }
    }

    private static async Task GuildLogout(bool left)
    {
        await using var player = new GuildClient();
        await using var peer = new GuildClient();
        await player.Select();
        await SelectPeer(peer);
        var builder = new RouteTableBuilder();
        builder.AddUnique(RouteTableBuilder.GameKey(7), new InnerRoute(
            () => left ? player.Select(player.Account with { Selected = null, Phase = LocalEntryPhase.CharacterList })
                : Task.CompletedTask, left ? "Returned" : "Rejected"), "Roster");
        Client110GuildRuntimeBridge.Apply(builder, player.Store, null);
        await builder.Build().Single(r => r.Key.Opcode == 7).Value.HandleAsync(
            LocalGuildGrowthHostTests.Packet(7, 1, []), player.Context with { OnlinePeers = () => [peer.Context] }, default);
        Check.Equal(left ? 1 : 0, peer.Frames.Count(f => f.Opcode == 64));
    }

    private static Task SelectPeer(GuildClient peer, uint guild = 7, byte grade = 4)
    {
        var actor = peer.Account.Selected!;
        var next = actor with { Id = 3, Name = "Peer", Gameplay = actor.Gameplay with { Guild = new(guild, "Alpha", grade, 1) } };
        return peer.Select(peer.Account with { Account = "cloud:3", Selected = next, Characters = [next] });
    }

    private static async Task Donation(string amount, bool changed)
    {
        await using var player = new GuildClient();
        await player.Select();
        await player.Chat("/公会捐献 " + amount, 6, new InnerRoute(() => Task.CompletedTask,
            changed ? "LocalGuildGrowthChanged" : "LocalGuildGrowthReplayed"));
        Check.Equal(changed ? 10u : 0u, player.Store.Read(7, GuildNow, rec => rec.PublicFunds));
    }

    private static async Task DonationSelection(bool moved)
    {
        await using var player = new GuildClient();
        await player.Select();
        var actor = player.Account.Selected!;
        var next = moved ? actor with { Gameplay = actor.Gameplay with { Guild = new(9, "Other", 4, 1) } } : actor;
        await player.Chat("/公会捐献 1000", 3, new InnerRoute(
            () => player.Select(player.Account with { Selected = next, Characters = [next] }), "LocalGuildGrowthChanged"));
        Check.Equal(0u, player.Store.Read(9, GuildNow, rec => rec.PublicFunds));
        Check.Equal(moved ? 0u : 10u, player.Store.Read(7, GuildNow, rec => rec.PublicFunds));
    }

    private static ValueTask<RouteResult> Manage(GuildClient player, LocalGuildSnapshot guild, ushort opcode, byte[] body)
        => Client110GuildManageModule.Routes(player.Store, new SelectedGuildStore(guild), () => GuildNow)
            .Single(r => r.Key.Opcode == opcode).Value.HandleAsync(
                LocalGuildGrowthHostTests.Packet(opcode, 11, body), player.Context, default);

    private static async Task GradeAuthority(byte grade)
    {
        await using var player = new GuildClient();
        await player.Select();
        var guild = player.Guild with { Members = [player.Guild.Members[0] with { Grade = grade }, new(3, "Peer", 0, 0, 22, grade == 4 ? (byte)1 : (byte)4)] };
        await Manage(player, guild, 740, [3, 52, 18, 0, 0]);
        Check.Equal(grade == 1, player.Store.Read(7, GuildNow, rec => rec.GradePermissions[3] == 0x1234));
    }

    private static async Task MemberTitle(bool present)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec => Client110GuildStateStore.EnsureMember(rec, 3, "Peer", GuildNow));
        var guild = player.Guild;
        if (present) guild = guild with { Members = guild.Members.Add(new(3, "Peer", 0, 0, 22, 4)) };
        await Manage(player, guild, 125, new PacketWriter().Block("Peer"u8).Block("Ace"u8).Bytes());
        Check.Equal(present, player.Store.Read(7, GuildNow, rec => rec.Members[3].CustomTitle == "Ace"));
    }

    private static ValueTask<RouteResult> Hall(GuildClient player, uint action, uint arg,
        DateTimeOffset? now = null, LocalGuildSnapshot? guild = null, uint npc = 0)
    {
        var handler = Client110GuildHallModule.WrapHallAction(new InnerRoute(() => Task.CompletedTask, "Unused"),
            player.Store, guild is null ? null : new SelectedGuildStore(guild), () => now ?? GuildNow);
        byte[] body = new byte[69];
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(13), action);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(17), npc);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(21), arg);
        return handler.HandleAsync(LocalGuildGrowthHostTests.Packet(1762, (ushort)(player.Context.NativeRequestPosition ?? 10), body), player.Context, default);
    }

    private static async Task HallRoster(bool same)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec => rec.PublicFunds = 50000);
        var guild = same ? player.Guild : player.Guild with { Id = 8, Name = "Other" };
        await Hall(player, 3, 3001, guild: guild);
        Check.Equal(same ? 20000u : 50000u, player.Store.Read(7, GuildNow, rec => rec.PublicFunds));
        Check.Equal(same ? 1 : 0, player.Store.Read(7, GuildNow, rec => rec.CommonBenefits.Count));
    }

    private static async Task TrainerSwitch(int seconds, bool allowed)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).TrainerBuffStates[0] = 2);
        await Hall(player, 6, 5001);
        await Hall(player, 6, 5001, GuildNow.AddSeconds(50));
        await Hall(player, 6, 0, GuildNow.AddSeconds(seconds));
        var member = player.Store.Read(7, GuildNow.AddSeconds(seconds), rec => rec.Members[2]);
        Check.Equal(allowed ? (byte)2 : (byte)3, member.TrainerBuffStates[0]);
        Check.Equal(GuildNow.ToUnixTimeSeconds() + (allowed ? seconds : 0), member.LastTrainerSwitchAt);
    }

    private static async Task CraftDelivery(bool common)
    {
        await using var player = new GuildClient();
        await using var peer = new GuildClient();
        await player.Select();
        await SelectPeer(peer);
        player.Context = player.Context with { OnlinePeers = () => [peer.Context] };
        player.Store.Mutate(7, GuildNow, rec =>
        {
            rec.PublicFunds = 50000;
            return Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).GuildCoin = 500;
        });
        uint recipe = common ? 1004u : 2001u;
        Check.Equal("Client110GuildHallChanged", (await Hall(player, 4, recipe)).Outcome);
        Check.Equal("Client110GuildHallChanged", (await Hall(player, 5, recipe)).Outcome);
        var notices = peer.Frames.Where(f => f.Opcode == 1821).ToArray();
        Check.Equal(common ? 2 : 0, notices.Length);
        if (common) Check.True(!notices[0].Body.SequenceEqual(notices[1].Body));
    }

    private static async Task HallReplay(bool fresh)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec => rec.PublicFunds = 80000);
        await Hall(player, 3, 3001);
        player.Context = player.Context with { NativeRequestPosition = fresh ? 11 : 10, NativeRequestIsNew = fresh };
        await Hall(player, 3, fresh ? 4001u : 3001u);
        Check.Equal(fresh ? 20000u : 50000u, player.Store.Read(7, GuildNow, rec => rec.PublicFunds));
    }

    private static async Task GradeNotice(bool bridge)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Context = player.Context with { Client110Bridge = bridge };
        await Manage(player, player.Guild, 740, [3, 52, 18, 0, 0]);
        var view = LocalGuildModule.InfoView(player.Guild);
        byte[] expected = bridge ? player.Store.Read(7, GuildNow,
            rec => Client110GuildHallModule.BuildGuildInfo110(view, 1, rec)) : LocalGuildPackets.Info(view, 1);
        Check.Bytes(expected, player.Frames.Single(f => f.Opcode == 70).Body);
    }

    private static async Task QueuedGuildNotices(bool switched)
    {
        await using var player = new GuildClient();
        await using var peer = new GuildClient();
        await player.Select();
        await SelectPeer(peer);
        var pending = new List<Func<bool>>();
        peer.Context = peer.Context with { TrySendProjection = (_, current, _) => { pending.Add(current); return true; } };
        player.Context = player.Context with { OnlinePeers = () => [peer.Context] };
        Client110GuildManageModule.RecordGuildChat(player.Store, 7, 2, "Cinema", 0, "news", GuildNow);
        await Client110GuildManageModule.ProjectTownEntryAsync(peer.Context, null, player.Store, 1, default, GuildNow);
        await Client110GuildManageModule.BroadcastMemberOfflineAsync(player.Context, 7, "Cinema", player.Store, default);
        player.Store.Mutate(7, GuildNow, rec => rec.PublicFunds = 50000);
        await Hall(player, 3, 3001);
        Check.Equal(3, pending.Count);
        Check.True(pending.All(current => current()));
        await SelectPeer(peer, switched ? 9u : 7u);
        Check.True(pending.All(current => current() == !switched));
    }

    private static async Task GuildEntry(bool same)
    {
        await using var player = new GuildClient();
        await player.Select();
        var guild = same ? player.Guild : player.Guild with { Id = 8, Name = "Other" };
        await Client110GuildManageModule.ProjectTownEntryAsync(player.Context, guild, player.Store, 1, default, GuildNow);
        await Client110GuildSocialExtModule.ProjectTownEntryAsync(player.Context, guild, player.Store, 1, default, GuildNow);
        Check.Equal(same, player.Store.Read(7, GuildNow, rec => rec.TodayAttendedMembers.Contains(2)));
        Check.Equal(same, player.Frames.Any(f => f.Opcode == 1242));
    }

    private static ValueTask<RouteResult> Social(GuildClient player, ushort opcode, byte[] body, LocalGuildSnapshot? guild = null)
        => Client110GuildSocialExtModule.Routes(player.Store, guild is null ? null : new SelectedGuildStore(guild), () => GuildNow)
            .Single(r => r.Key.Opcode == opcode).Value.HandleAsync(
                LocalGuildGrowthHostTests.Packet(opcode, 11, body), player.Context, default);

    private static async Task MemberScore(bool present)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
        {
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).WeeklyContribution = 100;
            return Client110GuildStateStore.EnsureMember(rec, 3, "Peer", GuildNow).WeeklyContribution = 200;
        });
        var guild = player.Guild;
        if (present) guild = guild with { Members = guild.Members.Add(new(3, "Peer", 0, 0, 22, 4)) };
        await Social(player, 1500, new PacketWriter().U32(7).U8(1).Block("Cinema"u8).Bytes(), guild);
        Check.Equal(present ? 2u : 1u, BinaryPrimitives.ReadUInt32LittleEndian(player.Frames.Single().Body.AsSpan(1)));
    }

    private static async Task GiveAgain(bool fresh)
    {
        await using var player = new GuildClient();
        await player.Select();
        byte[] body = new PacketWriter().Raw(new byte[13]).U32(490013000).U8(5).Bytes();
        var sequence = new NativeRequestSequence();
        foreach (ushort seq in new ushort[] { 11, fresh ? (ushort)12 : (ushort)11 })
        {
            long position = sequence.Observe(seq);
            player.Context = player.Context with { NativeRequestPosition = position, NativeRequestIsNew = sequence.IsNew };
            var handler = Client110GuildSocialExtModule.Routes(player.Store, null, () => GuildNow).Single(r => r.Key.Opcode == 1297).Value;
            await handler.HandleAsync(LocalGuildGrowthHostTests.Packet(1297, seq, body), player.Context, default);
        }
        Check.Equal(fresh ? 2 : 1, player.Store.Read(7, GuildNow, rec => rec.Hongbaos.Count));
        Check.Equal(fresh ? 2 : 1, player.Store.Read(7, GuildNow, rec => rec.Members[2].HongbaoTodayGiveCount));
    }

    private static async Task PacketCapacity(uint room)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        player.Store.Mutate(7, GuildNow, rec =>
        {
            var packet = rec.Hongbaos.Single();
            packet.RemainingShares = 1;
            for (ushort id = 10; id < 14; id++) packet.Takers.Add(new() { CharacterId = id, Amount = 50 });
            return Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).GuildCoin = 10000 - room;
        });
        var result = await Client110GuildSocialExtModule.TryTakeLatestHongbaoAsync(player.Context, player.Store, 11, default, GuildNow);
        bool accepted = room == 50;
        Check.Equal(accepted, result.Success);
        Check.Equal(accepted ? 50u : 0u, result.RewardCoins);
        Check.Equal(accepted ? 10000u : 10000 - room, result.NewGuildCoinBalance);
        Check.Equal(accepted ? 1 : 0, result.TodayTakenCount);
        Check.Equal(accepted ? 0 : 1, player.Store.Read(7, GuildNow, rec => (int)rec.Hongbaos.Single().RemainingShares));
    }

    private static async Task SpecCapacity(uint room)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).GuildCoin = 10000 - room);
        await Social(player, 1299, [0, 0]);
        var member = player.Store.Read(7, GuildNow, rec => rec.Members[2]);
        Check.Equal(room == 100, member.ClaimedSpecRewards.Contains(0));
        Check.Equal(room == 100 ? 10000u : 10000 - room, member.GuildCoin);
        Check.Equal(room == 100, player.Frames.Single(f => f.Opcode == 1299).Body[0] == 1);
    }

    private static async Task RepeatTake(bool fresh)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        player.Store.Mutate(7, GuildNow, rec =>
        {
            rec.Hongbaos.Add(new() { HongbaoId = 16, SenderName = "Beta", SenderCharacterId = 4,
                TotalShares = 5, RemainingShares = 5, TotalRewardAmount = 250, ExpiresAt = uint.MaxValue });
            return true;
        });
        await player.Chat("/抢红包", 6);
        player.Context = player.Context with { NativeRequestIsNew = fresh };
        await player.Chat("/抢红包", 6);
        Check.Equal(fresh ? 2 : 1, player.Store.Read(7, GuildNow, rec => rec.Hongbaos.Sum(h => h.Takers.Count)));
        Check.Equal(fresh ? 2 : 1, player.Frames.Count(f => f.Opcode == 1298));
    }

    private static byte[] GiftRequest() => new PacketWriter().Raw(new byte[13]).U32(490013000).U8(5).Bytes();

    private static async Task PayoutRoster(bool present)
    {
        await using var player = new GuildClient();
        await player.Select();
        var guild = present ? player.Guild : player.Guild with { Members = [new(3, "Peer", 0, 0, 22, 1)] };
        await Social(player, 1297, GiftRequest(), guild);
        await Social(player, 1299, [0, 0], guild);
        Check.Equal(present ? 1 : 0, player.Store.Read(7, GuildNow, rec => rec.Hongbaos.Count));
        Check.Equal(present ? 100u : 0u, player.Store.Read(7, GuildNow, rec => rec.Members.GetValueOrDefault((ushort)2)?.GuildCoin ?? 0));
    }

    private static ValueTask<RouteResult> WithRoster(GuildClient player, ILocalGuildStore store, ushort opcode, byte[] body)
        => Client110GuildSocialExtModule.Routes(player.Store, store, () => GuildNow)
            .Single(r => r.Key.Opcode == opcode).Value.HandleAsync(
                LocalGuildGrowthHostTests.Packet(opcode, 11, body), player.Context, default);

    private static SelectedGuildStore SwitchingRoster(GuildClient player, bool switched)
        => new(player.Guild, () => switched ? SelectPeer(player)
            : player.Select(player.Account with { Selected = player.Account.Selected! with { X = 55 } }));

    private static async Task PayoutSelection(bool switched)
    {
        await using var player = new GuildClient();
        await player.Select();
        var store = SwitchingRoster(player, switched);
        await WithRoster(player, store, 1299, [0, 0]);
        Check.Equal(!switched, player.Store.Read(7, GuildNow, rec => rec.Members.GetValueOrDefault((ushort)2)?.ClaimedSpecRewards.Contains(0) == true));
        await player.Select();
        await WithRoster(player, store, 1297, GiftRequest());
        Check.Equal(switched ? 0 : 1, player.Store.Read(7, GuildNow, rec => rec.Hongbaos.Count));
    }

    private static async Task PacketPrivacy(bool switched)
    {
        await using var player = new GuildClient();
        await player.Select();
        SeedHongbao(player);
        await WithRoster(player, SwitchingRoster(player, switched), 1294, []);
        var ack = player.Frames.Single().Body;
        Check.Equal(!switched, ack[0] == 1);
        Check.Equal(switched ? 7 : 59, ack.Length);
    }

    private static async Task EmptyRank(ushort peerId, uint expected)
    {
        await using var player = new GuildClient();
        await player.Select();
        var guild = player.Guild with { Members = player.Guild.Members.Add(new(peerId, "Peer", 0, 0, 22, 4))
            .Add(new(4, "High", 0, 0, 22, 4)) };
        player.Store.Mutate(7, GuildNow, rec =>
            Client110GuildStateStore.EnsureMember(rec, 4, "High", GuildNow).WeeklyContribution = 5);
        await Social(player, 1500, new PacketWriter().U32(7).U8(1).Block("Peer"u8).Bytes(), guild);
        Check.Equal(expected, BinaryPrimitives.ReadUInt32LittleEndian(player.Frames.Single().Body.AsSpan(1)));
        Check.Equal(1, player.Store.Read(7, GuildNow, rec => rec.Members.Count));
    }

    private static async Task NameLookup(string target)
    {
        await using var player = new GuildClient();
        await player.Select();
        byte[] name = System.Text.Encoding.ASCII.GetBytes(target);
        await Manage(player, player.Guild, 125, new PacketWriter().Block(name).Block("Ace"u8).Bytes());
        Check.Equal("Ace", player.Store.Read(7, GuildNow, rec => rec.Members.GetValueOrDefault((ushort)2)?.CustomTitle ?? ""));
        await Social(player, 1500, new PacketWriter().U32(7).U8(1).Block(name).Bytes(), player.Guild);
        Check.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(player.Frames.Last().Body.AsSpan(1)));
    }

    private static async Task SpecRoster(bool joined)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
        {
            Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow);
            return Client110GuildStateStore.EnsureMember(rec, 3, "Departed", GuildNow);
        });
        var guild = player.Guild;
        if (joined) guild = guild with { Members = guild.Members.Add(new(4, "New", 0, 0, 22, 4)) };
        await Social(player, 1300, [], guild);
        var notice = player.Frames.Single(f => f.Opcode == 1242);
        Check.Equal((ushort) (joined ? 2 : 1), BinaryPrimitives.ReadUInt16LittleEndian(notice.Body.AsSpan(2)));
        Check.Equal(2, player.Store.Read(7, GuildNow, rec => rec.Members.Count));
    }

    private static async Task AttendanceName(string oldName)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec =>
        {
            Client110GuildStateStore.EnsureMember(rec, 2, oldName, GuildNow);
            return rec.TodayAttendedMembers.Add(2);
        });
        await Manage(player, player.Guild, 738, []);
        Check.True(player.Frames.Single().Body.SequenceEqual(Client110GuildManagePackets.AttendanceDetailAck(["Cinema"])));
    }

    private static async Task DirectoryRank(uint target)
    {
        await using var player = new GuildClient();
        await player.Select();
        var store = new SelectedGuildStore(player.Guild, directory: Enumerable.Range(1, 301).Select(i => (uint)i).ToArray());
        player.Store.Mutate(target, GuildNow, rec => rec.Experience = 50000);
        player.Store.Mutate(999, GuildNow, rec => rec.Experience = 90000);
        await WithRoster(player, store, 1499, [0, 0, 1, 0]);
        var ack = player.Frames.Single().Body;
        Check.Equal(target, BinaryPrimitives.ReadUInt32LittleEndian(ack.AsSpan(6)));
        Check.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(ack.AsSpan(10)));
    }

    private static async Task JoinedRank(bool active)
    {
        await using var player = new GuildClient();
        await player.Select();
        var store = new SelectedGuildStore(player.Guild, directory: active ? [7, 8] : [7]);
        player.Store.Mutate(8, GuildNow, rec => rec.Experience = 50000);
        await WithRoster(player, store, 1498, [0, 0]);
        Check.Equal(active ? 2u : 1u, BinaryPrimitives.ReadUInt32LittleEndian(player.Frames.Single().Body.AsSpan(1)));
    }

    private static async Task Recommendations(bool active)
    {
        await using var player = new GuildClient();
        await player.Select();
        var store = new SelectedGuildStore(player.Guild, directory: active ? [7, 8] : [7]);
        player.Store.Mutate(7, GuildNow, rec => rec.CachedName = "Alpha");
        player.Store.Mutate(8, GuildNow, rec => rec.CachedName = "Beta");
        var handler = Client110GuildManageModule.Routes(player.Store, store, () => GuildNow).Single(r => r.Key.Opcode == 754).Value;
        await handler.HandleAsync(LocalGuildGrowthHostTests.Packet(754, 11, []), player.Context, default);
        Check.Equal(active ? 2 : 1, (int)player.Frames.Single().Body[1]);
    }

    private sealed class DetachedDirectory(bool exists) : IClient110GuildPersistence
    {
        public void Initialize(Func<Client110GuildPersistenceSnapshot> import) { }
        public Client110GuildPersistenceSnapshot Read()
        {
            var state = new Client110GuildPersistenceSnapshot();
            if (exists) Client110GuildStateStore.PrepareGuild(state, 7, GuildNow);
            return state;
        }
        public T Mutate<T>(Func<Client110GuildPersistenceSnapshot, T> mutator) =>
            throw new InvalidOperationException("A ranking read must not write guild data");
    }

    private static async Task DetachedRanking(bool exists)
    {
        await using var player = new GuildClient();
        await player.Select();
        var ext = new Client110GuildStateStore(persistence: new DetachedDirectory(exists));
        var store = new SelectedGuildStore(player.Guild, directory: [7]);
        var routes = Client110GuildSocialExtModule.Routes(ext, store, () => GuildNow).ToDictionary(r => r.Key.Opcode, r => r.Value);
        await routes[1498].HandleAsync(LocalGuildGrowthHostTests.Packet(1498, 1, [0, 0]), player.Context, default);
        Check.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(player.Frames.Single().Body.AsSpan(1)));
        await routes[1499].HandleAsync(LocalGuildGrowthHostTests.Packet(1499, 2, [0, 0, 1, 0]), player.Context, default);
        Check.Equal(86, player.Frames.Last().Body.Length);
        Check.Equal(7u, BinaryPrimitives.ReadUInt32LittleEndian(player.Frames.Last().Body.AsSpan(6)));
    }

    private static async Task AttendanceCredit(uint room)
    {
        await using var player = new GuildClient();
        await player.Select();
        uint funds = Client110GuildRules.GetPublicFundsCap(1) - room;
        uint coins = Client110GuildRules.GetGuildCoinCap(1) - room;
        player.Store.Mutate(7, GuildNow, rec =>
        {
            rec.PublicFunds = funds;
            return Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", GuildNow).GuildCoin = coins;
        });
        await Client110GuildManageModule.ProjectTownEntryAsync(player.Context, player.Guild, player.Store, 1, default, GuildNow);
        var guild = player.Store.Read(7, GuildNow, rec => rec);
        var row = guild.MileageHistory.Single();
        Check.Equal((int)room, row.DeltaFunds);
        Check.Equal((int)Math.Min(50u, room), row.DeltaPoints);
        Check.Equal(funds + (uint)row.DeltaFunds, guild.PublicFunds);
        Check.Equal(coins + (uint)row.DeltaPoints, guild.Members[2].GuildCoin);
    }

    private static async Task PermissionReplay(bool fresh)
    {
        await using var player = new GuildClient();
        await player.Select();
        await Manage(player, player.Guild, 740, [3, 4, 0, 0, 0]);
        player.Context = player.Context with { NativeRequestIsNew = fresh };
        await Manage(player, player.Guild, 740, [3, 2, 0, 0, 0]);
        Check.Equal(fresh ? 2u : 4u, player.Store.Read(7, GuildNow, rec => rec.GradePermissions[3]));
        await Manage(player, player.Guild, 738, []);
        Check.Equal((byte)1, player.Frames.Last().Body[0]);
    }

    private static async Task CargoActor(bool switched)
    {
        await using var player = new GuildClient();
        await player.Select();
        var builder = new RouteTableBuilder();
        builder.AddUnique(RouteTableBuilder.GameKey(247), new InnerRoute(
            () => switched ? SelectPeer(player, 9) : Task.CompletedTask, "LocalGuildCargoChanged"), "Deposit");
        Client110GuildRuntimeBridge.Apply(builder, player.Store, null);
        var body = new PacketWriter().U8(0).U16(121).U32(3037).U32(2).U16(1).Bytes();
        await builder.Build().Single(r => r.Key.Opcode == 247).Value.HandleAsync(
            LocalGuildGrowthHostTests.Packet(247, 3, body), player.Context, default);
        Check.Equal(0, player.Store.Read(9, GuildNow, rec => rec.CargoHistory.Count));
        var row = player.Store.Read(7, GuildNow, rec => rec.CargoHistory.Single());
        Check.Equal("Cinema", row.CharacterName);
        Check.Equal(2u, row.Count);
    }

    private static async Task PacketNotice(bool replaced)
    {
        await using var player = new GuildClient();
        await using var peer = new GuildClient();
        await player.Select();
        await SelectPeer(peer);
        var pending = new List<Func<bool>>();
        peer.Context = peer.Context with { TrySendProjection = (_, guard, _) => { pending.Add(guard); return true; } };
        player.Context = player.Context with { OnlinePeers = () => [peer.Context] };
        await Social(player, 1297, GiftRequest());
        Check.True(pending.Single()());
        var account = peer.Session.Snapshot.Get<LocalAccountSnapshot>()!;
        var actor = account.Selected!;
        var next = replaced ? actor with { Created = actor.Created + 1 } : actor with { X = 77 };
        await peer.Select(account with { Selected = next, Characters = [next] });
        Check.Equal(!replaced, pending.Single()());
    }

    private static async Task StationCancel(bool same)
    {
        await using var player = new GuildClient();
        await player.Select();
        player.Store.Mutate(7, GuildNow, rec => rec.PublicFunds = 50000);
        uint stone = Client110GuildRules.GuardianStoneNpcId;
        Check.Equal("Client110GuildHallChanged", (await Hall(player, 4, 1004, npc: stone)).Outcome);
        await Hall(player, 5, 1004, npc: same ? stone : Client110GuildRules.GuardianSpriteNpcId);
        Check.Equal(same ? 0 : 1, player.Store.Read(7, GuildNow, rec => rec.CommonBenefits.Count));
    }

    private static async Task RefreshHall(bool current)
    {
        await using var player = new GuildClient();
        await player.Select();
        var store = new SelectedGuildStore(current ? player.Guild : player.Guild with { Id = 9 });
        var inner = new InnerRoute(() => Task.CompletedTask, "Unused");
        var handler = Client110GuildHallModule.WrapGuildInfoRefresh(inner, player.Store, store);
        await handler.HandleAsync(LocalGuildGrowthHostTests.Packet(339, 5, []), player.Context, default);
        Check.Equal(current, player.Frames.Any(f => f.Opcode == 70));
        player.Frames.Clear();
        var popup = Client110GuildHallModule.WrapHallPopup(inner, player.Store, store);
        await popup.HandleAsync(LocalGuildGrowthHostTests.Packet(1761, 6, []), player.Context, default);
        Check.Equal(current, player.Frames.Any(f => f.Opcode == 1821));
    }

    private static async Task ClearCredit(bool switched)
    {
        await using var player = new GuildClient();
        await player.Select();
        await Client110GuildHallModule.AwardDungeonClearAsync(
            player.Context, player.Store, SwitchingRoster(player, switched), 8500, 9, default, GuildNow);
        Check.Equal(switched ? 0u : 5000u, player.Store.Read(7, GuildNow, rec => rec.WeeklyContribution));
        Check.Equal(switched ? 0u : 30u, player.Store.Read(7, GuildNow, rec => rec.Members.GetValueOrDefault((ushort)2)?.GuildCoin ?? 0));
        Check.Equal(!switched, player.Frames.Any(f => f.Opcode == 70));
    }

    private static Task LateReset(bool delayed)
    {
        var store = new Client110GuildStateStore();
        var later = GuildNow.AddDays(7);
        var first = delayed ? later : GuildNow;
        var second = delayed ? GuildNow : later;
        store.Mutate(7, first, rec =>
        {
            rec.TodayAttendedMembers.Add(2);
            rec.WeeklyContribution = 500;
            var member = Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", first);
            member.HongbaoTodayTakenCount = 5;
            return member.WeeklyContribution = 500;
        });
        store.Mutate(7, second, rec => Client110GuildStateStore.EnsureMember(rec, 2, "Cinema", second));
        var saved = store.Read(7, later, rec => rec);
        Check.Equal(delayed, saved.TodayAttendedMembers.Contains(2));
        Check.Equal(delayed ? 500u : 0u, saved.WeeklyContribution);
        Check.Equal(saved.WeeklyContribution, saved.Members[2].WeeklyContribution);
        Check.Equal(delayed ? 5 : 0, saved.Members[2].HongbaoTodayTakenCount);
        return Task.CompletedTask;
    }

    private static Task Registration()
    {
        var routes=LocalGuildModule.Routes().Select(r=>r.Key).ToHashSet();
        Check.True(routes.SetEquals(new ushort[]{67,140,156,158,339,348,349,351,352,365,736,737,1445,1446,1447,1761}.Select(op=>new RouteKey(TransportKind.Game,PacketDirection.ClientToServer,1,op))));
        Check.True(!routes.Any(r=>r.Opcode is 1452 or 1453));
        return Task.CompletedTask;
    }
    private static Task Wire()
    {
        foreach(ushort op in new ushort[]{67,158,339})
        {Check.Equal(op,LocalGuildPackets.Read(op,[]).Opcode);Check.Throws<ProtocolException>(()=>LocalGuildPackets.Read(op,[0]));}
        Check.Equal(1U,LocalGuildPackets.Read(68,[1,0,0,0]).Argument);
        foreach(ushort op in new ushort[]{68,140})
        {Check.Throws<ProtocolException>(()=>LocalGuildPackets.Read(op,[0,0,0]));Check.Throws<ProtocolException>(()=>LocalGuildPackets.Read(op,new byte[5]));}
        Check.Equal("Alpha",LocalGuildPackets.Read(156,Convert.FromHexString("05000000416C706861")).Name);
        foreach(string invalid in new[]{"", "03", "0200000000", "02000000000000", "000500000041", "0101000000FF"})
            Check.Throws<ProtocolException>(()=>LocalGuildPackets.Read(1445,Convert.FromHexString(invalid)));
        foreach(ushort query in new ushort[]{1446,1447})Check.Throws<ProtocolException>(()=>LocalGuildPackets.Read(query,[0]));
        Check.Throws<ProtocolException>(()=>LocalGuildPackets.Read(737,new PacketWriter().Block("Alpha"u8).Bytes()));
        foreach(string bad in new[]{"05000000416C7068","05000000416C70686100","0100000000","41000000"})
            Check.Throws<ProtocolException>(()=>LocalGuildPackets.Read(156,Convert.FromHexString(bad)));
        Check.Bytes([0,107,0],LocalGuildPackets.Rejected(107));Check.Bytes([1],LocalGuildPackets.Accepted());
        var guild=new LocalGuildView(7,"Alpha",1,[new(2,"Cinema",0,1,22,1,19)]);
        Check.Bytes(Convert.FromHexString("0700000005000000416C706861"),LocalGuildPackets.Created(guild));
        var offline=guild with{Members=[guild.Members[0] with{Channel=255}]};
        Check.Bytes(LocalGuildPackets.Created(guild),LocalGuildPackets.Created(offline));
        Check.Bytes(LocalGuildPackets.Info(guild,1),LocalGuildPackets.Info(offline,1));
        var r=new PacketReader(LocalGuildPackets.Info(guild,1));
        Check.Bytes("Alpha"u8.ToArray(),r.Block(49).ToArray());Check.Equal((byte)1,r.U8());Check.Equal((byte)0,r.U8());Check.Equal((ushort)1,r.U16());Check.Equal((byte)0,r.U8());
        Check.Equal(0,r.Block(255).Length);r.Raw(3);Check.Equal(1U,r.U32());Check.Equal(0U,r.U32());
        Check.Equal(0,r.Block(1023).Length);Check.Equal(0,r.Block(16).Length);Check.Equal((ushort)0,r.U16());Check.Equal(0,r.Block(255).Length);
        Check.Equal(168,r.Raw(168).Length);Check.Equal((byte)0,r.U8());r.U32();r.U8();r.U32();r.U8();r.Raw(16);r.U16();r.U8();r.U8();r.U32();r.U8();r.U32();
        Check.Equal(29,r.Remaining);Check.True(r.Raw(29).IndexOfAnyExcept((byte)0)<0);r.End();
        foreach(bool all in new[]{false,true})
        {
            var m=new PacketReader(LocalGuildPackets.Members(guild,all));Check.Equal((byte)1,m.U8());Check.Equal(7U,m.U32());m.Block(30);
            Check.Equal((ushort)1,m.U16());Check.Equal((ushort)1,m.U16());Check.Equal(2U,m.U32());Check.Bytes("Cinema"u8.ToArray(),m.Block(30).ToArray());
            Check.Equal(0,m.Block(20).Length);Check.Equal((ushort)22,m.U16());m.Raw(8);m.Raw(8);m.U8();m.Block(30);m.Raw(4);m.Raw(12);m.Raw(2);
            if(all)Check.Equal(0U,m.U32());m.End();
        }
        Check.Throws<ProtocolException>(()=>LocalGuildPackets.Info(guild with{Mark=0},1));
        return Task.CompletedTask;
    }
    private sealed record SeedQueryAccount(LocalAccountSnapshot Account):SessionCommand;
    private sealed class QueryExecutor(LocalGuildSnapshot guild):ICommandExecutor
    {
        public ValueTask<CommandEffect> ExecuteAsync(SessionCommand command,CommandContext context,CancellationToken token)
        {
            if(command is SeedQueryAccount seed)
                return ValueTask.FromResult(new CommandEffect("Seed",new LocalSocialOutcome("Seed",[seed.Account])));
            var status=((LocalGuildCommand)command).Opcode is 339 or 1761?LocalGuildStatus.Info:LocalGuildStatus.Members;
            return ValueTask.FromResult(new CommandEffect("Guild",new LocalGuildOutcome(status,context.Snapshot.Get<LocalAccountSnapshot>()!,guild)));
        }
    }
    private static async Task QueryChannels()
    {
        var guild=new LocalGuildSnapshot(7,"Alpha",1,[new(2,"Cinema",0,0,22,1),new(3,"Peer",0,0,22,4),new(4,"Offline",0,0,22,4)])
        {
            Notice="News",MemberMemos=ImmutableDictionary<ushort,string>.Empty.Add(3,"Hello"),
            Hall=new(2,4,23,[..Enumerable.Range(0,8).Select(i=>new LocalGuildHallNpcView(400001060U+(uint)i,1,0))])
        };
        var executor=new QueryExecutor(guild);
        await using var requester=new GameSession(8,executor);
        await using var peer=new GameSession(8,executor);
        var (account,_,_)=LocalGuildGrowthHostTests.Fixture(requester.Id);
        var member=account.Selected! with{Id=3,Name="Peer",Gameplay=account.Selected.Gameplay with{Guild=new(7,"Alpha",4,1)}};
        await requester.SubmitAsync(new SeedQueryAccount(account));
        await peer.SubmitAsync(new SeedQueryAccount(account with{Account="cloud:3",OwnerGuid=peer.Id,Selected=member,Characters=[member]}));
        var frames=new List<WirePacket>();int scans=0;
        var remote=LocalGuildGrowthHostTests.Context(peer,[]) with{ChannelId=63};
        var context=LocalGuildGrowthHostTests.Context(requester,frames) with{ChannelId=19,OnlinePeers=()=>{scans++;return [remote];}};
        var routes=LocalGuildModule.Routes().ToDictionary(p=>p.Key.Opcode,p=>p.Value);
        var view=new LocalGuildView(7,"Alpha",1,[new(2,"Cinema",0,0,22,1,19),new(3,"Peer",0,0,22,4,63){Memo="Hello"},new(4,"Offline",0,0,22,4,255)])
            {Notice="News",Reform=new(2,4,0,GuildCrystal:23)};
        foreach(ushort opcode in new ushort[]{339,1761})
        {
            frames.Clear();
            await routes[opcode].HandleAsync(LocalGuildGrowthHostTests.Packet(opcode,21,[]),context,default);
            Check.Equal(0,scans);
            Check.True(frames.Select(f=>(f.Class,f.Opcode,f.Sequence)).SequenceEqual(new (byte,ushort,ushort)[]{(0,70,21),(0,127,21),(0,1819,21)}));
            Check.Bytes(LocalGuildPackets.Info(view,1),frames[0].Body);Check.Bytes([1],frames[1].Body);
            Check.Equal(128,frames[2].Body.Length);
            Check.Bytes(Convert.FromHexString("2488D717010000000000000000000000"),frames[2].Body[..16]);
        }
        foreach(ushort opcode in new ushort[]{67,140})
        {
            frames.Clear();int before=scans;
            await routes[opcode].HandleAsync(LocalGuildGrowthHostTests.Packet(opcode,22,opcode==140?[7,0,0,0]:[]),context,default);
            var frame=frames.Single();Check.Equal(before+1,scans);Check.Equal(((byte)1,opcode,(ushort)22),(frame.Class,frame.Opcode,frame.Sequence));
            Check.Bytes(LocalGuildPackets.Members(view,opcode==140),frame.Body);
        }
    }
    private sealed class SelectedGuildStore(LocalGuildSnapshot? guild, Func<Task>? onRead = null,
        uint[]? directory = null):ILocalGuildPanelStore
    {
        public ValueTask<LocalGuildApplicationView> ReadApplicationsAsync(LocalAccountSnapshot account,ushort opcode,CancellationToken token)=>throw new NotSupportedException();
        public ValueTask<IPreparedGuildApplication> PrepareApplicationAsync(LocalAccountSnapshot account,LocalGuildApplicationCommand command,CancellationToken token,LocalAssetsSnapshot? expectedAssets=null)=>throw new NotSupportedException();
        public ValueTask<LocalGuildDirectoryDetail?> FindGuildDetailAsync(LocalAccountSnapshot expected,string name,CancellationToken token)
            =>throw new InvalidOperationException("This fixture only exercises membership queries");
        public ValueTask<LocalGuildDirectoryPage> ReadGuildDirectoryAsync(LocalAccountSnapshot expected,LocalGuildSearch? search,CancellationToken token)
        {
            if (directory is null || search is null) throw new InvalidOperationException("No test directory");
            var page = directory.Skip(search.Page * LocalGuildSearch.PageSize).Take(LocalGuildSearch.PageSize)
                .Select(id => new LocalGuildDirectoryEntry(id, "Guild" + id, "Master", 1, 1)).ToImmutableArray();
            return ValueTask.FromResult(new LocalGuildDirectoryPage((uint)directory.Length, search.Page, page, []));
        }
        public async ValueTask<LocalGuildSnapshot?> ReadGuildAsync(LocalAccountSnapshot expected,CancellationToken token)
        {
            if (onRead is not null) await onRead();
            return guild;
        }
        public ValueTask<bool> GuildNameAvailableAsync(LocalAccountSnapshot expected,string name,CancellationToken token)
            =>ValueTask.FromResult(true);
        public ValueTask<IPreparedLocalGuildWrite> PrepareGuildCreateAsync(LocalAccountSnapshot expected,LocalAssetsSnapshot before,
            string name,LocalGuildDefinition definition,CancellationToken token)
            =>throw new InvalidOperationException("Read-only guild test cannot prepare a write");
    }
    private static async Task ManagementRoster()
    {
        var members=Enumerable.Range(1,130).Select(i=>new LocalGuildMember((ushort)i,$"Hero{i}",0,0,22,i==1?(byte)1:(byte)4)).ToImmutableArray();
        var guild=new LocalGuildSnapshot(7,"Alpha",1,members);
        var frames=new List<WirePacket>();
        await using var session=new GameSession(8,new QueryExecutor(guild));
        var (account,_,_)=LocalGuildGrowthHostTests.Fixture(session.Id);
        await session.SubmitAsync(new SeedQueryAccount(account));
        var context=LocalGuildGrowthHostTests.Context(session,frames);
        var route=LocalGuildModule.Routes().Single(r=>r.Key.Opcode==1447).Value;
        await route.HandleAsync(LocalGuildGrowthHostTests.Packet(1447,29,[]),context,default);
        Check.Equal(2,frames.Count);
        for(int page=0;page<frames.Count;page++)
        {
            var frame=frames[page];Check.Equal((byte)1,frame.Class);Check.Equal((ushort)(1447+page),frame.Opcode);Check.Equal((ushort)29,frame.Sequence);
            var reader=new PacketReader(frame.Body);
            Check.Equal((byte)1,reader.U8());Check.Equal(7U,reader.U32());
            if(page==0)Check.Equal((ushort)130,reader.U16());
            int count=reader.U16();Check.Equal(page==0?128:2,count);
            foreach(var member in members.Skip(page*128).Take(count))
            {
                Check.Equal((byte)1,reader.U8());Check.Bytes(System.Text.Encoding.ASCII.GetBytes(member.Name),reader.Block(49).ToArray());
                Check.Equal(member.Grade,reader.U8());Check.Bytes([0,0],reader.Raw(2).ToArray());
            }
            reader.End();
        }
        Check.Throws<ProtocolException>(()=>LocalGuildPackets.Read(1447,[1]));
    }
    private static async Task SelectedReadOnly()
    {
        await using var f=await QuestCinematicTests.Fixture.Create("guild-selected");
        var account=f.Account with {Phase=LocalEntryPhase.Selected};
        var guild=new LocalGuildSnapshot(7,"Alpha",1,[new(account.Selected!.Id,"Selected",0,0,1,1)]);
        var executor=new LocalGuildExecutor(new SelectedGuildStore(guild),null!,new Catalog(new(300000,new string('A',64))),new FoundationExecutor());
        var context=new CommandContext(account.OwnerGuid,new(true,0,null,ImmutableDictionary<Type,IModuleState>.Empty
            .Add(typeof(LocalAccountSnapshot),account)));
        var info=(LocalGuildOutcome)(await executor.ExecuteAsync(new LocalGuildCommand(339),context,default)).Outcome!;
        Check.Equal(LocalGuildStatus.Info,info.Result);Check.Equal("Alpha",info.Guild!.Name);
        var noGuild=new LocalGuildExecutor(new SelectedGuildStore(null),null!,new Catalog(new(300000,new string('A',64))),new FoundationExecutor());
        var empty=(LocalGuildOutcome)(await noGuild.ExecuteAsync(new LocalGuildCommand(140),context,default)).Outcome!;
        Check.Equal(LocalGuildStatus.EmptyMembers,empty.Result);Check.True(empty.Guild is null&&empty.StateChanges.IsEmpty);
        var write=(LocalGuildOutcome)(await executor.ExecuteAsync(new LocalGuildCommand(158),context,default)).Outcome!;
        Check.Equal(LocalGuildStatus.Rejected,write.Result);
        Check.Equal("Guild requires a selected ready town character",write.Reason);
    }
    private static async Task Rules()
    {
        var definition=LocalGuildCatalog.Parse("[guild create cost]\n300000 \n[guild mail]\n50000\n");Check.Equal(300000U,definition.CreationGold);
        foreach(string invalid in new[]{"","[guild create cost]\n0\n","[guild create cost]\n1\n[guild create cost]\n2\n"})
            Check.Throws<InvalidDataException>(()=>LocalGuildCatalog.Parse(invalid));
        foreach(string name in new[]{""," "," leading","line\nbreak",new string('A',15)})Check.True(!LocalGuildRules.ValidName(name));
        Check.True(LocalGuildRules.ValidName("测试公会"));
        await using var f=await QuestCinematicTests.Fixture.Create("guild-rules");
        Check.Throws<InvalidDataException>(()=>LocalGuildRules.Create(f.Account,f.Assets,"Alpha",definition,1));
        await SeedGold(f);var plan=LocalGuildRules.Create(f.Account,f.Assets,"Alpha",definition,1);
        Check.Equal(700000L,plan.Assets.Gold);Check.Equal(new LocalGuildMembership(1,"Alpha",1,1),plan.Character.Gameplay.Guild);
        Check.True(LocalItemRules.SameAssets(f.Assets,plan.Assets with{Gold=f.Assets.Gold}));LocalGuildRules.Validate(f.Account,f.Assets,plan);
        Check.Throws<InvalidDataException>(()=>LocalGuildRules.Validate(f.Account,f.Assets,plan with{Assets=plan.Assets with{Gold=700001}}));
        Check.Throws<InvalidDataException>(()=>LocalGuildRules.RequireUnchanged(f.Account.Selected!.Gameplay,plan.Character.Gameplay));
        var view=LocalEntryModule.View(plan.Character);var plain=LocalEntryModule.View(f.Account.Selected!);
        byte[] body=LocalEntryPackets.Mode0(view),old=LocalEntryPackets.Mode0(plain);
        Check.Equal(1U,ActorGuildId(body));
        Check.Equal(old.Length+5,body.Length);Check.Equal("Alpha",view.Guild!.Name);
    }
    private static uint ActorGuildId(byte[] body)
    {
        var r=new PacketReader(body);r.Raw(5+71);r.U16();r.Block(30);r.Raw(6);int count=r.U8();
        for(int i=0;i<count;i++)
        {
            byte slot=r.U8();r.U32();r.Block(4);r.U8();uint linked=r.U32();
            if(slot==9&&linked>0)r.Block(30);r.U32();r.U8();
        }
        r.Raw(17);return r.U32();
    }
    private static async Task SeedGold(QuestCinematicTests.Fixture f)
    {
        var next=LocalAssetMutations.PlanChange(f.Account,f.Assets,[],[],new(Gold:1000000));
        using var write=await f.AssetsStore.PrepareGameplayChangeAsync(f.Account,f.Assets,f.Account.Selected!,next,default);
        write.Commit();f.Account=write.ProposedAccount;f.Assets=write.ProposedAssets;
    }
    private sealed record Catalog(LocalGuildDefinition Definition):ILocalGuildCatalog;
    private static async Task Lifecycle()
    {
        await using var f=await QuestCinematicTests.Fixture.CreateMySql();await SeedGold(f);
        var store=(MySqlStateStore)f.EntryStore;var catalog=new Catalog(new(300000,new string('A',64)));store.BindGuildDefinition(catalog.Definition);
        var executor=new LocalGuildExecutor(store,f.AssetsStore,catalog,new FoundationExecutor());LocalGuildPending? pending=null;
        CommandContext Context(LocalAccountSnapshot? account=null)
        {
            var states=ImmutableDictionary<Type,IModuleState>.Empty.Add(typeof(LocalAccountSnapshot),account??f.Account).Add(typeof(LocalAssetsSnapshot),f.Assets);
            if(pending is not null)states=states.Add(typeof(LocalGuildPending),pending);
            return new((account??f.Account).OwnerGuid,new(true,0,null,states));
        }
        async Task<LocalGuildOutcome> Execute(LocalGuildCommand command)
        {
            var effect=await executor.ExecuteAsync(command,Context(),default);using var write=effect.Prepared;
            var publication=write?.Success??effect;Check.True(write?.Commit() is null);
            var result=(LocalGuildOutcome)publication.Outcome!;
            if(result.Apply){f.Account=result.Account;if(result.Assets is not null)f.Assets=result.Assets;pending=result.Pending??pending;}
            return result;
        }
        Check.Equal(LocalGuildStatus.Rejected,(await Execute(new(68,Argument:1))).Result);
        Check.Equal(LocalGuildStatus.Opened,(await Execute(new(158))).Result);
        Check.Equal(LocalGuildStatus.NameAvailable,(await Execute(new(156,"Alpha"))).Result);
        string facts=await f.ReadFactsAsync();
        await f.ExecuteMySqlAsync("CREATE TRIGGER guild_failure BEFORE UPDATE ON local_entry_characters FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='guild rollback probe'");
        try{Check.Equal(LocalGuildStatus.PersistenceFailure,(await Execute(new(68,Argument:1))).Result);}
        finally{await f.ExecuteMySqlAsync("DROP TRIGGER guild_failure");}
        Check.Equal(facts,await f.ReadFactsAsync());Check.Equal(0L,Convert.ToInt64(await f.ReadMySqlScalarAsync("SELECT COUNT(*) FROM local_guilds")));
        Check.Equal(0L,Convert.ToInt64(await f.ReadMySqlScalarAsync("SELECT high_water FROM local_guild_state WHERE singleton=1")));
        var created=await Execute(new(68,Argument:1));Check.Equal(LocalGuildStatus.Created,created.Result);Check.Equal(700000L,f.Assets.Gold);
        Check.Equal(1U,created.Guild!.Id);Check.Equal(1,created.Guild.Members.Length);
        Check.Equal(1L,Convert.ToInt64(await f.ReadMySqlScalarAsync("SELECT COUNT(*) FROM local_guild_members")));
        facts=await f.ReadFactsAsync();Check.Equal(LocalGuildStatus.Info,(await Execute(new(339))).Result);Check.Equal(LocalGuildStatus.Members,(await Execute(new(67))).Result);
        foreach(uint requested in new[]{0U,created.Guild.Id})
        {
            var members=await Execute(new(140,Argument:requested));
            Check.Equal(LocalGuildStatus.Members,members.Result);Check.Equal(created.Guild.Id,members.Guild!.Id);
            Check.Equal(f.Account.Selected!.Id,members.Guild.Members.Single().Id);
        }
        Check.Equal(LocalGuildStatus.Rejected,(await Execute(new(140,Argument:created.Guild.Id+1))).Result);
        Check.Equal(LocalGuildStatus.Rejected,(await Execute(new(68,Argument:1))).Result);Check.Equal(facts,await f.ReadFactsAsync());
        var oldContext=Context();await f.Reconnect(Guid.NewGuid());var cold=await f.ColdMySqlStoreAsync();
        Check.Equal("Alpha",(await cold.ReadGuildAsync(f.Account,default))!.Name);Check.Equal(700000L,f.Assets.Gold);
        var stale=await executor.ExecuteAsync(new LocalGuildCommand(339),oldContext,default);Check.Equal(LocalGuildStatus.LeaseLost,((LocalGuildOutcome)stale.Outcome!).Result);
        stale=await executor.ExecuteAsync(new LocalGuildCommand(140),oldContext,default);Check.Equal(LocalGuildStatus.LeaseLost,((LocalGuildOutcome)stale.Outcome!).Result);
        Check.Equal(700000L,(await f.AssetsStore.ReadAssetsAsync(f.Account,default)).Gold);
    }
    private static async Task ActiveRaidUpgrade()
    {
        await using var f=await MySqlTestDatabase.CreateAsync();
        var state=await MySqlSchemaMigrations.PrepareAsync(f.Factory,["foundation","local-entry"],default);
        await using var db=await f.Factory.OpenAsync(default);
        using var command=db.CreateCommand();
        command.CommandText=RemoveGuildExtensions+"""
            INSERT INTO local_entry_accounts(account,phase,cera) VALUES('cloud:17',5,17);
            UPDATE s9a1_storage_state SET phase='Active',write_admission_opened=1,writer_generation=17 WHERE singleton=1;
            ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_23,DROP COLUMN guild_format;
            DROP TABLE local_guild_members;DROP TABLE local_guilds;DROP TABLE local_guild_state;
            """;
        await command.ExecuteNonQueryAsync();
        command.CommandText="ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_1, ADD CONSTRAINT local_entry_accounts_chk_1 "+MySqlSchemaDefinition.CloudAccountCheck;
        await command.ExecuteNonQueryAsync();
        foreach(var table in MySqlSchemaDefinition.RaidTables)
            await MySqlSchemaValidator.ValidateTableAsync(db,table,default);
        var active=(await MySqlSchemaMigrations.ReadStateAsync(db,null,"",default))!;
        var upgraded=await MySqlSchemaMigrations.PrepareAsync(f.Factory,["foundation","local-entry"],default,active.DatabaseId,activeCloudOnly:true);
        Check.Equal(active,upgraded);
        command.CommandText="SELECT cera FROM local_entry_accounts WHERE account='cloud:17'";
        Check.Equal(17L,Convert.ToInt64(await command.ExecuteScalarAsync()));
        foreach(var table in MySqlSchemaDefinition.RaidTables)
            await MySqlSchemaValidator.ValidateTableAsync(db,MySqlSchemaDefinition.RaidTableWithIdentity(table),default);
        await MySqlSchemaMigrations.ValidateBusinessTablesAsync(db,upgraded.Modules,default);
        Check.Equal(upgraded,await MySqlSchemaMigrations.PrepareAsync(f.Factory,["foundation","local-entry"],default,active.DatabaseId,activeCloudOnly:true));
    }
    // The published78310 catalog has guild-v1 and all five raid ledgers, but
    // neither cargo/services tables nor their account markers. Keep the older
    // pre-guild ActiveRaidUpgrade case separate from this actual upgrade source.
    // Downgrade CHECKs in place so character, item and receipt rows remain intact.
    // Restore the weapon regexp literals in the same ALTER as its old slot limits.
    private static string PublishedChecks(string name,params int[] numbers)
    {
        var table=MySqlSchemaDefinition.PreGuildCargoLocalEntry.Single(t=>t.Name==name);
        return $"ALTER TABLE {name} "+string.Join(", ",numbers.Select(number=>
        {
            string check=$"{name}_chk_{number}";
            string expression=MySqlSchemaDefinition.AccountMaterialCheck(table,check);
            return $"DROP CHECK {check}, ADD CONSTRAINT {check} CHECK ({expression})";
        }))+";";
    }
    private static readonly string RemoveGuildApplications=
        "DROP TABLE local_guild_applications; UPDATE s9a1_storage_state SET format_version=4 WHERE singleton=1;"
        +PublishedChecks("local_item_assets",5,11)+PublishedChecks("local_weapon_assets",1,8,9,16);
    // Restore the pre-identity foreign keys before inserting any historical raid rows.
    // Only the derived character index is rebuilt during the stopped upgrade.
    private static readonly string RemoveGuildExtensions=RemoveGuildApplications+LocalGuildGrowthMySqlTests.RemoveProgressSql
        +PublishedChecks("local_account_premium",1)+PublishedChecks("local_asset_position_registry",2)
        +string.Concat(MySqlSchemaDefinition.RaidTables.Select(table=>
            MySqlSchemaDefinition.RaidCharacterConstraint(table.Name) is {} key
                ?$"ALTER TABLE {table.Name} DROP FOREIGN KEY {MySqlSchemaDefinition.CurrentRaidCharacterConstraint(key)}, ADD CONSTRAINT {key} FOREIGN KEY (character_id) REFERENCES local_entry_characters (id);":""))
        +"""
        DROP TRIGGER next_raid_character_identity_insert;
        DROP TABLE local_raid_character_identities;
        ALTER TABLE local_entry_characters DROP CHECK local_entry_characters_chk_4,
            DROP CHECK local_entry_characters_chk_28,DROP COLUMN extended_cargo_capacity,
            ADD CONSTRAINT local_entry_characters_chk_4 CHECK ((job between 0 and 15));
        DROP TABLE local_guild_services;
        ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_25,DROP COLUMN guild_services_format;
        DROP TABLE local_guild_cargo_items;DROP TABLE local_guild_cargo_state;
        ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_24,DROP COLUMN guild_cargo_format;
        """;
    private static async Task PublishedRaidUpgrade()
    {
        await using var database=await MySqlTestDatabase.CreateAsync();ushort character;uint guild;
        await using(var player=await QuestCinematicTests.Fixture.CreateMySql(database:database))
        {
            await SeedGold(player);var store=(MySqlStateStore)player.EntryStore;
            var definition=new LocalGuildDefinition(300000,new string('A',64));store.BindGuildDefinition(definition);
            using var created=await store.PrepareGuildCreateAsync(player.Account,player.Assets,"Published",definition,default);
            created.Commit();character=created.ProposedAccount.Selected!.Id;guild=created.Guild.Id;
        }
        await using var db=await database.Factory.OpenAsync(default);using var command=db.CreateCommand();
        command.CommandText=RemoveGuildExtensions;await command.ExecuteNonQueryAsync();
        foreach(var table in MySqlSchemaDefinition.PreGuildCargoLocalEntry)
            await MySqlSchemaValidator.ValidateTableAsync(db,table,default);
        foreach(var table in MySqlSchemaDefinition.RaidTables)
            await MySqlSchemaValidator.ValidateTableAsync(db,table,default);
        var oldTables=await MySqlSchemaValidator.ReadTablesAsync(db,default);
        Check.True(MySqlSchemaDefinition.GuildCargoTables.Concat(MySqlSchemaDefinition.GuildServicesTables)
            .Concat(MySqlSchemaDefinition.GuildProgressTables).All(t=>!oldTables.ContainsKey(t.Name)));
        command.CommandText="""
            INSERT INTO local_raid_attempts(raid_id,character_id,account,raid_type,source_identity,admission_manifest,
                admission_receipt,runtime_lease,retry_policy_json,policy_json,admitted_day_start,admitted_week_start,
                day_start,week_start,state,credited)
            VALUES(@raid,@character,'local',6,REPEAT('A',64),REPEAT('B',64),'{"preserved":78310}',@lease,'{}','{}',1,0,1,0,1,0)
            """;
        command.Parameters.AddWithValue("@raid",Guid.NewGuid().ToString("N"));command.Parameters.AddWithValue("@character",character);
        command.Parameters.AddWithValue("@lease",Guid.NewGuid().ToString("N"));await command.ExecuteNonQueryAsync();command.Parameters.Clear();
        var active=(await MySqlSchemaMigrations.ReadStateAsync(db,null,"",default))!;
        Check.Equal(MySqlStoragePhase.Active,active.Phase);Check.True(active.WriteAdmissionOpened);
        string before=await Facts();
        var upgraded=await MySqlSchemaMigrations.PrepareAsync(database.Factory,["foundation","local-entry"],default,active.DatabaseId,activeCloudOnly:true);
        Check.Equal(active,upgraded);Check.Equal(before,await Facts());
        await MySqlSchemaMigrations.ValidateBusinessTablesAsync(db,upgraded.Modules,default);
        command.CommandText="SELECT COUNT(*) FROM local_raid_character_identities WHERE character_id=@character AND account='local'";
        command.Parameters.AddWithValue("@character",character);Check.Equal(1L,Convert.ToInt64(await command.ExecuteScalarAsync()));command.Parameters.Clear();
        command.CommandText="SELECT c.gold FROM local_entry_characters c JOIN local_guild_members m ON m.character_id=c.id WHERE m.guild_id=@guild";
        command.Parameters.AddWithValue("@guild",guild);Check.Equal(700000L,Convert.ToInt64(await command.ExecuteScalarAsync()));command.Parameters.Clear();
        command.CommandText="SELECT guild_format+guild_cargo_format+guild_services_format+guild_progress_format FROM local_entry_accounts WHERE account='local'";
        Check.Equal(4L,Convert.ToInt64(await command.ExecuteScalarAsync()));
        Check.Equal(upgraded,await MySqlSchemaMigrations.PrepareAsync(database.Factory,["foundation","local-entry"],default,active.DatabaseId,activeCloudOnly:true));
        Check.Equal(before,await Facts());

        async Task<string> Facts()
        {
            // Exclude only the newly introduced account markers. Persisted
            // profile/receipt bytes, guild identities and every old raid row
            // remain comparable across both the upgrade and its second call.
            command.CommandText="""
                SELECT account,owner,epoch,phase,cera,asset_revision FROM local_entry_accounts ORDER BY account;
                SELECT id,account,revision,gold,gameplay_json FROM local_entry_characters ORDER BY id;
                SELECT * FROM local_character_receipts ORDER BY character_id;
                SELECT * FROM local_character_receipt_appends ORDER BY character_id,append_no;
                SELECT * FROM local_character_receipt_generations ORDER BY character_id;
                SELECT * FROM local_guild_state ORDER BY singleton;
                SELECT * FROM local_guilds ORDER BY id;
                SELECT * FROM local_guild_members ORDER BY character_id;
                """+string.Join(";",MySqlSchemaDefinition.RaidTables.Select(t=>$"SELECT * FROM `{t.Name}` ORDER BY 1,2"));
            var facts=new List<string>();await using var rows=await command.ExecuteReaderAsync();
            do
            {
                while(await rows.ReadAsync())facts.Add(System.Text.Json.JsonSerializer.Serialize(Enumerable.Range(0,rows.FieldCount)
                    .Select(i=>rows.IsDBNull(i)?null:rows.GetValue(i)).ToArray()));
                facts.Add("next-table");
            }while(await rows.NextResultAsync());
            return string.Join('\n',facts);
        }
    }
    private static async Task SchemaUpgrade()
    {
        await using var f=await MySqlTestDatabase.CreateAsync();
        var state=await MySqlSchemaMigrations.PrepareAsync(f.Factory,["foundation","local-entry"],default);
        await using(var db=await f.Factory.OpenAsync(default))
        {
            using var command=db.CreateCommand();command.CommandText=RemoveGuildApplications+LocalGuildGrowthMySqlTests.RemoveProgressSql+"""
                INSERT INTO local_entry_accounts(account,phase,cera) VALUES('local',5,17);
                DROP TABLE local_guild_services;
                ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_25,DROP COLUMN guild_services_format;
                DROP TABLE local_guild_cargo_items;DROP TABLE local_guild_cargo_state;
                ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_24,DROP COLUMN guild_cargo_format,
                    DROP CHECK local_entry_accounts_chk_23,DROP COLUMN guild_format;
                DROP TABLE local_guild_members;
                DROP TABLE local_guilds;
                DROP TABLE local_guild_state;
                """;await command.ExecuteNonQueryAsync();
            // Reconstruct the exact published pre-guild CHECK rather than
            // treating ALTER's ASCII-normalized output as the old baseline.
            command.CommandText="ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_1, ADD CONSTRAINT local_entry_accounts_chk_1 "+MySqlSchemaDefinition.CloudAccountCheck;
            await command.ExecuteNonQueryAsync();
            command.CommandText=MySqlSchemaDefinition.GuildTables[0].CreateSql;await command.ExecuteNonQueryAsync();
        }
        var upgraded=await MySqlSchemaMigrations.PrepareAsync(f.Factory,["foundation","local-entry"],default,state.DatabaseId);
        Check.Equal(state,upgraded);await MySqlSchemaMigrations.PrepareAsync(f.Factory,["foundation","local-entry"],default,state.DatabaseId);
        await using(var db=await f.Factory.OpenAsync(default))
        {
            using var command=db.CreateCommand();command.CommandText="SELECT cera FROM local_entry_accounts WHERE account='local'";Check.Equal(17L,Convert.ToInt64(await command.ExecuteScalarAsync()));
            command.CommandText="DROP TABLE local_guild_members";await command.ExecuteNonQueryAsync();
        }
        await Check.ThrowsAsync<InvalidDataException>(()=>MySqlSchemaMigrations.PrepareAsync(f.Factory,["foundation","local-entry"],default,state.DatabaseId));
    }
    private sealed record BootstrapOutcome(LocalAccountSnapshot Account,LocalAssetsSnapshot Assets):IModuleOutcome
    {
        public string Status=>"SyntheticGuildBootstrap";
        public ImmutableArray<IModuleState> StateChanges=>[Account,Assets];
    }
    private static async Task PreGuildAuthentication()
    {
        await using var f=await MySqlTestDatabase.CreateAsync();
        var state=await MySqlSchemaMigrations.PrepareAsync(f.Factory,["foundation","local-entry"],default);
        await MySqlReleaseInitialization.InitializeAsync(f.Factory,state.DatabaseId,default);
        await MySqlStorageActivation.ActivateFreshCloudAsync(f.Factory,state.DatabaseId,default);
        await using(var db=await f.Factory.OpenAsync(default))
        {
            using var command=db.CreateCommand();command.CommandText=RemoveGuildApplications+LocalGuildGrowthMySqlTests.RemoveProgressSql+"""
                DROP TABLE local_guild_services;
                ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_25,DROP COLUMN guild_services_format;
                DROP TABLE local_guild_cargo_items;DROP TABLE local_guild_cargo_state;
                ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_24,DROP COLUMN guild_cargo_format,
                    DROP CHECK local_entry_accounts_chk_23,DROP COLUMN guild_format;
                DROP TABLE local_guild_members;DROP TABLE local_guilds;DROP TABLE local_guild_state;
                """;await command.ExecuteNonQueryAsync();
            command.CommandText="ALTER TABLE local_entry_accounts DROP CHECK local_entry_accounts_chk_1, ADD CONSTRAINT local_entry_accounts_chk_1 "+MySqlSchemaDefinition.CloudAccountCheck;
            await command.ExecuteNonQueryAsync();
            command.CommandText="UPDATE local_entry_accounts SET cera=999999 WHERE account='local'";await command.ExecuteNonQueryAsync();
        }
        await Check.ThrowsAsync<InvalidDataException>(()=>MySqlSchemaMigrations.EnableCloudAuthenticationAsync(f.Factory,state.DatabaseId,default));
        await using(var db=await f.Factory.OpenAsync(default))
        {
            using var command=db.CreateCommand();command.CommandText="SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='local_guild_state'";
            Check.Equal(0L,Convert.ToInt64(await command.ExecuteScalarAsync()));
            command.CommandText="SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='local_entry_accounts' AND COLUMN_NAME='guild_format'";
            Check.Equal(0L,Convert.ToInt64(await command.ExecuteScalarAsync()));
            command.CommandText="UPDATE local_entry_accounts SET cera=1000000 WHERE account='local'";await command.ExecuteNonQueryAsync();
        }
        var extended=await MySqlSchemaMigrations.EnableCloudAuthenticationAsync(f.Factory,state.DatabaseId,default);
        Check.Equal(CloudAccountSchema.Manifest,extended.Modules);Check.Equal(1L,extended.WriterGeneration);
        // Enabling authentication registers the credentials module. The explicit stopped
        // upgrade publishes the new application table before the first writer is admitted.
        await Check.ThrowsAsync<InvalidDataException>(async()=>{await using var denied=await MySqlWriteLease.AcquireAsync(f.Factory,state.DatabaseId,default);});
        Check.Equal(extended,await MySqlSchemaMigrations.PrepareAsync(f.Factory,extended.Modules.Split(','),default,state.DatabaseId,activeCloudOnly:true));
        await using var writer=await MySqlWriteLease.AcquireAsync(f.Factory,state.DatabaseId,default);Check.Equal(2L,writer.Generation);
    }
    private sealed class Bootstrap:ICommandExecutor
    {
        public QuestCinematicTests.Fixture Fixture {get;set;}=null!;
        public ICommandExecutor Inner {get;set;}=null!;
        public ValueTask<CommandEffect> ExecuteAsync(SessionCommand command,CommandContext context,CancellationToken token)
            =>command is ObserveFrameCommand {Name:"SyntheticGuildBootstrap"}
                ?ValueTask.FromResult(new CommandEffect("SyntheticGuildBootstrap",new BootstrapOutcome(Fixture.Account,Fixture.Assets)))
                :Inner.ExecuteAsync(command,context,token);
    }
    private static async Task Tcp()
    {
        var bootstrap=new Bootstrap();await using var owner=new GameSession(8,bootstrap);
        await using var f=await QuestCinematicTests.Fixture.CreateMySql(owner.Id);await SeedGold(f);
        var store=(MySqlStateStore)f.EntryStore;var catalog=new Catalog(new(300000,new string('A',64)));store.BindGuildDefinition(catalog.Definition);
        bootstrap.Fixture=f;bootstrap.Inner=new LocalGuildExecutor(store,f.AssetsStore,catalog,new FoundationExecutor());
        await owner.SubmitAsync(new ObserveFrameCommand("SyntheticGuildBootstrap"));
        var sink=new MemorySink();
        await using var server=new TcpServer(new(){ChannelPort=0,GamePort=0,ReceiveQueueCapacity=8,SendQueueCapacity=8,SessionQueueCapacity=8},
            new RouteRegistry(new LocalGuildCreationModule(store,store,store,catalog).Routes(LocalGuildModule.Routes())),sink,NullLogger.Instance,()=>owner);
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(25));await server.StartAsync(deadline.Token);
        using var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp){NoDelay=true};
        using var cancellation=deadline.Token.Register(socket.Dispose);await socket.ConnectAsync(IPAddress.Loopback,server.GamePort,deadline.Token);
        await LocalEntryTests.Send(socket,158,[],1);
        await LocalEntryTests.Send(socket,156,Convert.FromHexString("05000000416C706861"),2);Check.Bytes([1],(await LocalEntryTests.ReadExpected(socket,1,156,2)).Body);
        await LocalEntryTests.Send(socket,68,[1,0,0,0],3);Check.Bytes([0,0,0],(await LocalEntryTests.ReadExpected(socket,1,68,3)).Body);
        Check.Equal(1000000L,owner.Snapshot.Get<LocalAssetsSnapshot>()!.Gold);Check.True(owner.Snapshot.Get<LocalAccountSnapshot>()!.Selected!.Gameplay.Guild is null);
        await LocalEntryTests.Send(socket,68,[1,0,0,0],4);Check.Bytes([0,0,0],(await LocalEntryTests.ReadExpected(socket,1,68,4)).Body);
        await LocalEntryTests.Send(socket,67,[],5);Check.Bytes([0,0,0],(await LocalEntryTests.ReadExpected(socket,1,67,5)).Body);
        await LocalEntryTests.Send(socket,140,[0,0,0,0],6);
        Check.Bytes(Convert.FromHexString("01 00000000 00000000 0000 0000 00000000".Replace(" ","")),
            (await LocalEntryTests.ReadExpected(socket,1,140,6)).Body);
        await LocalEntryTests.Send(socket,140,[7,0,0,0],7);
        Check.Bytes([0,0,0],(await LocalEntryTests.ReadExpected(socket,1,140,7)).Body);
        Check.Equal(1000000L,owner.Snapshot.Get<LocalAssetsSnapshot>()!.Gold);await server.StopAsync();
    }
}
