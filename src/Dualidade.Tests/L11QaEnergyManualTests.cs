using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed partial class L11QaCatalogTests
{
    [PostgresFact]
    public async Task EnergyManualImportAuthorizationAcquisitionRevocationAndPaymentUsePublicCommands()
    {
        await using var f = await Create();
        var player = await f.Player();
        var observer = await f.Player();
        var definitions = ReviewedEnergyFlow.Definitions();
        var ordinary = Talent() with { Cost = 1 };
        await f.Execute(Import(ordinary));
        TalentDefinition[] incoming = [ordinary, .. definitions];
        var import = new CampaignCommand(Guid.NewGuid(), (await f.Read()).Revision, CampaignAction.ImportTalents,
            TalentCatalog: incoming, Reason: "Manual energy fixture");
        var before = JsonSerializer.Serialize(await f.Read());
        var preview = await f.Service.PreviewCatalogImport(f.Id, f.Gm, import);
        Assert.True(preview.IsSuccess, preview.Error);
        var report = preview.Value!;
        Assert.True(report.CanImport);
        var energyRows = report.Records.Where(r => r.Version == ReviewedEnergyFlow.Version).ToArray();
        Assert.Equal(4, energyRows.Length);
        Assert.All(energyRows, row =>
        {
            Assert.Equal("executor_authorization_required", row.Executor);
            Assert.Equal(CatalogGateState.Blocked, row.Gates[CatalogGate.AutomaticGeneration]);
        });
        Assert.Equal(before, JsonSerializer.Serialize(await f.Read()));
        Assert.Equal("forbidden", (await f.Service.Execute(f.Id, player, import)).Error);
        var altered = import with
        {
            CommandId = Guid.NewGuid(),
            TalentCatalog = incoming.Select(d => d.Id == "EN08" ? d with { Description = "altered" } : d).ToArray()
        };
        Assert.Equal("invalid_catalog", (await f.Service.Execute(f.Id, f.Gm, altered)).Error);
        await f.AssertNoReceipt(altered.CommandId);
        Assert.Equal(before, JsonSerializer.Serialize(await f.Read()));
        await f.Execute(import);
        var imported = await f.Read();
        Assert.Equal(5, imported.TalentCatalog!.Length);
        Assert.Empty(imported.TalentExecutorAuthorizations!);
        Assert.All(definitions, d => Assert.False(TalentExecutorRules.Authorized(imported, d)));
        var character = (await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.CreateCharacter, Name: "Manual energy"))).CreatedId!.Value;
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character, SheetChange: new(SheetAction.Initialize)));
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character,
            SheetChange: new(SheetAction.Configure, Secrets: new(EnergyStock: 100000), Reason: "Fixture")));
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.ChangeSheet, TargetId: character,
            SheetChange: new(SheetAction.SetResourceSnapshot, CurrentHp: 70, CurrentEnergy: 4000, Reason: "Fixture")));
        var policy = new EnergyPolicy("energy-manual", "Fixture", "1", EnergyCategory.Conventional, 1250, true, Source: "Fixture");
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.Resources, TargetId: character,
            ResourceChange: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 4, Policies: [policy]), Reason: "Fixture")));
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.Resources, TargetId: character,
            ResourceChange: new(ResourceAction.SetBalance, Balance: 4000, Reason: "Fixture")));
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.AssignCharacter, TargetId: character, UserId: player.Id));
        await f.Execute(new(Guid.NewGuid(), 0, CampaignAction.GrantVisibility, TargetId: character, UserId: observer.Id));
        SheetState Sheet(CampaignState s) => s.Characters.Single(c => c.Id == character).Sheet!;
        CampaignCommand Acquire(string id, long revision) => new(Guid.NewGuid(), revision, CampaignAction.ChangeSheet,
            TargetId: character, SheetChange: new(SheetAction.AcquireTalent, TalentId: id));
        CampaignCommand Authorization(string id, bool grant, long revision) => new(Guid.NewGuid(), revision,
            grant ? CampaignAction.AuthorizeTalentExecutor : CampaignAction.RevokeTalentExecutor,
            TalentPin: new(id, ReviewedEnergyFlow.Version), Reason: "Fixture manual authority");
        var initial = await f.Read();
        var original = EnergyRules.Derive(initial, Sheet(initial)).Value!;
        Assert.Equal(1000, original.Limit);
        var blocked = Acquire("EN06", initial.Revision);
        Assert.Equal("talent_executor_authorization_required", (await f.Service.PreviewSheet(f.Id, f.Gm, blocked)).Error);
        Assert.Equal("talent_executor_authorization_required", (await f.Service.Execute(f.Id, f.Gm, blocked)).Error);
        await f.AssertNoReceipt(blocked.CommandId);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Id, player, Authorization("EN06", true, initial.Revision))).Error);
        Assert.Equal(JsonSerializer.Serialize(initial), JsonSerializer.Serialize(await f.Read()));
        foreach (var definition in definitions)
            await f.Execute(Authorization(definition.Id, true, 0));
        var approved = await f.Read();
        Assert.Empty(Sheet(approved).Talents);
        Assert.Equal(original, EnergyRules.Derive(approved, Sheet(approved)).Value);
        Assert.All(approved.TalentExecutorAuthorizations!, a => Assert.Equal(f.Gm.Id, a.ActorId));
        var missingParent = Acquire("EN09", approved.Revision);
        Assert.Equal("talent_unavailable", (await f.Service.Execute(f.Id, f.Gm, missingParent)).Error);
        await f.AssertNoReceipt(missingParent.CommandId);
        var root = Acquire("EN06", approved.Characters.Single(c => c.Id == character).Revision);
        var rootPreview = await f.Service.PreviewSheet(f.Id, player, root);
        Assert.True(rootPreview.IsSuccess, rootPreview.Error);
        Assert.Equal(1100, rootPreview.Value!.Resources!.Limit);
        Assert.Equal(JsonSerializer.Serialize(approved), JsonSerializer.Serialize(await f.Read()));
        Assert.True((await f.Service.Execute(f.Id, player, root)).IsSuccess);
        foreach (var id in new[] { "EN07", "EN08", "EN09" })
            await f.Execute(Acquire(id, 0));
        var acquired = await f.Read();
        Assert.Equal(4, SheetRules.Spent(Sheet(acquired)).Talents);
        Assert.Equal(original with { Limit = 1350 }, EnergyRules.Derive(acquired, Sheet(acquired)).Value);
        Assert.Equal(4000, Sheet(acquired).CurrentEnergy);
        Assert.Equal(Sheet(initial).CurrentHp, Sheet(acquired).CurrentHp);
        var playerView = AccessPolicy.Project(acquired, player.Id)!.Characters.Single().Sheet!;
        var playerResources = playerView.Resources!;
        Assert.Equal(1350, playerResources.Limit);
        Assert.Null(playerResources.Private);
        Assert.Equal(3, Assert.Single(playerView.ContextualTalentBonuses!).Bonus);
        Assert.Null(AccessPolicy.Project(acquired, observer.Id)!.Characters.Single().Sheet);
        var overflow = Acquire(ordinary.Id, acquired.Revision);
        Assert.Equal("budget_exceeded", (await f.Service.Execute(f.Id, f.Gm, overflow)).Error);
        await f.AssertNoReceipt(overflow.CommandId);
        var revoke = Authorization("EN06", false, acquired.Revision);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Id, player, revoke)).Error);
        var replays = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => f.Service.Execute(f.Id, f.Gm, revoke)));
        Assert.All(replays, r => Assert.True(r.IsSuccess, r.Error));
        var revoked = await f.Read();
        Assert.Equal(acquired.Revision + 1, revoked.Revision);
        Assert.Equal(acquired.Audit.Count + 1, revoked.Audit.Count);
        Assert.Equal(JsonSerializer.Serialize(Sheet(acquired)), JsonSerializer.Serialize(Sheet(revoked)));
        Assert.Equal(original, EnergyRules.Derive(revoked, Sheet(revoked)).Value);
        Assert.Null(AccessPolicy.Project(revoked, player.Id)!.Characters.Single().Sheet!.ContextualTalentBonuses);
        CampaignCommand Pay(long revision) => new(Guid.NewGuid(), revision, CampaignAction.Resources, TargetId: character,
            ResourceChange: new(ResourceAction.Pay, PolicyIds: [policy.Id], Reason: "Fixture"));
        var deniedPay = Pay(revoked.Revision);
        Assert.Equal("energy_limit_exceeded", (await f.Service.Execute(f.Id, f.Gm, deniedPay)).Error);
        await f.AssertNoReceipt(deniedPay.CommandId);
        Assert.Equal(JsonSerializer.Serialize(revoked), JsonSerializer.Serialize(await f.Read()));
        await f.Execute(Authorization("EN06", true, 0));
        var restored = await f.Read();
        Assert.Equal(original with { Limit = 1350 }, EnergyRules.Derive(restored, Sheet(restored)).Value);
        Assert.Equal(3, ReviewedEnergyFlow.ResistanceBonus(restored, Sheet(restored), ReviewedCheckContext.EnergyInterferenceResistance));
        await f.Execute(Pay(0));
        var paid = await f.Read();
        Assert.Equal(2750, Sheet(paid).CurrentEnergy);
        Assert.Equal(Sheet(acquired).Talents, Sheet(paid).Talents);
        Assert.Equal(SheetRules.Cap(Sheet(initial)), SheetRules.Cap(Sheet(paid)));
    }
}
