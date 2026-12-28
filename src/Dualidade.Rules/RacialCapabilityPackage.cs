using Dualidade.Domain;

namespace Dualidade.Rules;

// Added e Ready são capacidades que o personagem conhece: as registradas agora e as que já estavam prontas. Missing é o que ainda pede uma definição do mestre.
public sealed record RacialCapabilityPreparation(CampaignState State, RacialAbility[] Added, RacialAbility[] Ready, RacialAbility[] Missing);

// D09-099 e D09-114: revisão e preços das capacidades raciais, com os números já decididos (docs/l09-inventario.md, D04/ADR0016 e L06).
// Registra só o que a pessoa já conhece. Não ensina, não dá Energy, não abre a forma de Ascensão e não muda preço que o mestre já escreveu.
public static class RacialCapabilityPackage
{
    public const string Version = "f09-1";
    private const string Source = "F09: custos e ações de docs/l09-inventario.md";

    public static string Id(RacialAbility ability) => ability switch
    {
        RacialAbility.Flight => "racial-voo",
        RacialAbility.Zbrojownia => "racial-zbrojownia",
        RacialAbility.Instinct => "racial-instinto",
        _ => RacialKnowledgeRules.Mastery(ability)!
    };

    // Instinto já entra nas contas pela natureza e não tem o que ativar. A Klatka precisa da altura, da forma e da espessura aprovadas pelo mestre.
    public static bool Automatic(RacialAbility ability) => ability is not (RacialAbility.Instinct or RacialAbility.Klatka);

    private static (RacialCapabilityKind Kind, string Action, decimal Cost)? Arsenal(RacialAbility ability) => ability switch
    {
        RacialAbility.Flight => (RacialCapabilityKind.Flight, "free", 0),
        RacialAbility.Doskonalosc => (RacialCapabilityKind.Doskonalosc, "movement", 1500),
        RacialAbility.Blutspur => (RacialCapabilityKind.Blutspur, "bonus", 300),
        RacialAbility.Cisza => (RacialCapabilityKind.Cisza, "bonus", 400),
        RacialAbility.Przeskok => (RacialCapabilityKind.Przeskok, "movement", 400),
        RacialAbility.Kotwica => (RacialCapabilityKind.Kotwica, "reaction", 250),
        RacialAbility.Zbrojownia => (RacialCapabilityKind.Zbrojownia, "main", 500),
        RacialAbility.Bastion => (RacialCapabilityKind.Bastion, "reaction", 800),
        RacialAbility.Hollenschrei => (RacialCapabilityKind.Hollenschrei, "reaction", 1500),
        // Pisos: o executor sobe o preço conforme o ataque refletido ou a estrutura tocada.
        RacialAbility.Odbicie => (RacialCapabilityKind.Odbicie, "reaction", 400),
        RacialAbility.Rozbicie => (RacialCapabilityKind.Rozbicie, "main", 300),
        _ => null
    };

    public static ManifestationDefinition Definition(RacialAbility ability)
    {
        var id = Id(ability);
        ManifestationDefinition Make(ManifestationActivation activation, ManifestationTargeting targeting, ManifestationDuration duration, StructuredEffect[] effects, string[] payment, string[] upkeep) =>
            new(id, Version, RacialKnowledgeRules.Name(ability), "Capacidade racial", "Executada pelo sistema conforme a maestria e a forma", ManifestationCategory.Racial, new(EntityKind.Character),
                new([], Eligible: true, Known: true, MasteryId: RacialKnowledgeRules.Mastery(ability)), activation, targeting, duration, effects, Source, Verified: true, ManualOnly: false,
                Visibility: AssetVisibility.Controller, EnergyPolicyIds: payment, MaintenancePolicyIds: upkeep);
        var bonus = new ManifestationActivation(ActivationKind.Active, "bonus");
        if (Arsenal(ability) is { } arsenal)
            return Make(new(arsenal.Action == "free" ? ActivationKind.Passive : ActivationKind.Active, arsenal.Action),
                new("self", Resolution: ResolutionKind.Automatic, Racial: new(arsenal.Kind, RequiredRegions: ability == RacialAbility.Flight ? ["wings"] : null,
                    AmmunitionReferenceCost: ability == RacialAbility.Zbrojownia ? 100 : null)),
                new(Unit: "manual"), [], arsenal.Cost > 0 ? [Payment(id)] : [], []);
        return ability switch
        {
            RacialAbility.Strahl => Make(new(ActivationKind.Active, "main"), new("single", StrahlRules.RangeMetres, Resolution: ResolutionKind.Attack, Attribute: AttributeKind.Will), new(Unit: "event"),
                [new(0, EffectOperation.Damage, "success", "Dano amaldiçoado do Strahl", StrahlRules.Damage, DamageKind: HealthParcelKind.Cursed)], [Payment(id)], []),
            RacialAbility.Regeneration => Make(bonus, new("self", Resolution: ResolutionKind.Automatic, Regeneration: true), new(Unit: "event"), [], [], []),
            RacialAbility.Hartowanie => Make(bonus, new("self", Resolution: ResolutionKind.Automatic, Hartowanie: true), new(Unit: "sustained"), [], [Payment(id)], [Upkeep(id)]),
            RacialAbility.Trwanie => Make(bonus, new("self", Resolution: ResolutionKind.Automatic, Trwanie: true), new(Unit: "globalRound", Tick: "end", Termination: "encounter"), [], [Payment(id)], [Upkeep(id)]),
            _ => throw new ArgumentOutOfRangeException(nameof(ability))
        };
    }

    public static EnergyPolicy[] Policies(RacialAbility ability)
    {
        var (id, name) = (Id(ability), RacialKnowledgeRules.Name(ability));
        EnergyPolicy Policy(string key, decimal cost, bool maintenance = false) => new(key, maintenance ? name + ", manutenção" : name, Version, EnergyCategory.Conventional, cost,
            KnownToController: true, Maintenance: maintenance, Source: Source, ManifestationId: id);
        return ability switch
        {
            RacialAbility.Strahl => [StrahlRules.ReferencePolicy with { Id = Payment(id), Version = Version, KnownToController = true, ManifestationId = id }],
            RacialAbility.Hartowanie => [Policy(Payment(id), HartowanieLifecycleRules.ActivationCost), Policy(Upkeep(id), HartowanieLifecycleRules.MaintenanceCost, true)],
            RacialAbility.Trwanie => [Policy(Payment(id), TrwanieCombatRules.ActivationCost), Policy(Upkeep(id), TrwanieCombatRules.MaintenanceCost, true)],
            _ => Arsenal(ability) is { Cost: > 0 } arsenal ? [Policy(Payment(id), arsenal.Cost)] : []
        };
    }

    private static string Payment(string id) => id + "-ativar";
    private static string Upkeep(string id) => id + "-manter";

    // A qual capacidade uma revisão da campanha responde, seja a do sistema, seja a que o mestre escreveu.
    public static RacialAbility? Of(ManifestationDefinition definition) => definition.Targeting switch
    {
        { Racial: { } spec } => Enum.GetValues<RacialAbility>().Cast<RacialAbility?>().FirstOrDefault(ability => ability == RacialAbility.Klatka ? spec.Kind == RacialCapabilityKind.Klatka
            : ability == RacialAbility.Instinct ? spec.Kind == RacialCapabilityKind.Instinct : Arsenal(ability!.Value)?.Kind == spec.Kind),
        { Regeneration: true } => RacialAbility.Regeneration,
        { Hartowanie: true } => RacialAbility.Hartowanie,
        { Trwanie: true } => RacialAbility.Trwanie,
        { StrahlSalvo: null, StrahlVariant: null, Resolution: ResolutionKind.Attack, Attribute: AttributeKind.Will } when definition is { Category: ManifestationCategory.Racial, Origin.EntityKind: EntityKind.Character }
            => RacialAbility.Strahl,
        _ => null
    };

    // As revisões que esta ficha pode levar para o perfil de combate: conhecidas, verificadas e com todos os preços registrados nela.
    public static (RacialAbility Ability, DefinitionPin Pin)[] Prepared(CampaignState state, SheetState sheet)
    {
        var owned = (sheet.Resources?.Policies ?? []).ToDictionary(policy => policy.Id, EnergyRules.Manifestation, StringComparer.Ordinal);
        return [.. (state.Assets?.Catalog?.Manifestations ?? []).Where(definition => definition is { Verified: true, Access: { Known: true, Eligible: true } })
            .Select(definition => (Definition: definition, Ability: Of(definition))).Where(item => item.Ability is { } ability && RacialKnowledgeRules.Knows(sheet, ability)
                && (item.Definition.EnergyPolicyIds ?? []).Concat(item.Definition.MaintenancePolicyIds ?? []).All(id => owned.GetValueOrDefault(id) == item.Definition.Id))
            .GroupBy(item => item.Ability!.Value).OrderBy(group => group.Key)
            // Mais de uma revisão pronta: vale a última que o mestre registrou.
            .Select(group => (group.Key, new DefinitionPin(group.Last().Definition.Id, group.Last().Definition.Version)))];
    }

    public static Result<RacialCapabilityPreparation> Prepare(CampaignState state, Guid commandId, Guid characterId, string reason, DateTimeOffset? now = null)
    {
        static Result<RacialCapabilityPreparation> Fail(string error) => Result<RacialCapabilityPreparation>.Fail(error);
        if (!AssetCatalogRules.Text(reason))
            return Fail("reason_required");
        var index = state.Characters.FindIndex(character => character.Id == characterId);
        if (index < 0)
            return Fail("not_found");
        if (state.Characters[index].Sheet is not { } sheet)
            return Fail("sheet_not_initialized");
        if (sheet.Resources is null)
            return Fail("resources_not_initialized");
        // Encontro aberto já fixou as revisões dele.
        if (!TableRules.SafeBoundary(state) || (state.Encounters ?? []).Any(encounter => !encounter.Ended && encounter.Participants.Any(p => p.Profile.CharacterId == characterId)))
            return Fail("racial_preparation_unavailable");
        var known = RacialKnowledgeRules.Known(sheet).Where(ability => ability != RacialAbility.Instinct).ToArray();
        RacialAbility[] ready = [.. Prepared(state, sheet).Select(item => item.Ability)];
        RacialAbility[] added = [.. known.Where(ability => Automatic(ability) && !ready.Contains(ability))];
        RacialAbility[] missing = [.. known.Where(ability => !Automatic(ability) && !ready.Contains(ability))];
        if (added.Length == 0)
            return Fail(known.Length == 0 ? "racial_preparation_nothing_known" : missing.Length > 0 ? "racial_preparation_needs_master" : "racial_preparation_ready");
        // Importar de novo a mesma revisão não muda nada; conteúdo diferente com o mesmo id e versão é recusado.
        var imported = AssetEngine.Apply(state, commandId, new(AssetAction.ImportCatalog, Reason: reason, Catalog: new(Manifestations: [.. added.Select(Definition)])), now);
        if (!imported.IsSuccess)
            return Fail(imported.Error!);
        // A trava de distribuição protege preço já registrado. Aqui nenhum muda: só entram os que faltam.
        EnergyPolicy[] policies = [.. sheet.Resources.Policies ?? [], .. added.SelectMany(Policies)];
        if (policies.Select(policy => policy.Id).Distinct(StringComparer.Ordinal).Count() != policies.Length)
            return Fail("energy_policy_revision_conflict");
        var recorded = EnergyPolicyRevisionRules.Configure(imported.Value!, characterId, sheet.Resources, policies);
        if (!recorded.IsSuccess)
            return Fail(recorded.Error!);
        var next = recorded.Value! with { Characters = [.. recorded.Value!.Characters] };
        next.Characters[index] = next.Characters[index] with
        {
            Sheet = sheet with { Resources = sheet.Resources with { Policies = policies, PolicyBindings = EnergyRules.BindPolicies(sheet.Resources, policies) } }
        };
        return EnergyRules.Validate(next.Characters[index].Sheet!) is { IsSuccess: false } invalid ? Fail(invalid.Error!)
            : Result<RacialCapabilityPreparation>.Success(new(next, added, ready, missing));
    }
}
