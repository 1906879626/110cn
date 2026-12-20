using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text.Json;
using Serve100.Game;
using Serve100.Host;
using Serve100.Infrastructure.Resources;
using Serve100.Protocol;

namespace Serve100.Tests;

internal static class Client110AccountQuestTests
{
    private const string GuideShoesText = """
        [name]
        `冒险图鉴引导 I`
        [account quest]
        1
        [grade]
        `[guide]`
        [difficulty]
        `M`
        [npc index]
        2
        [complete npc index]
        2
        [job]
        `[all]`
        [grow type]
        -1
        [sub type]
        -1
        [level]
        1 10000
        [type]
        `[meet npc]`
        [int data]
        2
        [/int data]
        [reward type]
        `[item]`
        [reward int data]
        100261068 1
        [/reward int data]
        """;

    private const string GuideRegisterText = """
        [name]
        `冒险图鉴引导 II`
        [grade]
        `[guide]`
        [difficulty]
        `M`
        [npc index]
        2
        [complete npc index]
        2
        [synchronization account quest]
        1
        [job]
        `[all]`
        [grow type]
        -1
        [sub type]
        -1
        [level]
        1 10000
        [type]
        `[register adventure collection equip item]`
        [int data]
        100261068
        [/int data]
        [reward type]
        `[item]`
        [reward int data]
        0 0
        [/reward int data]
        [pre required quest]
        21650
        [/pre required quest]
        """;

    private const string SyncSideText = """
        [name]
        `交易中间商茱莱亚`
        [grade]
        `[side]`
        [difficulty]
        `M`
        [npc index]
        400001433
        [complete npc index]
        -1
        [job]
        `[all]`
        [grow type]
        -1
        [level]
        1 10000
        [type]
        `[meet npc]`
        [sub type]
        -1
        [int data]
        400001433
        [/int data]
        [reward type]
        `[item]`
        [reward int data]
        0 0
        [/reward int data]
        [synchronization account quest]
        1
        """;

    private const string GrowthGuideAccountText = """
        [name]
        `账号成长指南示例`
        [grade]
        `[110lv growth guide]`
        [difficulty]
        `M`
        [npc index]
        -1
        [complete npc index]
        -1
        [synchronization account quest]
        1
        [job]
        `[all]`
        [grow type]
        -1
        [sub type]
        0
        [level]
        110 10000
        [type]
        `[equipment system]`
        [int data]
        1
        [/int data]
        [reward type]
        `[item]`
        [reward int data]
        0 0
        [/reward int data]
        """;

    public static IEnumerable<(string, Func<Task>)> Cases()
    {
        yield return ("110CN B300 quest award uses room freed by hand-in gold", () => HandInReward(100, 75));
        yield return ("110CN B300 quest overflow discards only the net excess", () => HandInReward(50, 75));
        yield return ("110CN B300 quest with no fee still observes the cap", () => HandInReward(0, 75));
        yield return ("110CN B299 shared completion rejects stale reward objective", () => SharedReceipt(1));
        yield return ("110CN B299 shared completion requires accepted objective", () => SharedReceipt(2));
        yield return ("110CN B299 shared completion accepts matching receipt", () => SharedReceipt(0));
        yield return ("110CN B298 shared quest refresh rejects wallet mutation", () => SharedSyncAssets(true));
        yield return ("110CN B298 shared quest refresh can clear stale active state", () => SharedSyncAssets(false));
        yield return ("110CN B297 rebind quest supply objective without granting twice", () => AcceptSupply(true));
        yield return ("110CN B297 fresh acceptance grants missing quest supply", () => AcceptSupply(false));
        yield return ("110CN B296 account prerequisite permits visible follow-up before legacy refresh", () => SharedDependency(true, false));
        yield return ("110CN B296 missing shared prerequisite still blocks acceptance", () => SharedDependency(false, false));
        yield return ("110CN B296 unsynced shared collision blocks acceptance", () => SharedDependency(true, true));
        yield return ("110CN B296 unrelated sibling progress does not block acceptance", () => SharedDependency(false, true));
        yield return ("110CN B295 image call retry does not charge twice", () => CallAgain(true, 25000));
        yield return ("110CN B295 last gold still replays paid call", () => CallAgain(true, 10000));
        yield return ("110CN B295 different call sequence charges separately", () => CallAgain(false, 25000));
        yield return ("110CN account quest parser recognizes [account quest] and [synchronization account quest]", ParserAndRealPvf);
        yield return ("110CN Host projection merges account cleared quests and hides completed active/available quests", HostProjection);
        yield return ("110CN account quest rules collect legacy completions, clear active peers, and skip cleared growth guides", RulesAndGrowthGuide);
    }

    public static IEnumerable<(string, Func<Task>)> FullCases()
    {
        yield return ("110CN account quest completion atomically shares completion, clears peer active quests, inherits, and rolls back on failure", SharedCompletionAndRollbackMySql);
        yield return ("110CN legacy account quest sync clears active duplicates on town refresh and prevents re-accepting growth guide", LegacySyncAndGrowthGuideMySql);
    }

    private static Task ParserAndRealPvf()
    {
        var q21650 = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true);
        var q21651 = LocalQuestCatalog.Parse(21651, GuideRegisterText, retainUnsupportedEligibility: true, isClient110: true);
        var q26502 = LocalQuestCatalog.Parse(26502, SyncSideText, retainUnsupportedEligibility: true, isClient110: true);
        var q21325 = LocalQuestCatalog.Parse(21325, GrowthGuideAccountText, retainUnsupportedEligibility: true, isClient110: true);
        var q3100 = LocalQuestCatalog.Parse(3100, AccountStoryQuestTests.Text.Replace("\r", ""), retainUnsupportedEligibility: true, isClient110: true);

        Check.True(q21650.AccountShared && !q21650.AccountStory && !q21650.HasUnsupportedEligibility);
        Check.True(q21651.AccountShared && !q21651.AccountStory && !q21651.HasUnsupportedEligibility);
        Check.True(q26502.AccountShared && !q26502.AccountStory && !q26502.HasUnsupportedEligibility);
        Check.True(q21325.AccountShared && !q21325.AccountStory && !q21325.HasUnsupportedEligibility);
        Check.True(q3100.AccountStory && !q3100.AccountShared);

        // 100-cap baseline does not set AccountShared.
        var q26502_100 = LocalQuestCatalog.Parse(26502, SyncSideText, retainUnsupportedEligibility: true, isClient110: false);
        Check.True(!q26502_100.AccountShared && q26502_100.HasUnsupportedEligibility);

        const string pvfPath = @"E:\DNF\地下城与勇士：创新世纪\Script.pvf";
        string profilePath = Path.Combine(Program.Root, "Data", "Client110Profile.json");
        if (File.Exists(pvfPath) && File.Exists(profilePath))
        {
            using var pvf = new PvfResourceProvider(pvfPath, profilePath, budgetPolicy: ResourceBudgetPolicy.Client110);
            var catalog = new LocalQuestCatalog(pvf);
            catalog.Prepare([3100, 3101, 8717, 21304, 21321, 21325, 21650, 21651, 21652, 26502]);
            foreach (ushort id in new ushort[] { 8717, 21325, 21650, 21651, 21652, 26502 })
            {
                var q = catalog.Get(id)!;
                Check.True(q.AccountShared && !q.AccountStory && q.UnsupportedReason is null, $"Q{id} should be AccountShared");
            }
            foreach (ushort id in new ushort[] { 3100, 3101 })
                Check.True(catalog.Get(id)!.AccountStory && !catalog.Get(id)!.AccountShared, $"Q{id} remains AccountStory");
        }
        return Task.CompletedTask;
    }

    private static async Task HostProjection()
    {
        var q21650 = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true);
        var q21651 = LocalQuestCatalog.Parse(21651, GuideRegisterText, retainUnsupportedEligibility: true, isClient110: true);
        var q26502 = LocalQuestCatalog.Parse(26502, SyncSideText, retainUnsupportedEligibility: true, isClient110: true);
        var catalog = new Catalog([q21650, q21651, q26502]);

        var stats = new LocalEntryTests.SyntheticTemplates().Get(0)!.Stats;
        var charA = new LocalCharacter(1, 0, "RoleA", 0, 110, 0, 1, stats, 38, 1, 450, 210, 5, 0, "")
        {
            Gameplay = new([], new(0, 13, 0, 1, 156, 156, 0, 100, 80),
                LocalQuestState.Empty with { Cleared = ImmutableDictionary<ushort, byte>.Empty.Add(21650, 1).Add(26502, 1) },
                true)
        };
        var charB = new LocalCharacter(2, 1, "RoleB", 0, 110, 0, 1, stats, 38, 1, 450, 210, 5, 0, "")
        {
            Gameplay = new([], new(0, 13, 0, 1, 156, 156, 0, 100, 80),
                LocalQuestState.Empty with
                {
                    Active = ImmutableDictionary<ushort, LocalActiveQuest>.Empty.Add(26502, new(q26502.Hash, [1u], []))
                },
                true)
        };
        var account = new LocalAccountSnapshot("cloud:test", Guid.NewGuid(), 1, LocalEntryPhase.TownReady, [charA, charB], charB)
        {
            Adventure = LocalAdventureState.Empty with { AccountClearedQuests = [21650] }
        };

        var cleared = Client110QuestsCommerceModule.BuildClearedQuestIds(charB, unlockSpecialChannelQuests: false, catalog, account);
        Check.True(cleared.Contains(21650u) && cleared.Contains(26502u));

        var available = Client110QuestsCommerceModule.BuildAvailableQuestIds(charB, catalog, account: account);
        Check.True(!available.Contains((ushort)21650) && !available.Contains((ushort)26502));
        Check.True(available.Contains((ushort)21651)); // Prerequisite 21650 is cleared at account level, 21651 itself not yet cleared.

        var session = new GameSession(16, new PassThroughExecutor());
        await using var _ = session;
        await session.SubmitAsync(new SeedSessionCommand(account), default);

        var sent = new List<WirePacket>();
        var ctx = new RouteContext(session, (raw, _) =>
        {
            sent.Add(PacketCodec.Decode(raw, TransportKind.Game, PacketDirection.ServerToClient));
            return ValueTask.CompletedTask;
        }, (_, _) => ValueTask.CompletedTask)
        {
            Client110Bridge = true
        };

        await Client110QuestsCommerceModule.ProjectQuestsInternalAsync(ctx, 1, charB, catalog, null, default);
        var n561 = sent.Single(p => p.Opcode == Client110QuestPackets.ActiveQuestsOpcode);
        Check.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(n561.Body)); // 26502 excluded from active group 1
        var n342 = sent.Single(p => p.Opcode == Client110QuestPackets.ClearedQuestsOpcode);
        uint n342Count = BinaryPrimitives.ReadUInt32LittleEndian(n342.Body);
        var n342Ids = Enumerable.Range(0, (int)n342Count)
            .Select(i => BinaryPrimitives.ReadUInt32LittleEndian(n342.Body.AsSpan(4 + i * 4)))
            .ToArray();
        Check.True(n342Ids.Contains(21650u) && n342Ids.Contains(26502u));
    }

    private static Task RulesAndGrowthGuide()
    {
        var q21325 = LocalQuestCatalog.Parse(21325, GrowthGuideAccountText, retainUnsupportedEligibility: true, isClient110: true);
        var q21650 = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true);
        var catalog = new Catalog([q21325, q21650]);

        var stats = new LocalEntryTests.SyntheticTemplates().Get(0)!.Stats;
        var charA = new LocalCharacter(1, 0, "RoleA", 0, 110, 0, 1, stats, 38, 1, 450, 210, 5, 0, "")
        {
            Gameplay = new([], new(0, 13, 0, 1, 156, 156, 0, 100, 80),
                LocalQuestState.Empty with { Cleared = ImmutableDictionary<ushort, byte>.Empty.Add(21325, 1).Add(21650, 1) },
                true)
        };
        var charB = new LocalCharacter(2, 1, "RoleB", 0, 110, 0, 1, stats, 38, 1, 450, 210, 5, 0, "")
        {
            Gameplay = new([], new(0, 13, 0, 1, 156, 156, 0, 100, 80),
                LocalQuestState.Empty with
                {
                    Active = ImmutableDictionary<ushort, LocalActiveQuest>.Empty.Add(21650, new(q21650.Hash, [1u], []))
                },
                true)
        };
        var account = new LocalAccountSnapshot("cloud:test", Guid.NewGuid(), 1, LocalEntryPhase.TownReady, [charA, charB], charB);

        var collected = LocalAccountQuestRules.CollectClearedIds(account, catalog);
        Check.True(collected.SetEquals([(ushort)21325, (ushort)21650]));
        Check.True(LocalAccountQuestRules.NeedsSync(account, catalog));

        var updatedB = LocalAccountQuestRules.ApplyToCharacter(charB, collected);
        Check.Equal((byte)1, updatedB.Gameplay.Quests.Cleared[21650]);
        Check.Equal((byte)1, updatedB.Gameplay.Quests.Cleared[21325]);
        Check.True(!updatedB.Gameplay.Quests.Active.ContainsKey(21650));

        // After applying account cleared IDs, SyncGrowthGuideActive does not re-accept Q21325.
        var syncedGrowth = LocalQuestsRules.SyncGrowthGuideActive(updatedB, catalog);
        Check.True(!syncedGrowth.Gameplay.Quests.Active.ContainsKey(21325));

        // New character birth inheritance via LocalAccountStoryRules.Inherit
        var adventure = LocalAdventureState.Empty with { AccountClearedQuests = collected };
        var inherited = LocalAccountStoryRules.Inherit(LocalGameplayProfile.Empty, adventure);
        Check.Equal((byte)1, inherited.Quests.Cleared[21650]);
        Check.Equal((byte)1, inherited.Quests.Cleared[21325]);
        return Task.CompletedTask;
    }

    private static async Task SharedCompletionAndRollbackMySql()
    {
        var q21650 = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true);
        var q21651 = LocalQuestCatalog.Parse(21651, GuideRegisterText, retainUnsupportedEligibility: true, isClient110: true);
        var catalog = new Catalog([q21650, q21651]);
        var shoeTemplate = new LocalItemTemplate(100261068u, LocalItemKind.Equipment, 9, 64, 15, 1, 20, 1, ushort.MaxValue, new string('A', 64));

        await using var f = await QuestCinematicTests.Fixture.CreateMySql(catalog: catalog);
        ushort first = f.Account.Selected!.Id;

        await Apply(new LocalQuestAcceptCommand(21650), LocalGameplayStatus.Accepted);
        await List();
        ushort second = await Create("AltChar");
        await Select(second);
        await Apply(new LocalQuestAcceptCommand(21650), LocalGameplayStatus.Accepted);

        await SelectRole(first);
        await Apply(new LocalQuestTriggerCommand(21650, 0, 0), LocalGameplayStatus.Progressed);

        // Failure injection: peer character update fails -> entire transaction rolls back cleanly.
        string before = await Facts();
        await f.ExecuteMySqlAsync($"""
            CREATE TRIGGER account_quest_peer_fail BEFORE UPDATE ON local_entry_characters FOR EACH ROW
            BEGIN IF OLD.id={second} AND OLD.gameplay_json<>NEW.gameplay_json THEN
              SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='account quest peer fail'; END IF; END
            """);
        try { await Reject(new LocalQuestCompleteCommand(21650), LocalGameplayStatus.PersistenceFailure); }
        finally { await f.ExecuteMySqlAsync("DROP TRIGGER account_quest_peer_fail"); }
        Check.Equal(before, await Facts());

        // Role A completes 21650 -> receives 100261068, AccountClearedQuests records 21650, Role B's active 21650 is cleared.
        await Apply(new LocalQuestCompleteCommand(21650), LocalGameplayStatus.Completed);
        Check.True(f.Account.Adventure.AccountClearedQuests.Contains(21650));
        Check.Equal(1, f.Assets.Items.Count(i => i.Template.TemplateId == 100261068u));
        Check.True(f.Account.Characters.All(c => c.Gameplay.Quests.Cleared.GetValueOrDefault((ushort)21650) == 1
            && !c.Gameplay.Quests.Active.ContainsKey(21650)));

        // Switch to Role B -> cannot accept or complete 21650 (only 1 shoe on whole account).
        await SelectRole(second);
        await Reject(new LocalQuestAcceptCommand(21650));
        await Reject(new LocalQuestCompleteCommand(21650));
        Check.Equal(0, f.Assets.Items.Count(i => i.Template.TemplateId == 100261068u));

        // Role B accepts and completes 21651 ([synchronization account quest] 1).
        await Apply(new LocalQuestAcceptCommand(21651), LocalGameplayStatus.Accepted);
        await Apply(new LocalQuestCompleteCommand(21651), LocalGameplayStatus.Completed);
        Check.True(f.Account.Adventure.AccountClearedQuests.SetEquals([(ushort)21650, (ushort)21651]));
        Check.True(f.Account.Characters.All(c => c.Gameplay.Quests.Cleared.GetValueOrDefault((ushort)21651) == 1));

        // Cold login & create Role C -> automatically inherits 21650 and 21651.
        await f.EntryStore.ReleaseOwnerAsync(f.Account.OwnerGuid, default);
        var cold = await f.ColdMySqlStoreAsync();
        using (var login = await cold.PrepareLoginAsync(Guid.NewGuid(), default)) { login.Commit(); f.Account = login.Proposed; }
        using (var list = await cold.PrepareSaveAsync(f.Account, f.Account with { Phase = LocalEntryPhase.CharacterList }, false, default))
        { list.Commit(); f.Account = list.Proposed; }
        ushort third = await Create("NewAlt");
        await Select(third);
        Check.Equal((byte)1, f.Account.Selected!.Gameplay.Quests.Cleared.GetValueOrDefault((ushort)21650));
        Check.Equal((byte)1, f.Account.Selected.Gameplay.Quests.Cleared.GetValueOrDefault((ushort)21651));
        await Reject(new LocalQuestAcceptCommand(21650));
        await Reject(new LocalQuestAcceptCommand(21651));

        LocalQuestsExecutor Executor() => new(f.AssetsStore, catalog, new StableProgression(), id => id == 100261068u ? shoeTemplate : null, new FoundationExecutor());
        async Task Apply(SessionCommand command, LocalGameplayStatus expected)
        {
            var effect = await Executor().ExecuteAsync(command, f.Context(), default);
            using var prepared = effect.Prepared;
            var publication = prepared?.Success ?? effect;
            Check.True(prepared?.Commit() is null);
            var outcome = (LocalGameplayOutcome)publication.Outcome!;
            Check.True(expected == outcome.Result, $"Expected {expected}, got {outcome.Result}: {outcome.Reason}");
            if (outcome.Apply) { f.Account = outcome.Account; f.Assets = outcome.Assets!; f.Replay = outcome.QuestReplay ?? f.Replay; }
        }
        async Task Reject(SessionCommand command, LocalGameplayStatus expected = LocalGameplayStatus.Rejected)
        {
            string snap = await Facts();
            var effect = await Executor().ExecuteAsync(command, f.Context(), default);
            using var prepared = effect.Prepared;
            Check.True(prepared is null);
            var outcome = (LocalGameplayOutcome)effect.Outcome!;
            Check.Equal(expected, outcome.Result);
            Check.Equal(snap, await Facts());
        }
        async Task List()
        {
            using var write = await f.EntryStore.PrepareSaveAsync(f.Account, f.Account with { Phase = LocalEntryPhase.CharacterList, Selected = null }, false, default);
            write.Commit(); f.Account = write.Proposed; f.Replay = LocalQuestAcceptReplay.Empty;
        }
        async Task<ushort> Create(string name)
        {
            var template = new LocalEntryTests.SyntheticTemplates().Get(0)! with
            {
                Gameplay = new([], new(0, 13, 0, 0, 156, 156, 0, 100, 80), LocalQuestState.Empty, true)
            };
            using var write = await f.EntryStore.PrepareCreateAsync(f.Account, name, template, 1, default);
            write.Commit(); f.Account = write.Proposed; return f.Account.Characters.Single(c => c.Name == name).Id;
        }
        async Task Select(ushort id)
        {
            using var write = await f.EntryStore.PrepareSaveAsync(f.Account, f.Account with { Phase = LocalEntryPhase.TownReady, Selected = f.Account.Characters.Single(c => c.Id == id) }, false, default);
            write.Commit(); f.Account = write.Proposed; f.Assets = await f.AssetsStore.ReadAssetsAsync(f.Account, default); f.Replay = LocalQuestAcceptReplay.Empty;
        }
        async Task SelectRole(ushort id) { await List(); await Select(id); }
        async Task<string> Facts()
        {
            var rows = new List<string>();
            await using var db = await f.OpenMySqlAsync();
            using var query = db.CreateCommand();
            query.CommandText = "SELECT CONCAT(c.id,':',c.revision,':',HEX(c.gameplay_json),':',HEX(r.receipts_json)) FROM local_entry_characters c JOIN local_character_receipts r ON r.character_id=c.id ORDER BY c.id";
            await using (var reader = await query.ExecuteReaderAsync())
                while (await reader.ReadAsync()) rows.Add(reader.GetString(0));
            query.CommandText = "SELECT COALESCE(HEX(state_json),'') FROM local_account_adventure";
            rows.Add(Convert.ToString(await query.ExecuteScalarAsync()) ?? "");
            return string.Join('|', rows);
        }
    }

    private static async Task LegacySyncAndGrowthGuideMySql()
    {
        var q21650 = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true);
        var q21651 = LocalQuestCatalog.Parse(21651, GuideRegisterText, retainUnsupportedEligibility: true, isClient110: true);
        var q26502 = LocalQuestCatalog.Parse(26502, SyncSideText, retainUnsupportedEligibility: true, isClient110: true);
        var q21325 = LocalQuestCatalog.Parse(21325, GrowthGuideAccountText, retainUnsupportedEligibility: true, isClient110: true);
        var catalog = new Catalog([q21650, q21651, q26502, q21325]);

        await using var f = await QuestCinematicTests.Fixture.CreateMySql(catalog: catalog);
        ushort first = f.Account.Selected!.Id;

        // Seed legacy state directly on Role A (no AccountClearedQuests yet).
        var clearedA = ImmutableDictionary<ushort, byte>.Empty
            .Add(21650, 1).Add(21651, 1).Add(26502, 1).Add(21325, 1);
        await f.Save(f.Account.Selected! with
        {
            Level = 110,
            Gameplay = f.Account.Selected.Gameplay with { Quests = f.Account.Selected.Gameplay.Quests with { Cleared = clearedA } }
        });
        Check.True(f.Account.Adventure.AccountClearedQuests.IsEmpty);

        using (var list = await f.EntryStore.PrepareSaveAsync(f.Account, f.Account with { Phase = LocalEntryPhase.CharacterList, Selected = null }, false, default))
        { list.Commit(); f.Account = list.Proposed; }

        var template = new LocalEntryTests.SyntheticTemplates().Get(0)! with
        {
            Gameplay = new([], new(0, 13, 0, 0, 156, 156, 0, 100, 80), LocalQuestState.Empty, true)
        };
        using (var create = await f.EntryStore.PrepareCreateAsync(f.Account, "LegacyAlt", template, 1, default))
        { create.Commit(); f.Account = create.Proposed; }

        ushort second = f.Account.Characters.Single(c => c.Id != first).Id;
        using (var sel = await f.EntryStore.PrepareSaveAsync(f.Account, f.Account with { Phase = LocalEntryPhase.TownReady, Selected = f.Account.Characters.Single(c => c.Id == second) }, false, default))
        { sel.Commit(); f.Account = sel.Proposed; f.Assets = await f.AssetsStore.ReadAssetsAsync(f.Account, default); }

        // Seed Role B with in-progress active quests 21651 & 26502.
        await f.Save(f.Account.Selected! with
        {
            Level = 110,
            Gameplay = f.Account.Selected.Gameplay with
            {
                Quests = LocalQuestState.Empty with
                {
                    Active = ImmutableDictionary<ushort, LocalActiveQuest>.Empty
                        .Add(21651, new(q21651.Hash, [1u], []))
                        .Add(26502, new(q26502.Hash, [1u], []))
                }
            }
        });
        Check.True(LocalAccountQuestRules.NeedsSync(f.Account, catalog));

        var executor = new LocalQuestsExecutor(f.AssetsStore, catalog, new StableProgression(), _ => null, new FoundationExecutor());
        var effect = await executor.ExecuteAsync(new LocalDailyQuestRefreshCommand(), f.Context(), default);
        using (var prepared = effect.Prepared)
        {
            Check.True(prepared is not null && prepared.Commit() is null);
            var outcome = (LocalGameplayOutcome)prepared!.Success.Outcome!;
            Check.Equal(LocalGameplayStatus.Initialized, outcome.Result);
            f.Account = outcome.Account;
            f.Assets = outcome.Assets!;
        }

        Check.True(f.Account.Adventure.AccountClearedQuests.SetEquals([(ushort)21325, (ushort)21650, (ushort)21651, (ushort)26502]));
        Check.True(!f.Account.Selected!.Gameplay.Quests.Active.ContainsKey(21651));
        Check.True(!f.Account.Selected.Gameplay.Quests.Active.ContainsKey(26502));
        Check.True(!f.Account.Selected.Gameplay.Quests.Active.ContainsKey(21325));
        Check.Equal((byte)1, f.Account.Selected.Gameplay.Quests.Cleared[21650]);
        Check.Equal((byte)1, f.Account.Selected.Gameplay.Quests.Cleared[21651]);
        Check.Equal((byte)1, f.Account.Selected.Gameplay.Quests.Cleared[26502]);
        Check.Equal((byte)1, f.Account.Selected.Gameplay.Quests.Cleared[21325]);
        Check.True(!LocalAccountQuestRules.NeedsSync(f.Account, catalog));

        // Cold re-login preserves synced state with no further mutations needed.
        await f.EntryStore.ReleaseOwnerAsync(f.Account.OwnerGuid, default);
        var cold = await f.ColdMySqlStoreAsync();
        using (var login = await cold.PrepareLoginAsync(Guid.NewGuid(), default)) { login.Commit(); f.Account = login.Proposed; }
        using (var sel = await cold.PrepareSaveAsync(f.Account, f.Account with { Phase = LocalEntryPhase.TownReady, Selected = f.Account.Characters.Single(c => c.Id == second) }, false, default))
        { sel.Commit(); f.Account = sel.Proposed; }
        Check.True(f.Account.Adventure.AccountClearedQuests.SetEquals([(ushort)21325, (ushort)21650, (ushort)21651, (ushort)26502]));
        Check.True(!LocalAccountQuestRules.NeedsSync(f.Account, catalog));
    }

    private sealed class Catalog(IEnumerable<LocalQuestDefinition> rows) : ILocalQuestCatalog
    {
        private readonly ImmutableDictionary<ushort, LocalQuestDefinition> _byId = rows.ToImmutableDictionary(q => q.Id);
        public LocalQuestDefinition? Get(ushort id) => _byId.GetValueOrDefault(id);
        public ImmutableArray<LocalQuestDefinition> All => _byId.Values.OrderBy(q => q.Id).ToImmutableArray();
        public bool TolerateCrossVersionActive => true;
        public uint ExperienceReward(LocalQuestDefinition quest, byte level) => 0;
    }

    private sealed class StableProgression : ILocalProgressionCatalog
    {
        public byte EffectiveMaxLevel => 110;
        public long ThresholdForNext(byte level) => 1_000_000_000;
        public ushort SkillPointsAtLevel(byte level) => 13;
        public LocalCharacterStats Growth(byte job, byte level, byte grow, LocalCharacterStats saved) => saved;
    }

    private sealed class PassThroughExecutor : ICommandExecutor
    {
        public ValueTask<CommandEffect> ExecuteAsync(SessionCommand command, CommandContext context, CancellationToken token)
            => command is SeedSessionCommand seed
                ? ValueTask.FromResult(new CommandEffect("Seed", new SeedSessionOutcome(seed.Account)))
                : ValueTask.FromResult(new CommandEffect("Unhandled"));
    }

    private sealed record SeedSessionCommand(LocalAccountSnapshot Account) : SessionCommand;
    private sealed record SeedSessionOutcome(LocalAccountSnapshot Account) : IModuleOutcome
    {
        public string Status => "Seeded";
        public ImmutableArray<IModuleState> StateChanges => [Account];
    }

    private static (LocalAccountSnapshot Account, LocalAssetsSnapshot Assets) QuestOwner()
    {
        var stats = new LocalEntryTests.SyntheticTemplates().Get(0)!.Stats;
        var hero = new LocalCharacter(1, 0, "RoleA", 0, 110, 0, 1, stats, 38, 1, 450, 210, 5, 0, new('C', 64))
        {
            Gameplay = new([], new(0, 13, 0, 1, 156, 156, 0, 100, 80), LocalQuestState.Empty, true)
        };
        var account = new LocalAccountSnapshot("cloud:9103", Guid.NewGuid(), 1, LocalEntryPhase.TownReady, [hero], hero);
        return (account, new(account.OwnerGuid, 1, 1, 1, []));
    }

    private static CommandContext QuestContext(LocalAccountSnapshot account, LocalAssetsSnapshot assets)
        => new(account.OwnerGuid, new(true, 0, null, new IModuleState[] { account, assets }.ToImmutableDictionary(s => s.GetType())));

    private static async Task CallAgain(bool duplicate, long gold)
    {
        var (account, assets) = QuestOwner();
        var store = new Client110BakalRaidTests.InMemoryBakalMailStore();
        store.Seed(account, assets with { Gold = gold });
        var executor = new LocalQuestsExecutor(store, new Catalog([]), new StableProgression(), _ => null, new FoundationExecutor());
        async Task Call(ushort seq)
        {
            var effect = await executor.ExecuteAsync(new LocalImageCommunicationCommand(seq), QuestContext(store.Account, store.CurrentAssets), default);
            using var write = effect.Prepared;
            var result = (LocalGameplayOutcome)(write?.Success.Outcome ?? effect.Outcome)!;
            Check.Equal(LocalGameplayStatus.Accepted, result.Result);
            Check.True(write?.Commit() is null);
            Check.Equal(store.CurrentAssets.Gold, result.Assets!.Gold);
        }
        await Call(9);
        await Call(duplicate ? (ushort)9 : (ushort)10);
        Check.Equal(gold - (duplicate ? 10000 : 20000), store.CurrentAssets.Gold);
        Check.Equal(duplicate ? 1 : 2, store.CurrentAssets.Receipts.Count);
    }

    private static Task SharedDependency(bool siblingCleared, bool collision)
    {
        var first = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true);
        var next = LocalQuestCatalog.Parse(21651, GuideRegisterText, retainUnsupportedEligibility: true, isClient110: true);
        if (collision) next = next with { Required = [], Collisions = [first.Id] };
        return SharedDependencyCore(first, next, siblingCleared, collision);
    }

    private static async Task SharedDependencyCore(LocalQuestDefinition first, LocalQuestDefinition next, bool siblingCleared, bool collision)
    {
        var (account, assets) = QuestOwner();
        var hero = account.Selected!;
        var peer = hero with { Id = 2, StorageSlot = 1, Name = "RoleB" };
        if (siblingCleared) peer = LocalAccountQuestRules.ApplyToCharacter(peer, [first.Id]);
        account = account with { Characters = [hero, peer] };
        var catalog = new Catalog([first, next]);
        bool visible = Client110QuestsCommerceModule.BuildAvailableQuestIds(hero, catalog, account: account).Contains(next.Id);
        Check.Equal(siblingCleared != collision, visible);
        var store = new Client110BakalRaidTests.InMemoryBakalMailStore();
        store.Seed(account, assets);
        var executor = new LocalQuestsExecutor(store, catalog, new StableProgression(), _ => null, new FoundationExecutor());
        var effect = await executor.ExecuteAsync(new LocalQuestAcceptCommand(next.Id), QuestContext(account, assets), default);
        using var prepared = effect.Prepared;
        var result = (LocalGameplayOutcome)(prepared?.Success.Outcome ?? effect.Outcome)!;
        Check.Equal(visible ? LocalGameplayStatus.Accepted : LocalGameplayStatus.Rejected, result.Result);
        if (visible)
        {
            Check.True(prepared!.Commit() is null);
            Check.True(store.Account.Selected!.Gameplay.Quests.Active.ContainsKey(next.Id));
            Check.True(!store.Account.Selected.Gameplay.Quests.Cleared.ContainsKey(first.Id));
        }
        else Check.Equal(account, store.Account);
    }

    private static async Task AcceptSupply(bool rebind)
    {
        var (account, assets) = QuestOwner();
        var supply = new LocalItemTemplate(490000001, LocalItemKind.Stackable, 177, 232, ushort.MaxValue, 20, 0, 1, ushort.MaxValue, new('E', 64));
        var q = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true) with
        {
            AccountShared = false, Kind = LocalQuestKind.Seeking, Materials = [new(supply.TemplateId, 1)],
            AcceptItems = [new(supply.TemplateId, 1)]
        };
        if (rebind)
        {
            var hero = account.Selected!;
            var old = LocalQuestState.Empty with { Active = LocalQuestState.Empty.Active.Add(q.Id, new(new('B', 64), [1], [])) };
            hero = hero with { Gameplay = hero.Gameplay with { Quests = old } };
            account = account with { Selected = hero, Characters = [hero] };
        }
        var store = new Client110BakalRaidTests.InMemoryBakalMailStore();
        store.Seed(account, assets);
        var executor = new LocalQuestsExecutor(store, new Catalog([q]), new StableProgression(), _ => supply, new FoundationExecutor());
        var effect = await executor.ExecuteAsync(new LocalQuestAcceptCommand(q.Id), QuestContext(account, assets), default);
        using var write = effect.Prepared ?? throw new InvalidOperationException((effect.Outcome as LocalGameplayOutcome)?.Reason);
        Check.True(write.Commit() is null);
        Check.Equal(q.Hash, store.Account.Selected!.Gameplay.Quests.Active[q.Id].ObjectiveHash);
        Check.Equal(rebind ? 0 : 1, store.CurrentAssets.Items.Length);
    }

    private static Task SharedSyncAssets(bool modified)
    {
        var (account, assets) = QuestOwner();
        var hero = account.Selected!;
        var active = LocalQuestState.Empty with { Active = LocalQuestState.Empty.Active.Add(21650, new(new('A', 64), [1], [])) };
        hero = hero with { Gameplay = hero.Gameplay with { Quests = active } };
        account = account with { Selected = hero, Characters = [hero], Adventure = account.Adventure with { AccountClearedQuests = [21650] } };
        var next = LocalAccountQuestRules.ApplyToCharacter(hero, [21650]);
        var plan = new LocalAccountQuestSyncPlan([21650], next, assets with { Gold = modified ? 1 : 0 });
        if (modified)
            Check.Throws<InvalidDataException>(() => LocalAccountQuestRules.ValidateSyncPlan(account, assets, plan));
        else
            LocalAccountQuestRules.ValidateSyncPlan(account, assets, plan);
        return Task.CompletedTask;
    }

    private static Task SharedReceipt(int scenario)
    {
        var (account, assets) = QuestOwner();
        var q = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true);
        var hero = account.Selected!;
        var active = LocalQuestState.Empty with { Active = LocalQuestState.Empty.Active.Add(q.Id, new(q.Hash, [0], [], NpcMet: true)) };
        if (scenario != 2) hero = hero with { Gameplay = hero.Gameplay with { Quests = active } };
        account = account with { Selected = hero, Characters = [hero] };
        var done = LocalAccountQuestRules.ApplyToCharacter(hero, [q.Id]);
        var result = new LocalQuestCompletionReceipt(q.Id, scenario == 1 ? new('D', 64) : q.Hash, 0, 110, 13, 1, []);
        var receipt = new LocalRewardReceipt("quest:" + q.Id, JsonSerializer.Serialize(new LocalQuestCompleteCommand(q.Id)),
            JsonSerializer.Serialize(result));
        var plan = new LocalAccountQuestCompletionPlan(q, done, LocalReceiptChanges.Add(assets, receipt));
        if (scenario == 0)
            LocalAccountQuestRules.ValidateCompletionPlan(account, assets, plan);
        else
            Check.Throws<InvalidDataException>(() => LocalAccountQuestRules.ValidateCompletionPlan(account, assets, plan));
        return Task.CompletedTask;
    }

    private static async Task HandInReward(uint cost, uint award)
    {
        var (account, assets) = QuestOwner();
        var q = LocalQuestCatalog.Parse(21650, GuideShoesText, retainUnsupportedEligibility: true, isClient110: true)
            with { AccountShared = false, GoldRequirement = cost, GoldAward = award, Rewards = [], RewardRows = [] };
        var hero = account.Selected!;
        var active = LocalQuestState.Empty with { Active = LocalQuestState.Empty.Active.Add(q.Id, new(q.Hash, [0], [], NpcMet: true)) };
        hero = hero with { Gameplay = hero.Gameplay with { Quests = active } };
        account = account with { Selected = hero, Characters = [hero] };
        assets = assets with { Gold = uint.MaxValue };
        var store = new Client110BakalRaidTests.InMemoryBakalMailStore();
        store.Seed(account, assets);
        var executor = new LocalQuestsExecutor(store, new Catalog([q]), new StableProgression(), _ => null, new FoundationExecutor());
        var effect = await executor.ExecuteAsync(new LocalQuestCompleteCommand(q.Id), QuestContext(account, assets), default);
        using var write = effect.Prepared ?? throw new InvalidOperationException((effect.Outcome as LocalGameplayOutcome)?.Reason);
        Check.True(write.Commit() is null);
        uint credited = Math.Min(cost, award);
        Check.Equal(assets.Gold - cost + credited, store.CurrentAssets.Gold);
        var receipt = JsonSerializer.Deserialize<LocalQuestCompletionReceipt>(store.CurrentAssets.Receipts["quest:" + q.Id].Result)!;
        Check.Equal(credited, receipt.GoldAward);
        Check.Equal(award - credited, receipt.DiscardedGoldAward);
    }

}
