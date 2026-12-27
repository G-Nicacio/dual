using Dualidade.Domain;

namespace Dualidade.Rules;

// Leituras puras da cibernética: o que está instalado, o que funciona agora, quanto custa e quanto soma.
// Capacidade de integração é espaço para instalar; carga operacional é o que as ativações gastam. Uma nunca paga pela outra, e nenhuma é Energy.
public static class CyberneticsRules
{
    public const string Mastery = "operating-systems";
    public const string ModifierPrefix = "cyber:";
    private static readonly decimal[] RarityScale = [1, 1.05m, 1.10m, 1.20m, 1.35m];
    private static readonly decimal[] PriceScale = [1, 2, 5, 15, 50];
    private static readonly decimal[] MasteryReduction = [0, .05m, .10m, .15m, .20m, .20m];

    // Valor já somado ao que a Integração amplia, com o teto ampliado junto.
    public readonly record struct Reading(CyberProperty Property, decimal Value, decimal? Cap, string Source, AttributeKind? Attribute);

    // ---- Catálogo

    public static string? ValidateCatalog(CyberCatalog? catalog)
    {
        if (catalog is null) return "cyber_catalog_invalid";
        var models = catalog.Models ?? []; var defects = catalog.Defects ?? []; var hacks = catalog.Quickhacks ?? [];
        if (models.Length + defects.Length + hacks.Length is 0 or > 5000 || models.Any(m => !Valid(m)) || defects.Any(d => !Valid(d)) || hacks.Any(h => !Valid(h))) return "cyber_catalog_invalid";
        if (models.DistinctBy(m => (m.Id, m.Version)).Count() != models.Length || defects.DistinctBy(d => (d.Id, d.Version)).Count() != defects.Length
            || hacks.DistinctBy(h => (h.Id, h.Version)).Count() != hacks.Length) return "cyber_catalog_duplicate";
        foreach (var a in models.Select(m => m.Activation).Where(a => a?.QuickhackId is not null))
        {
            var known = hacks.Count(h => h.Id == a!.QuickhackId && (a.QuickhackVersion is null || h.Version == a.QuickhackVersion));
            if (known != 1) return known == 0 ? "cyber_catalog_reference_unknown" : "cyber_catalog_reference_ambiguous";
        }
        return null;
    }
    private static bool Text(string? value, int maximum = 1000, bool required = true) => AssetCatalogRules.Text(value, maximum, required);
    private static bool Valid(CyberModel? m) => m is not null && Text(m.Id, 100) && Text(m.Version, 100) && Text(m.Name, 100) && Text(m.Source) && Text(m.Description, 10000, false)
        && Enum.IsDefined(m.Kind) && Enum.IsDefined(m.Purpose) && m.Rarities is { Length: > 0 and <= 5 } && m.Rarities.All(r => r is >= 0 and <= 4) && m.Rarities.Distinct().Count() == m.Rarities.Length
        && m.Integration is > 0 and <= 10000 && m.BasePrice is >= 0 and <= 1_000_000_000 && m.MaximumIntegrity is > 0 and <= 1_000_000 && m.Charge is >= 0 and <= 10000
        && (m.Kind == CyberKind.OperatingSystem) == m.Architecture is not null && (m.Architecture is not { } a || Enum.IsDefined(a))
        && (m.Kind == CyberKind.OperatingSystem ? m.Charge > 0 && m.Weapon is null && m.Unarmed is null && m.Occupies is null : m.Charge == 0 && m.Slots is null && !m.Mind && !m.AmbientControl)
        && (m.Occupies ?? []).All(o => Text(o, 100)) && (m.Regions ?? []).All(r => Text(r, 100))
        && (m.Items ?? []).All(i => i is not null && Text(i.ModelId, 100) && Text(i.Version, 100) && m.Rarities.Contains(i.Rarity)) && (m.Items ?? []).DistinctBy(i => (i.ModelId, i.Version)).Count() == (m.Items ?? []).Length
        && (m.Slots is not { } s || s is { Rare: >= 0 and <= 50, Epic: >= 0 and <= 50, Legendary: >= 0 and <= 50 })
        && (m.Perks is not { } perks || perks.Length is > 0 and <= 5 && perks.All(p => p is not null && Text(p.Id, 100) && Text(p.Version, 100)) && perks.DistinctBy(p => p.Id).Count() == perks.Length)
        && (m.Libraries is not { } l || m.Slots is not null && l.Length is > 0 and <= 100 && l.All(Valid) && l.DistinctBy(x => x.Manufacturer).Count() == l.Length)
        && Valid(m.Properties) && (m.Activation is not { } act || Valid(act, m.Properties)) && (m.Weapon is not { } w || Valid(w)) && (m.Unarmed is not { } u || m.Weapon is null && ItemMechanicsRules.Valid(u))
        && (m.Activation is not null || !m.Properties.Any(p => p.Phase != CyberPhase.Passive));
    private static bool Valid(QuickhackLibrary? l) => l is not null && (l.Manufacturer is null || Text(l.Manufacturer, 200)) && (l.Weights is not null || l.Guaranteed is not null)
        && (l.Weights ?? []).All(w => w is not null && Text(w.Id, 100) && w.Weight is >= 0 and <= 1000) && (l.Weights ?? []).DistinctBy(w => w.Id).Count() == (l.Weights ?? []).Length
        && (l.Guaranteed ?? []).All(id => Text(id, 100)) && (l.Guaranteed ?? []).Distinct().Count() == (l.Guaranteed ?? []).Length;
    private static bool Valid(CyberActivation a, CyberProperty[] properties) => Enum.IsDefined(a.Cost) && a.Charge is >= 0 and <= 10000 && a.Maintenance is >= 0 and <= 10000
        && a.Rounds is >= 0 and <= 100 && a.Cooldown is >= 0 and <= 100 && (a.Rounds > 0 || a.Maintenance == 0) && a.Radius is null or > 0 and <= 10000
        && (a.QuickhackVersion is null || a.QuickhackId is not null && Text(a.QuickhackVersion, 100))
        && (a.Choices is not { } c || c.Length is > 0 and <= 6 && c.All(Enum.IsDefined) && c.Distinct().Count() == c.Length)
        // Atributo em branco só faz sentido quando quem ativa escolhe qual.
        && properties.All(p => p.Kind is not (CyberPropertyKind.AttributeFraction or CyberPropertyKind.EffectiveAttributeFraction) || p.Attribute is not null || a.Choices is not null && p.Phase == CyberPhase.Active);
    private static bool Valid(CyberWeapon w) => Text(w.Family, 100) && w.Dice is { Length: 1 } && w.Dice.All(d => d is not null && d.Count is > 0 and <= 100 && d.Sides is > 0 and <= 1000)
        && w.Attributes is { Length: > 0 } && w.Attributes.All(Enum.IsDefined) && w.ReachMetres is > 0 and <= 10000 && (w.Form is not { } f || Enum.IsDefined(f)) && Enum.IsDefined(w.Type)
        && (w.AmmunitionType is null || Text(w.AmmunitionType, 100));
    private static bool Valid(CyberDefect? d) => d is not null && Text(d.Id, 100) && Text(d.Version, 100) && Text(d.Name, 100) && Text(d.Source) && Text(d.Description, 10000, false)
        && (d.Architecture is not { } a || Enum.IsDefined(a)) && Valid(d.Properties) && d.Properties.Length > 0;
    internal static bool Valid(CyberProperty[]? properties) => properties is { Length: <= 50 } && properties.All(Valid);
    private static bool Valid(CyberProperty? p) => p is not null && Enum.IsDefined(p.Kind) && Enum.IsDefined(p.Phase) && p.Value is >= -1000 and <= 1000 && p.Cap is null or > 0
        && (p.Attribute is not { } a || Enum.IsDefined(a)) && (p.Form is not { } f || Enum.IsDefined(f)) && (p.SkillId is null || Text(p.SkillId, 100)) && Text(p.Text ?? "", 1000, p.Kind == CyberPropertyKind.Narrative)
        && p.Kind switch
        {
            CyberPropertyKind.AttributeFraction or CyberPropertyKind.EffectiveAttributeFraction => p.Value > -1,
            CyberPropertyKind.PhysicalReduction or CyberPropertyKind.AimedRelief or CyberPropertyKind.ForcedMovementReduction or CyberPropertyKind.HealFraction
                or CyberPropertyKind.DefensiveImplantWear or CyberPropertyKind.ImplantUseWear or CyberPropertyKind.Overheat => p.Value is > 0 and <= 1,
            CyberPropertyKind.SkillBonus => p.SkillId is not null,
            CyberPropertyKind.MovementMultiplier or CyberPropertyKind.IntegrationMultiplier or CyberPropertyKind.LeapMultiplier => p.Value is > 0 and <= 20,
            CyberPropertyKind.SystemCost or CyberPropertyKind.ImplantCost or CyberPropertyKind.QuickhackCost or CyberPropertyKind.IntegrationCost or CyberPropertyKind.MovementFraction => p.Value > -1,
            CyberPropertyKind.MainActions or CyberPropertyKind.BonusActions or CyberPropertyKind.MovementActions or CyberPropertyKind.Reactions or CyberPropertyKind.CriticalMargin => decimal.Truncate(p.Value) == p.Value && p.Value is >= -10 and <= 10,
            _ => true
        };
    private static bool Valid(QuickhackModel? h) => h is not null && Text(h.Id, 100) && Text(h.Version, 100) && Text(h.Name, 100) && Text(h.Source) && Text(h.Description, 10000, false) && Text(h.Category, 100, false)
        && h.Tier is >= 2 and <= 4 && h.Charge is >= 0 and <= 10000 && Enum.IsDefined(h.Cost) && h.Cost is not (CyberCost.Strike or CyberCost.Movement) && h.Cooldown is >= 0 and <= 100
        && h.Steps is { Length: > 0 and <= 10 } && h.Steps.All(s => s is not null && Enum.IsDefined(s.Kind) && s.Rounds is >= 0 and <= 100 && s.Value is >= 0 and <= 1000
            && (s.Kind is QuickhackStepKind.Impose or QuickhackStepKind.Fortify) == s.Property is not null && (s.Property is null || Valid(s.Property) && s.Rounds > 0)
            && (s.Kind is not (QuickhackStepKind.DrainCharge or QuickhackStepKind.WearImplant or QuickhackStepKind.WearSystem or QuickhackStepKind.HostDamage) || s.Value is > 0 and <= 1)
            && (s.Kind is not (QuickhackStepKind.DisableImplant or QuickhackStepKind.DisableSystem or QuickhackStepKind.Incapacitate) || s.Rounds > 0));

    // Revisão publicada não muda. Repetir a mesma é aceito; a mesma versão com outro conteúdo, não.
    public static Result<CyberCatalog> Merge(CyberCatalog current, CyberCatalog incoming)
    {
        if (ValidateCatalog(incoming) is { } error) return Result<CyberCatalog>.Fail(error);
        static string Json<T>(T value) => System.Text.Json.JsonSerializer.Serialize(value);
        static T[]? Join<T>(T[]? old, T[]? next, Func<T, (string, string)> key)
        {
            var all = (old ?? []).ToList();
            foreach (var item in next ?? [])
                if (all.FirstOrDefault(x => key(x) == key(item)) is { } same) { if (Json(same) != Json(item)) return null; }
                else all.Add(item);
            return all.ToArray();
        }
        // A operação de uma ativação fica presa à revisão do próprio pacote: importar uma revisão nova depois não muda a peça já publicada.
        var stamped = (incoming.Models ?? []).Select(m => m.Activation is { QuickhackId: { } id, QuickhackVersion: null } a
            ? m with { Activation = a with { QuickhackVersion = incoming.Quickhacks!.Single(h => h.Id == id).Version } } : m).ToArray();
        var models = Join(current.Models, stamped, m => (m.Id, m.Version)); var defects = Join(current.Defects, incoming.Defects, d => (d.Id, d.Version));
        var hacks = Join(current.Quickhacks, incoming.Quickhacks, h => (h.Id, h.Version));
        return models is null || defects is null || hacks is null ? Result<CyberCatalog>.Fail("cyber_revision_immutable") : Result<CyberCatalog>.Success(new(models, defects, hacks));
    }

    // ---- Leitura do que está instalado

    public static CyberBody? Body(CampaignState state, Guid character) => (state.Cybernetics?.Bodies ?? []).FirstOrDefault(b => b.CharacterId == character);
    public static CyberModel Model(CampaignState state, CyberUnit unit) => state.Cybernetics!.Catalog.Models!.First(m => m.Id == unit.ModelId && m.Version == unit.ModelVersion);
    private static CyberDefect Defect(CampaignState state, CyberDefectInstance d) => state.Cybernetics!.Catalog.Defects!.First(x => x.Id == d.DefectId && x.Version == d.DefectVersion);
    public static CyberUnit[] Units(CyberBody body) => [body.System, .. body.Implants ?? []];
    public static decimal Scale(int rarity) => RarityScale[rarity];
    public static decimal Price(CyberModel model, int rarity) => decimal.Round(model.BasePrice * PriceScale[rarity], 0, MidpointRounding.AwayFromZero);
    public static Encounter? Fight(CampaignState state, Guid character) => (state.Encounters ?? []).FirstOrDefault(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == character));
    public static bool Now(CyberEffect effect, Encounter? e) => e is not null && effect.EncounterId == e.Id && effect.FromRound <= e.Round && effect.ThroughRound >= e.Round;

    // Demônio e Deusa puros e quem usa técnica inata não têm onde instalar. Origem que a fonte não fechou depende do mestre dizer sim.
    public static string? Eligibility(SheetState sheet, bool approved)
    {
        if (sheet.RacialIdentity?.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess) return "cyber_origin_incompatible";
        if (sheet.ManagedAccess?.Innate ?? sheet.Secrets.Access?.Innate ?? false) return "cyber_innate_active";
        return sheet.RacialIdentity?.Origin is RacialOrigin.Hybrid or RacialOrigin.Profane && !approved ? "cyber_origin_requires_gm" : null;
    }
    // A mesma pergunta depois da cirurgia: a ficha mudou, o corpo continua modificado, o sistema só deixa de responder.
    public static string? Blocked(CampaignState state, CyberBody body) => state.Characters.FirstOrDefault(c => c.Id == body.CharacterId)?.Sheet is { } sheet
        ? Eligibility(sheet, body.ApprovedOrigin is { } origin && origin == sheet.RacialIdentity?.Origin) : null;

    // Durante o Ressurgimento a tecnologia não responde. Destruído ou derrubado também não.
    public static bool SystemWorks(CampaignState state, CyberBody body, Encounter? e) => body.System.Integrity > 0 && Blocked(state, body) is null
        && state.Characters.FirstOrDefault(c => c.Id == body.CharacterId)?.Sheet?.Resurgence is not { RemainingIntegrity: > 0 }
        && !(body.Effects ?? []).Any(x => x.Property.Kind == CyberPropertyKind.SystemDisabled && Now(x, e));
    public static bool UnitWorks(CampaignState state, CyberBody body, CyberUnit unit, Encounter? e) => SystemWorks(state, body, e) && unit.Integrity > 0
        && !(body.Effects ?? []).Any(x => x.Property.Kind == CyberPropertyKind.ImplantDisabled && x.UnitId == unit.Id && Now(x, e));

    private static IEnumerable<(CyberProperty Property, string Source)> Raw(CampaignState state, CyberBody body, CyberUnit unit, Encounter? e, bool strike)
    {
        if (unit.Integrity <= 0) yield break;
        var works = UnitWorks(state, body, unit, e); var active = works && (strike || (body.Active ?? []).Any(a => a.UnitId == unit.Id && a.EncounterId == e?.Id));
        var model = Model(state, unit);
        foreach (var p in model.Properties)
            if (p.Phase == CyberPhase.Passive && (works || p.Structural) || p.Phase == CyberPhase.Active && active) yield return (p, model.Name);
        foreach (var defect in unit.Defects ?? [])
            foreach (var p in Defect(state, defect).Properties)
                if (p.Phase == CyberPhase.Passive && works || p.Phase == CyberPhase.Active && active) yield return (p, defect.Known ? Defect(state, defect).Name : Undiagnosed);
    }
    // Nome de tudo que vem de defeito ainda oculto. Vale também para a fonte escrita no golpe, que quem joga pode ler.
    public const string Undiagnosed = "Reação inesperada";
    public static bool Diagnosed(CyberBody body, CyberEffect x) => x.DefectId is null || Units(body).Any(u => u.Id == x.UnitId && (u.Defects ?? []).Any(d => d.DefectId == x.DefectId && d.Known));
    // Tudo que vale agora. A Integração amplia só benefício marcado como ampliável, uma vez, e nunca a si mesma.
    public static Reading[] Read(CampaignState state, CyberBody body, Encounter? e, string? strikeUnit = null)
    {
        var system = Raw(state, body, body.System, e, false).ToArray();
        decimal passive = 1 + system.Where(p => p.Property.Kind == CyberPropertyKind.AmplifyPassive).Sum(p => p.Property.Value), active = 1 + system.Where(p => p.Property.Kind == CyberPropertyKind.AmplifyActive).Sum(p => p.Property.Value);
        var result = system.Select(p => new Reading(p.Property, p.Property.Value, p.Property.Cap, p.Source, p.Property.Attribute ?? Chosen(body, body.System))).ToList();
        foreach (var unit in body.Implants ?? [])
            foreach (var (p, source) in Raw(state, body, unit, e, unit.Id == strikeUnit))
            {
                var factor = p.Amplifiable && p.Value > 0 ? p.Phase == CyberPhase.Active ? active : passive : 1;
                result.Add(new(p, p.Value * factor, p.Cap * factor, source, p.Attribute ?? Chosen(body, unit)));
            }
        result.AddRange((body.Effects ?? []).Where(x => Now(x, e)).Select(x => new Reading(x.Property, x.Property.Value, x.Property.Cap, Diagnosed(body, x) ? x.Name : Undiagnosed, x.Property.Attribute)));
        return result.ToArray();
    }
    private static AttributeKind? Chosen(CyberBody body, CyberUnit unit) => (body.Active ?? []).FirstOrDefault(a => a.UnitId == unit.Id)?.Attribute;
    // Bônus que diz em que situação vale só entra quando a mesa confirma que é ela.
    public static decimal Skill(CampaignState state, Guid character, string skill, bool described) => Body(state, character) is not { } body ? 0
        : Read(state, body, Fight(state, character)).Where(r => r.Property.Kind == CyberPropertyKind.SkillBonus && r.Property.SkillId == skill && (described || r.Property.Text is null)).Sum(r => r.Value);
    public static decimal Sum(Reading[] readings, CyberPropertyKind kind) => readings.Where(r => r.Property.Kind == kind).Sum(r => r.Value);
    // Fontes independentes multiplicam entre si: 20% e 30% de desconto deixam 56% do custo.
    public static decimal Product(Reading[] readings, CyberPropertyKind kind) => readings.Where(r => r.Property.Kind == kind).Aggregate(1m, (total, r) => total * (1 + r.Value));

    // ---- Capacidade e carga

    public static decimal IntegrityMaximum(CampaignState state, CyberUnit unit) => Model(state, unit).MaximumIntegrity * (1 << unit.Rarity);

    public static decimal IntegrationMaximum(CampaignState state, CyberUnit system, decimal? integrity = null)
    {
        // Propriedade do próprio modelo; implante nenhum aumenta o espaço que o instala.
        var model = Model(state, system); var own = model.Properties.Where(p => p.Phase == CyberPhase.Passive).ToArray();
        return model.Integration * Scale(system.Rarity) * (1 + own.Where(p => p.Kind == CyberPropertyKind.IntegrationFraction).Sum(p => p.Value))
            * own.Where(p => p.Kind == CyberPropertyKind.IntegrationMultiplier).Aggregate(1m, (total, p) => total * p.Value)
            * (1 + Defects(state, system).Where(p => p.Kind == CyberPropertyKind.IntegrationFraction).Sum(p => p.Value));
    }
    public static decimal Defects(CampaignState state, CyberUnit unit, CyberPropertyKind kind) => (unit.Defects ?? []).SelectMany(d => Defect(state, d).Properties).Where(p => p.Kind == kind).Sum(p => p.Value);
    private static IEnumerable<CyberProperty> Defects(CampaignState state, CyberUnit unit) => (unit.Defects ?? []).SelectMany(d => Defect(state, d).Properties).Where(p => p.Phase == CyberPhase.Passive);
    public static decimal IntegrationUsed(CampaignState state, CyberUnit system, IEnumerable<CyberUnit> implants) =>
        implants.Sum(i => Model(state, i).Integration) * (1 + Defects(state, system).Where(p => p.Kind == CyberPropertyKind.IntegrationCost).Sum(p => p.Value));
    public static decimal ChargeMaximum(CampaignState state, CyberBody body) => Model(state, body.System).Charge * Scale(body.System.Rarity)
        + (body.Implants ?? []).Where(i => i.Integrity > 0).SelectMany(i => Model(state, i).Properties).Where(p => p is { Kind: CyberPropertyKind.ChargeMaximum, Phase: CyberPhase.Passive }).Sum(p => p.Value);

    public static int Rank(SheetState sheet) => CombatMath.Mastery(sheet, Mastery);
    public static decimal Reduction(CampaignState state, SheetState sheet) => (state.Cybernetics?.Settings?.MasteryReduction ?? MasteryReduction)[Rank(sheet)];
    public static decimal Cost(CampaignState state, SheetState sheet, Reading[] readings, decimal charge, CyberPropertyKind? specific) =>
        charge * (1 - Reduction(state, sheet)) * Product(readings, CyberPropertyKind.SystemCost) * (specific is { } kind ? Product(readings, kind) : 1);
    public static decimal EnergyCost(CampaignState state, decimal charge) => Numbers.Ceil(charge * (state.Cybernetics?.Settings?.EnergyPerCharge ?? 100));

    // Paga inteiro de um lado só. Mestre troca carga por Energy, respeitando saldo e vazão, sem que isso devolva carga.
    public static Result<(SheetState Sheet, CyberBody Body)> Pay(CampaignState state, SheetState sheet, CyberBody body, decimal charge, bool energy)
    {
        if (!energy) return body.Charge >= charge ? Result<(SheetState, CyberBody)>.Success((sheet, body with { Charge = body.Charge - charge })) : Result<(SheetState, CyberBody)>.Fail("cyber_charge_short");
        if (Rank(sheet) < ConventionalMasteryRules.Master) return Result<(SheetState, CyberBody)>.Fail("cyber_energy_requires_master");
        var cost = EnergyCost(state, charge); var derived = EnergyRules.Derive(sheet);
        if (!derived.IsSuccess || sheet.CurrentEnergy is not { } balance) return Result<(SheetState, CyberBody)>.Fail("resources_not_initialized");
        if (cost > derived.Value!.Limit) return Result<(SheetState, CyberBody)>.Fail("energy_limit_exceeded");
        return cost > balance ? Result<(SheetState, CyberBody)>.Fail("insufficient_energy") : Result<(SheetState, CyberBody)>.Success((sheet with { CurrentEnergy = balance - cost }, body));
    }

    // ---- Estado derivado

    public static CampaignState Store(CampaignState state, CyberBody body) => state with
    {
        Cybernetics = state.Cybernetics! with { Bodies = [.. (state.Cybernetics.Bodies ?? []).Select(b => b.CharacterId == body.CharacterId ? body : b)] }
    };
    // Encerra uma ativação: a recarga conta rodadas inteiras depois da última usada, e os defeitos cobram a conta.
    public static CyberBody End(CampaignState state, CyberBody body, CyberActive active, Encounter e, int lastRound, bool full)
    {
        var unit = Units(body).First(u => u.Id == active.UnitId); var model = Model(state, unit);
        body = body with
        {
            Active = (body.Active ?? []).Where(a => a.UnitId != active.UnitId).ToArray(),
            Cooldowns = Cool(body, unit.Id, e, lastRound + (model.Activation?.Cooldown ?? 0) + 1)
        };
        var after = model.Properties.Select(p => (Property: p, model.Name, Defect: (string?)null)).Concat((unit.Defects ?? []).SelectMany(d => Defect(state, d).Properties.Select(p => (Property: p, Defect(state, d).Name, Defect: (string?)d.DefectId))))
            .Where(p => p.Property.Phase == CyberPhase.AfterEnd || full && p.Property.Phase == CyberPhase.AfterFull)
            .Select((p, i) => new CyberEffect($"after:{unit.Id}:{e.Round}:{i}", p.Name, e.Id, e.Round, lastRound + 1, p.Property, unit.Id, DefectId: p.Defect)).ToArray();
        return after.Length == 0 ? body : body with { Effects = [.. body.Effects ?? [], .. after] };
    }
    public static CyberCooldown[] Cool(CyberBody body, string id, Encounter e, int ready) => [.. (body.Cooldowns ?? []).Where(c => c.Id != id), new(id, e.Id, ready)];
    public static int? Waiting(CyberBody body, string id, Encounter? e) => (body.Cooldowns ?? []).FirstOrDefault(c => c.Id == id && c.EncounterId == e?.Id && c.ReadyRound > e?.Round)?.ReadyRound;

    // Atributos somados pela cibernética vivem na ficha como modificadores próprios, refeitos a cada leitura. A base nunca é tocada.
    public static SheetState Attributes(CampaignState state, CyberBody? body, SheetState sheet, Encounter? e)
    {
        var plain = sheet with { Modifiers = sheet.Modifiers.Where(m => !m.Id.StartsWith(ModifierPrefix, StringComparison.Ordinal)).ToArray() };
        var changed = plain.Modifiers.Length != sheet.Modifiers.Length;
        if (body is null) return changed ? plain : sheet;
        var readings = Read(state, body, e).Where(r => r.Property.Kind is CyberPropertyKind.AttributeFraction or CyberPropertyKind.EffectiveAttributeFraction && r.Attribute is not null).ToArray();
        if (readings.Length == 0) return changed ? plain : sheet;
        if (SheetRules.Derive(plain) is not { IsSuccess: true, Value: { } derived }) return sheet;
        var added = new List<AttributeModifier>();
        foreach (var group in readings.GroupBy(r => r.Attribute!.Value).OrderBy(g => g.Key))
        {
            var attribute = derived.Single(a => a.Kind == group.Key);
            static decimal Take(decimal amount, Reading r) => r.Cap is { } cap ? Math.Min(amount * r.Value, cap) : amount * r.Value;
            var onBase = group.Where(r => r.Property.Kind == CyberPropertyKind.AttributeFraction).Sum(r => Take(attribute.Base, r));
            var onTop = group.Where(r => r.Property.Kind == CyberPropertyKind.EffectiveAttributeFraction).Sum(r => Take(attribute.Effective + onBase, r));
            var total = Math.Max(decimal.Truncate(onBase + onTop), 1 - attribute.Effective);
            if (total != 0) added.Add(new(ModifierPrefix + group.Key, group.Key, ModifierLayer.Temporary, ModifierOperation.Add, total));
        }
        var next = plain with { Modifiers = [.. plain.Modifiers, .. added] };
        return next.Modifiers.SequenceEqual(sheet.Modifiers) ? sheet : next;
    }

    // Fim de comando: apaga o que era de combate encerrado, derruba o que perdeu sustentação e recupera carga com o tempo da mesa.
    public static CampaignState Settle(CampaignState before, CampaignState state)
    {
        if (state.Cybernetics is not { Bodies: { Length: > 0 } bodies })
            return state.Characters.Any(c => c.Sheet?.Modifiers.Any(m => m.Id.StartsWith(ModifierPrefix, StringComparison.Ordinal)) == true)
                ? state with { Characters = state.Characters.Select(c => c.Sheet is null ? c : c with { Sheet = Attributes(state, null, c.Sheet, null) }).ToList() } : state;
        var elapsed = (state.Timeline?.Seconds ?? 0) - (before.Timeline?.Seconds ?? 0); var next = new List<CyberBody>();
        foreach (var old in bodies)
        {
            if (state.Characters.FirstOrDefault(c => c.Id == old.CharacterId)?.Sheet is not { } sheet) continue;
            var e = Fight(state, old.CharacterId); var body = Clean(state, old, sheet, e);
            var maximum = ChargeMaximum(state, body); var gain = elapsed > 0 && e is null && Fight(before, body.CharacterId) is null ? elapsed / 60 * (state.Cybernetics.Settings?.RecoveryPerMinute ?? .10m) : 0;
            // Sem sistema funcionando não há quem administre a recarga. A mente usa a mesma taxa, na carga dela.
            if (SystemWorks(state, body, e)) body = body with { Charge = body.Charge + Math.Max(0, Math.Min(maximum - body.Charge, maximum * gain)) };
            body = body with { Charge = Math.Min(body.Charge, maximum) };
            if (gain > 0 && body.Mind is { Integrity: > 0 } mind && SystemWorks(state, body, e)) body = body with { Mind = mind with { Charge = Math.Min(mind.MaximumCharge, mind.Charge + mind.MaximumCharge * gain) } };
            next.Add(body);
        }
        state = state with { Cybernetics = state.Cybernetics with { Bodies = next.ToArray() } };
        return state with
        {
            Characters = state.Characters.Select(c => c.Sheet is null || Attributes(state, Body(state, c.Id), c.Sheet, Fight(state, c.Id)) is var sheet && ReferenceEquals(sheet, c.Sheet) ? c : c with { Sheet = sheet }).ToList()
        };
    }
    public static CyberBody Clean(CampaignState state, CyberBody body, SheetState sheet, Encounter? e)
    {
        if (e is null) return body.Active is null && body.Cooldowns is null && body.Effects is null ? body : body with { Active = null, Cooldowns = null, Effects = null };
        // Efeito vencido fica uma rodada a mais: é o que impede repetir a mesma derrubada sem respiro.
        body = body with
        {
            Active = (body.Active ?? []).Where(a => a.EncounterId == e.Id).ToArray() is { Length: > 0 } running ? running : null,
            Cooldowns = (body.Cooldowns ?? []).Where(c => c.EncounterId == e.Id && c.ReadyRound > e.Round).ToArray() is { Length: > 0 } cooldowns ? cooldowns : null,
            Effects = (body.Effects ?? []).Where(x => x.EncounterId == e.Id && x.ThroughRound >= e.Round - 1).ToArray() is { Length: > 0 } effects ? effects : null
        };
        foreach (var active in body.Active ?? [])
            if (!CombatValidation.Living(sheet) || !UnitWorks(state, body, Units(body).First(u => u.Id == active.UnitId), e)) body = End(state, body, active, e, e.Round, false);
        return body.Active is { Length: 0 } ? body with { Active = null } : body;
    }
}
