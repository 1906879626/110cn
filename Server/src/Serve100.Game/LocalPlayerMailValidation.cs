using System.Collections.Immutable;

namespace Serve100.Game;

public static class LocalPlayerMailValidation
{
    public static void ValidatePlan(LocalAccountSnapshot account,LocalAssetsSnapshot before,LocalPlayerMailPlan plan)
    {
        var sender=account.Selected!;var recipient=account.Characters.SingleOrDefault(c=>c.Id==plan.Recipient.Id);
        if(recipient is null || recipient.Id==sender.Id || plan.Sender.Id!=sender.Id || plan.Sender.Revision!=sender.Revision
            || plan.Request.Mode!=0 || plan.Request.SpecialRecipient!=0 || string.IsNullOrWhiteSpace(plan.Request.Recipient)
            || LocalEntryRules.NameKey(plan.Request.Recipient)!=LocalEntryRules.NameKey(recipient.Name)
            || plan.Recipient.Revision!=recipient.Revision || plan.MailId<=0 || plan.Operation==Guid.Empty
            || plan.Assets.Owner!=before.Owner || plan.Assets.Epoch!=before.Epoch || plan.Assets.CharacterId!=before.CharacterId)
            throw new InvalidDataException("Player mail changes participant or operation identity");
        if(!SameCharacterExceptProfile(sender,plan.Sender) || !SameCharacterExceptProfile(recipient,plan.Recipient)
            || !LocalItemRules.SameProfile(plan.Sender.Gameplay with {MailSendQuota=sender.Gameplay.MailSendQuota},sender.Gameplay)
            || !LocalItemRules.SameProfile(plan.Recipient.Gameplay with {Mailbox=recipient.Gameplay.Mailbox},recipient.Gameplay))
            throw new InvalidDataException("Player mail changes unrelated participant facts");
        var mail=plan.Recipient.Gameplay.Mailbox.Mails.SingleOrDefault(m=>m.MailId==plan.MailId);
        var restored=plan.Recipient.Gameplay.Mailbox with {Mails=plan.Recipient.Gameplay.Mailbox.Mails.Where(m=>m.MailId!=plan.MailId).ToImmutableArray()};
        if(mail is null || !LocalItemRules.SameProfile(recipient.Gameplay with {Mailbox=restored},recipient.Gameplay)
            || plan.Recipient.Gameplay.Mailbox.Mails.Length!=recipient.Gameplay.Mailbox.Mails.Length+1
            || mail.Deleted || mail.Read || mail.Saved || mail.GoldClaimed || mail.Attachments.Any(a=>a.Claimed)
            || mail.DeliveryKey!="player:"+plan.Operation.ToString("N") || mail.Sender!=sender.Name
            || mail.MailId!=LocalMailboxRules.StableId($"mail:{recipient.Id}:{mail.DeliveryKey}") || mail.Title!=string.Empty
            || mail.Fingerprint!=LocalPlayerMailRules.Fingerprint(sender.Id,recipient.Id,plan.Request,mail.Attachments)
            || mail.Created!=plan.PlannedAt || mail.Gold!=plan.Request.Gold || mail.Body!=plan.Request.Body
            || plan.Fee!=LocalPlayerMailRules.Fee(mail.Gold,mail.Attachments.Length))
            throw new InvalidDataException("Player mail is not one complete append with frozen postage");
        if(mail.Attachments.Any(a=>LocalFixedExpirationPolicy.IsExpired(a.Asset,DateTimeOffset.UtcNow.ToUnixTimeSeconds())))
            throw new InvalidDataException("Player mail attachment expired before the shared commit");
        var expectedQuota=LocalPlayerMailRules.NextQuota(sender,plan.PlannedAt,mail.Gold);
        if(expectedQuota is null || plan.Sender.Gameplay.MailSendQuota!=expectedQuota)
            throw new InvalidDataException("Player mail daily quota differs from its complete debit");
        // Gold and the exact source stacks below are the only permitted debits.
        var expected=before with {Gold=before.Gold-(long)mail.Gold-plan.Fee,
            Items=plan.Assets.Items,Weapons=plan.Assets.Weapons,LastMove=null};
        if(plan.Assets.Revision!=before.Revision||plan.Assets.LastMove is not null||!LocalItemRules.SameAssets(expected,plan.Assets))
            throw new InvalidDataException("Player mail changes unrelated wallets, capacities or receipts");
        var originals=LocalItemRules.All(before);var future=LocalItemRules.All(plan.Assets);var sources=new HashSet<Guid>();
        if(plan.Request.Attachments.IsDefault||plan.Request.Attachments.Length!=mail.Attachments.Length)
            throw new InvalidDataException("Player mail attachment list differs from the original request");
        for(int index=0;index<mail.Attachments.Length;index++)
        {
            var attachment=mail.Attachments[index];
            var escrow=attachment.Asset;
            var input=plan.Request.Attachments[index];
            if(attachment.ClaimId!=LocalMailboxRules.StableId($"mail:{recipient.Id}:{mail.DeliveryKey}:attachment:{index}")
                ||input is null||input.SourceLocation(true)!=escrow.Location||input.Slot!=escrow.Slot
                ||input.TemplateId!=escrow.Template.TemplateId||input.Count!=escrow.Count)
                throw new InvalidDataException("Player mail attachment differs from its requested source or quantity");
            if(escrow.Location is not (0 or LocalWeiyangAssetRules.OddInventory or LocalWeiyangAssetRules.CompassInventory))
                throw new InvalidDataException("Player mail escrow is not a complete original bag source");
            var old=originals.SingleOrDefault(a=>a.Location==escrow.Location && a.Slot==escrow.Slot);
            if(old is null || !sources.Add(old.InstanceId) || escrow.Count==0 || escrow.Count>old.Count
                || (old.Location==0 && !LocalItemQuickSlots.OpenInventory(old,before)) || !Frozen(old,escrow))
                throw new InvalidDataException("Player mail escrow is not a complete original bag source");
            var remains=future.SingleOrDefault(a=>a.InstanceId==old.InstanceId);
            if(escrow.Count==old.Count ? remains is not null || escrow.InstanceId!=old.InstanceId
                : remains is null || escrow.InstanceId!=Guid.Empty || !LocalItemRules.Same(remains,old with {Count=old.Count-escrow.Count}))
                throw new InvalidDataException("Player mail must preserve a full source UID or allocate one split UID");
        }
        if(future.Any(a=>!originals.Any(o=>o.InstanceId==a.InstanceId))
            || originals.Where(a=>!sources.Contains(a.InstanceId)).Any(a=>!future.Any(b=>LocalItemRules.Same(a,b))))
            throw new InvalidDataException("Player mail changed an asset outside its exact attachment sources");
        LocalMailboxRules.Validate(plan.Recipient.Gameplay.Mailbox);
    }
    public static void ValidatePrepared(LocalAccountSnapshot beforeAccount,LocalAssetsSnapshot before,LocalPlayerMailPlan plan,
        LocalAccountSnapshot account,LocalAssetsSnapshot assets)
    {
        ValidatePlan(beforeAccount,before,plan);
        if(!LocalAssetsRules.MatchesMaterialization(before,plan.Assets,assets))
            throw new InvalidDataException("Prepared player mail inventory, wallets or revisions differ from plan");
        var actualRecipient=account.Characters.SingleOrDefault(c=>c.Id==plan.Recipient.Id)
            ??throw new InvalidDataException("Prepared player mail omitted its recipient");
        var actualSender=account.Selected??throw new InvalidDataException("Prepared player mail omitted its sender");
        if(actualRecipient.Revision!=checked(plan.Recipient.Revision+1) || actualSender.Revision!=checked(before.Revision+1))
            throw new InvalidDataException("Prepared player mail did not advance both participant revisions");
        var priorIds=beforeAccount.Characters.SelectMany(c=>c.Gameplay.ReservedAssets()).Concat(LocalItemRules.All(before)).Select(a=>a.InstanceId).ToHashSet();
        var actualMail=actualRecipient.Gameplay.Mailbox.Mails.Single(m=>m.MailId==plan.MailId);
        var plannedMail=plan.Recipient.Gameplay.Mailbox.Mails.Single(m=>m.MailId==plan.MailId);
        foreach(var attachment in plannedMail.Attachments)
        {
            var committed=actualMail.Attachments.SingleOrDefault(a=>a.ClaimId==attachment.ClaimId);
            if(committed is null || committed.Asset.InstanceId==Guid.Empty || attachment.Asset.InstanceId==Guid.Empty && priorIds.Contains(committed.Asset.InstanceId)
                || attachment.Asset.InstanceId!=Guid.Empty && attachment.Asset.InstanceId!=committed.Asset.InstanceId
                || !LocalItemRules.Same(attachment.Asset with {InstanceId=committed.Asset.InstanceId},committed.Asset))
                throw new InvalidDataException("Prepared player mail escrow lost its complete frozen core or UID");
        }
        var normalizedMailbox=actualRecipient.Gameplay.Mailbox with {Mails=actualRecipient.Gameplay.Mailbox.Mails.Select(m=>m.MailId!=plan.MailId?m:
            m with {Attachments=m.Attachments.Select(a=>a with {Asset=a.Asset with {InstanceId=plannedMail.Attachments.Single(p=>p.ClaimId==a.ClaimId).Asset.InstanceId}}).ToImmutableArray()}).ToImmutableArray()};
        var expected=LocalAssetsRules.ProposedGameplayAccount(beforeAccount,before,plan.Sender,assets);
        expected=expected with {Characters=expected.Characters.Select(c=>c.Id==plan.Recipient.Id?plan.Recipient with {Revision=actualRecipient.Revision}:c).ToImmutableArray()};
        var normalized=account with {Characters=account.Characters.Select(c=>c.Id==plan.Recipient.Id?c with {Gameplay=c.Gameplay with {Mailbox=normalizedMailbox}}:c).ToImmutableArray()};
        if(!LocalAssetsRules.SameAccountFacts(expected,normalized))throw new InvalidDataException("Prepared player mail changed unrelated account or roster facts");
        LocalAssetsRules.Validate(assets,account);LocalMailboxRules.Validate(actualRecipient.Gameplay.Mailbox);
    }
    private static bool SameCharacterExceptProfile(LocalCharacter before,LocalCharacter after)
        =>LocalAssetsRules.SameAccountFacts(new("local",Guid.Empty,0,LocalEntryPhase.Exited,[before],null),
            new("local",Guid.Empty,0,LocalEntryPhase.Exited,[after with {Gameplay=before.Gameplay}],null));
    private static bool Frozen(LocalItemAsset a,LocalItemAsset b)
    {
        var normalizedRawA=LocalInventorySortRules.WithoutBagSortLock(a);
        if(a.Location!=b.Location || a.Slot!=b.Slot
            || !(LocalItemRules.Bytes(a.Raw119,b.Raw119) || LocalItemRules.Bytes(normalizedRawA.Raw119,b.Raw119))
            || !LocalItemRules.Bytes(a.Detail,b.Detail))
            return false;
        if(a.Template==b.Template && a.Attributes==b.Attributes)return true;
        // 110CN 跨账号邮寄有限交易物品/可交易司南时，托管实例会推进 1 次 TradeState.Completed。
        var normalized=a.Attributes.TradeState is null && b.Template.TradePolicy is {} policy
            && (a.Template==b.Template || a.Template.TradePolicy is null && (a.Template with {TradePolicy=policy})==b.Template)
            ?a with {Template=b.Template,Attributes=a.Attributes with {TradeState=LocalItemTradeRules.NewState(b.Template)}}
            :a;
        try
        {
            var advanced=LocalItemTradeRules.AdvanceTransfer(normalized);
            return advanced.Template==b.Template && advanced.Attributes==b.Attributes;
        }
        catch(InvalidDataException){return false;}
    }
}
