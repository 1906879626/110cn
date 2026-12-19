using System.Collections.Immutable;
using Serve100.Game;

namespace Serve100.Tests;

internal static class LocalDungeonCompletionRewardTests
{
    private const uint Item=LocalDungeonCompletionRewardRules.TimeGuideStone;
    private static readonly LocalItemTemplate Template=new(Item,LocalItemKind.Stackable,121,176,ushort.MaxValue,28,0,1,ushort.MaxValue,
        new string('A',64));
    private static readonly LocalItemTemplate Equipment=new(408030089,LocalItemKind.Equipment,121,176,21,1,45,1,ushort.MaxValue,
        new string('D',64)){WornSlotIsNative=true,WeaponQualification=LocalWeaponQualification.None};

    public static IEnumerable<(string,Func<Task>)> Cases()
    {
        yield return ("110CN B200 dungeon common inventory cannot subsume the bag portion",()=>DifferentDestinations(false));
        yield return ("110CN B200 dungeon the same material may be split by destination",()=>DifferentDestinations(true));
        yield return ("110CN B200 dungeon a single common inventory grant remains valid",()=>DifferentDestinations(true,true));
        yield return ("110CN B198 dungeon missing completion row yields a business rejection",()=>IncompleteItem(true));
        yield return ("110CN B198 dungeon missing completion attributes yield a business rejection",()=>IncompleteItem(false));
        yield return ("110CN B198 dungeon complete row still provides its material",CompleteRow);
        yield return ("110CN B189 dungeon merged completion reward cannot exceed a stack limit",()=>MergedStacks(false));
        yield return ("110CN B189 dungeon split completion material honors stack capacity",()=>MergedStacks(true));
        yield return("Dungeon completion accepts PVF quantities without a fixed total or stack split",NativeQuantity);
        yield return("Dungeon completion actual grants accept the frozen PVF item quantities and reject an altered total",GrantIdentity);
        yield return("Dungeon completion validates every supported PVF item instead of assuming time-guide stone",MixedItems);
        yield return("Dungeon completion accepts a native one-item equipment row",EquipmentItem);
    }
    private static Task DifferentDestinations(bool split,bool commonOnly=false)
    {
        var plan=Plan(3);
        var item=plan.Items.Single();
        var common=item with {Template=Template with {AccountCommonInventory=true}};
        if(commonOnly)plan=plan with {Items=[common]};
        else plan=plan with {Total=6,Items=[item,common]};
        var account=new LocalAssetGrantResult(Guid.NewGuid(),Item,45,0,split?3u:6u);
        ImmutableArray<LocalAssetGrantResult> grants=split&&!commonOnly?[new(Guid.NewGuid(),Item,0,121,3),account]:[account];
        var free=new LocalDungeonCardRewardPlan("gold",new string('A',64),1,[]);
        void Verify(Action check)
        {
            if(split)check();
            else Check.Throws<InvalidDataException>(check);
        }
        Verify(()=>LocalDungeonCompletionRewardRules.ValidateCombinedGrants(null,plan,grants));
        Verify(()=>LocalDungeonSettlementRules.ValidateFreeGrants(free,null,plan,grants));
        Verify(()=>LocalDungeonCompletionRewardRules.ValidateGrants(plan,grants));
        return Task.CompletedTask;
    }

    private static Task IncompleteItem(bool missing)
    {
        var plan=Plan(3);
        var broken=plan with {Items=[missing?null!:plan.Items.Single() with {Attributes=null!}]};
        Check.Throws<InvalidDataException>(()=>LocalDungeonCompletionRewardRules.Validate(broken));
        return Task.CompletedTask;
    }
    private static Task CompleteRow()
    {
        var plan=Plan(3);
        Check.Equal(3u,LocalDungeonCompletionRewardRules.Grants(plan).Single().Count);
        return Task.CompletedTask;
    }

    private static Task MergedStacks(bool split)
    {
        var plan=Plan(29);
        var first=new LocalAssetGrantResult(Guid.NewGuid(),Item,0,121,split?28u:29u);
        ImmutableArray<LocalAssetGrantResult> slots=split?[first,new(Guid.NewGuid(),Item,0,122,1)]:[first];
        var free=new LocalDungeonCardRewardPlan("gold",new string('A',64),1,[]);
        void Immediate()=>LocalDungeonCompletionRewardRules.ValidateCombinedGrants(null,plan,slots);
        void OnCard()=>LocalDungeonSettlementRules.ValidateFreeGrants(free,null,plan,slots);
        if(split){Immediate();OnCard();}
        else{Check.Throws<InvalidDataException>(Immediate);Check.Throws<InvalidDataException>(OnCard);}
        return Task.CompletedTask;
    }


    private static LocalDungeonCompletionRewardPlan Plan(uint total)
    {
        var rows=ImmutableArray.CreateBuilder<LocalDungeonCompletionItemReward>();
        for(uint left=total;left>0;)
        {
            uint count=Math.Min(Template.StackLimit,left);
            rows.Add(new(Template,count,new(0,0),new byte[119].ToImmutableArray(),[]));left-=count;
        }
        var plan=new LocalDungeonCompletionRewardPlan(LocalDungeonCompletionRewardRules.Policy,new string('B',64),100000002,0,1,total,rows.ToImmutable());
        LocalDungeonCompletionRewardRules.Validate(plan);return plan;
    }

    private static Task NativeQuantity()
    {
        var low=Plan(23);var high=Plan(28);
        Check.Equal(1,low.Items.Length);Check.Equal(1,high.Items.Length);
        Check.True(low.Items.All(item=>item.Count<=Template.StackLimit));Check.True(high.Items.All(item=>item.Count<=Template.StackLimit));
        Check.Equal((uint)23,low.Items.Aggregate(0U,(sum,item)=>sum+item.Count));
        Check.Equal((uint)28,high.Items.Aggregate(0U,(sum,item)=>sum+item.Count));
        Check.Throws<InvalidDataException>(()=>LocalDungeonSpecialRewardRules.ValidateGrants(null,LocalDungeonCompletionRewardRules.Grants(low)
            .Select((_,index)=>new LocalAssetGrantResult(Guid.NewGuid(),Item,0,(ushort)(121+index),5)).ToImmutableArray()));
        return Task.CompletedTask;
    }

    private static Task GrantIdentity()
    {
        var plan=Plan(26);var actual=plan.Items.Select((item,index)=>new LocalAssetGrantResult(Guid.NewGuid(),Item,0,(ushort)(121+index),item.Count)).ToImmutableArray();
        LocalDungeonCompletionRewardRules.ValidateCombinedGrants(null,plan,actual);
        Check.Throws<InvalidDataException>(()=>LocalDungeonCompletionRewardRules.ValidateCombinedGrants(null,plan,
            actual.SetItem(0,actual[0] with {Granted=actual[0].Granted+1})));
        return Task.CompletedTask;
    }

    private static Task MixedItems()
    {
        var other=Template with {TemplateId=10313056};
        var rows=ImmutableArray.Create(
            new LocalDungeonCompletionItemReward(Template,5,new(0,0),new byte[119].ToImmutableArray(),[]),
            new LocalDungeonCompletionItemReward(other,4,new(0,0),new byte[119].ToImmutableArray(),[]));
        var plan=new LocalDungeonCompletionRewardPlan(LocalDungeonCompletionRewardRules.Policy,new string('C',64),100000002,0,1,9,rows);
        LocalDungeonCompletionRewardRules.Validate(plan);
        var actual=ImmutableArray.Create(
            new LocalAssetGrantResult(Guid.NewGuid(),Template.TemplateId,0,121,5),
            new LocalAssetGrantResult(Guid.NewGuid(),other.TemplateId,0,122,4));
        LocalDungeonCompletionRewardRules.ValidateCombinedGrants(null,plan,actual);
        Check.Throws<InvalidDataException>(()=>LocalDungeonCompletionRewardRules.ValidateCombinedGrants(null,plan,
            actual.SetItem(1,actual[1] with {Granted=3})));
        return Task.CompletedTask;
    }

    private static Task EquipmentItem()
    {
        var raw=new byte[119].ToImmutableArray();
        var plan=new LocalDungeonCompletionRewardPlan(LocalDungeonCompletionRewardRules.Policy,new string('E',64),100000002,0,1,1,
            [new(Equipment,1,new(123456,45),raw,[])]);
        LocalDungeonCompletionRewardRules.Validate(plan);
        var actual=ImmutableArray.Create(new LocalAssetGrantResult(Guid.NewGuid(),Equipment.TemplateId,0,121,1));
        LocalDungeonCompletionRewardRules.ValidateCombinedGrants(null,plan,actual);
        Check.Throws<InvalidDataException>(()=>LocalDungeonCompletionRewardRules.ValidateCombinedGrants(null,plan,
            actual.SetItem(0,actual[0] with {Slot=3})));
        return Task.CompletedTask;
    }
}
