using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Cibernética sorteada para um candidato. Quality é quanto procurar pela melhor combinação achada, nunca licença para passar de raridade, preço ou capacidade.
public sealed record CandidateCyberRecipe([property: JsonRequired] int Quality, [property: JsonRequired] int MaximumRarity, [property: JsonRequired] int MaximumImplants,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberArchitecture[]? Architectures = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberPurpose[]? Purposes = null,
    // Teto de preço do conjunto, à parte do teto de equipamento e do dinheiro da ficha.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? MaximumPrice = null,
    // Peças lendárias no conjunto, contando o sistema. Ausente, uma: é o padrão da receita, que o mestre muda à vontade, e não um limite do sistema.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MaximumLegendary = null,
    // Chance por candidato, em porcentagem. Ausente, todos recebem.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Percent = null,
    // O sim do mestre para Híbrido e Profano, igual ao da cirurgia na ficha.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ApproveOrigin = false,
    // Sistema escolhido pelo mestre, com raridade fixa ou sorteada. Os outros limites da receita continuam valendo para ele.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CandidateCyberSystem? System = null);
public sealed record CandidateCyberSystem([property: JsonRequired] string ModelId, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Rarity = null);
public sealed record CandidateCyberPiece(Guid Installation, string ModelId, string Version, string Name, int Rarity, decimal Price);
public sealed record CandidateCyberHack(string Id, string Version, string Name);
public sealed record CandidateCyberPlan(CandidateCyberPiece System, CandidateCyberPiece[] Implants, decimal TotalPrice, decimal IntegrationUsed, decimal IntegrationMaximum,
    decimal Charge,
    // Operações já sorteadas, com a revisão. A confirmação instala exatamente estas, sem sortear outra vez.
    CandidateCyberHack[] Quickhacks,
    // Peças com efeito que a busca não sabe medir. Entram no sorteio, mas não contaram a favor nem contra.
    string[] NotEvaluated,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool MindPending = false);
// Problem diz por que este candidato ficou sem: o corpo dele não aceita, ou nada do catálogo cabe na receita.
public sealed record CandidateCyberOutcome([property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CandidateCyberPlan? Plan,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Problem = null);

// A cópia descartada em que a prévia instalou de verdade, para quem precisa ler o corpo pronto.
public sealed record CyberPreview(CampaignState State, CyberBody Body);

public static class CandidateCybernetics
{
    public const string Reason = "Geração: cibernética sorteada e confirmada pelo mestre";
    private const string Stream = "cybernetics-v1/";

    public static bool Valid(CandidateCyberRecipe? r) => r is null || r.Quality is >= 0 and <= 100 && r.MaximumRarity is >= 0 and <= 4 && r.MaximumImplants is >= 0 and <= 60
        && r.MaximumPrice is null or >= 0 && r.MaximumLegendary is null or >= 0 and <= 61 && (r.Percent is not { } percent || RareEvent.ValidPercent(percent))
        && (r.System is not { } s || AssetCatalogRules.Text(s.ModelId, 100) && s.Rarity is null or >= 0 and <= 4)
        && (r.Architectures is not { } a || a.Length > 0 && a.All(Enum.IsDefined) && a.Distinct().Count() == a.Length)
        && (r.Purposes is not { } p || p.Length > 0 && p.All(Enum.IsDefined) && p.Distinct().Count() == p.Length);

    // Nulo: a sorte não saiu para este candidato.
    public static CandidateCyberOutcome? Draw(CampaignState state, SheetState sheet, CandidateCyberRecipe recipe, GenerationSeed seed, ulong slot, bool innate = false)
    {
        if (recipe.Percent is { } percent && !RareEvent.Occurs(percent, seed, "starter", slot, Stream + "occurs")) return null;
        if (innate) return new(null, "cyber_innate_active");
        if (CyberneticsRules.Eligibility(sheet, recipe.ApproveOrigin) is { } refusal) return new(null, refusal);
        var random = seed.CreateStream("starter", slot, Stream + "loadout"); int Next(int count) => (int)(random.NextUInt64() % (ulong)count);
        var offers = (state.Cybernetics?.Catalog.Models ?? []).Where(m => m.Verified).GroupBy(m => m.Id).Select(g => g.Last()).Where(m => recipe.Purposes?.Contains(m.Purpose) ?? true)
            .OrderBy(m => m.Id, StringComparer.Ordinal).SelectMany(m => m.Rarities.Where(r => r <= recipe.MaximumRarity).Order().Select(r => new Offer(m, r, CyberneticsRules.Price(m, r)))).ToArray();
        var legendary = recipe.MaximumLegendary ?? 1;
        bool Pays(decimal total) => recipe.MaximumPrice is not { } ceiling || total <= ceiling;
        var systems = offers.Where(o => o.Model.Kind == CyberKind.OperatingSystem && Pays(o.Price) && (o.Rarity < 4 || legendary > 0) && (recipe.Architectures?.Contains(o.Model.Architecture!.Value) ?? true)
            && (recipe.System is not { } chosen || o.Model.Id == chosen.ModelId && (chosen.Rarity ?? o.Rarity) == o.Rarity)).ToArray();
        if (systems.Length == 0) return new(null, "generation_cyber_unavailable");
        // A arquitetura é da sorte ou do mestre: a busca compara conjuntos da mesma arquitetura, não decide que uma vale mais que a outra.
        var architectures = systems.Select(o => o.Model.Architecture!.Value).Distinct().Order().ToArray(); var architecture = architectures[Next(architectures.Length)];
        systems = systems.Where(o => o.Model.Architecture == architecture).ToArray(); var implants = offers.Where(o => o.Model.Kind == CyberKind.Implant).ToArray();
        // As raridades saem antes da busca e não mudam com ela: procurar melhor nunca vira peça mais rara. Vaga que não encontra peça da raridade dela fica vazia.
        int Rarity(Offer[] from, bool legend) { int[] known = [.. from.Select(o => o.Rarity).Where(r => r < 4 || legend).Distinct().Order()]; return known.Length == 0 ? -1 : known[Next(known.Length)]; }
        var core = Rarity(systems, true); systems = systems.Where(o => o.Rarity == core).ToArray(); var left = legendary - (core == 4 ? 1 : 0); var rarities = new List<int>();
        for (var i = 0; i < recipe.MaximumImplants; i++) { var rarity = Rarity(implants, left > 0); if (rarity == 4) left--; rarities.Add(rarity); }
        var attributes = SheetRules.Derive(sheet).Value!; (Offer System, Offer[] Parts)? best = null; var record = decimal.MinValue;
        for (var attempt = 0; attempt <= recipe.Quality; attempt++)
        {
            var system = systems[Next(systems.Length)]; var room = CyberneticsRules.IntegrationMaximum(state, new("draw", system.Model.Id, system.Model.Version, system.Rarity, 1));
            var total = system.Price; var parts = new List<Offer>(); var places = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rarity in rarities)
            {
                var fits = implants.Where(o => o.Rarity == rarity && o.Model.Integration <= room && Pays(total + o.Price) && parts.All(p => p.Model.Id != o.Model.Id) && !(o.Model.Occupies ?? []).Any(places.Contains)).ToArray();
                if (fits.Length == 0) continue;
                var part = fits[Next(fits.Length)]; parts.Add(part); room -= part.Model.Integration; total += part.Price; places.UnionWith(part.Model.Occupies ?? []);
            }
            var score = Score(system.Model, attributes) + parts.Sum(p => Score(p.Model, attributes));
            if (score > record) (best, record) = ((system, [.. parts.OrderBy(p => p.Model.Id, StringComparer.Ordinal)]), score);
        }
        return Plan(state, sheet, seed, slot, best!.Value.System, best.Value.Parts, recipe.ApproveOrigin);
    }
    private sealed record Offer(CyberModel Model, int Rarity, decimal Price);

    // A prévia instala de verdade numa cópia descartada: o que a tela mostra passou pelas mesmas recusas da cirurgia.
    private static CandidateCyberOutcome Plan(CampaignState state, SheetState sheet, GenerationSeed seed, ulong slot, Offer system, Offer[] parts, bool approved)
    {
        Guid Id(string piece) { Span<byte> bytes = stackalloc byte[16]; BitConverter.TryWriteBytes(bytes, seed.DeriveSubSeed("starter", slot, Stream + piece)); BitConverter.TryWriteBytes(bytes[8..], seed.DeriveSubSeed("starter", slot, Stream + piece + "/b")); return new(bytes); }
        CandidateCyberPiece Piece(Offer o) => new(Id(o.Model.Id), o.Model.Id, o.Model.Version, o.Model.Name, o.Rarity, o.Price);
        var plan = new CandidateCyberPlan(Piece(system), [.. parts.Select(Piece)], system.Price + parts.Sum(p => p.Price), 0, 0, 0, [],
            [.. parts.Prepend(system).Where(o => o.Model.Slots is not null || o.Model.Mind || o.Model.QuickhackActivation() || o.Model.Weapon is not null || o.Model.Properties.Any(p => !Measured(p.Kind))).Select(o => o.Model.Name)], system.Model.Mind);
        var installed = Preview(state, sheet, plan, approved); if (!installed.IsSuccess) return new(null, installed.Error);
        var body = installed.Value!.Body; state = installed.Value.State; var catalog = state.Cybernetics!.Catalog;
        return new(plan with
        {
            IntegrationUsed = CyberneticsRules.IntegrationUsed(state, body.System, body.Implants ?? []),
            IntegrationMaximum = CyberneticsRules.IntegrationMaximum(state, body.System),
            Charge = body.Charge,
            Quickhacks = [.. (body.System.Quickhacks ?? []).Select(pin => new CandidateCyberHack(pin.Id, pin.Version, catalog.Quickhacks!.First(h => h.Id == pin.Id && h.Version == pin.Version).Name))]
        });
    }
    public static Result<CyberPreview> Preview(CampaignState state, SheetState sheet, CandidateCyberPlan plan, bool approved)
    {
        var trial = Guid.NewGuid(); var installed = Install(state with { Characters = [.. state.Characters, new(trial, "Prévia", "", "", "", false, null, Sheet: sheet)] }, trial, plan, approved);
        return installed.IsSuccess ? Result<CyberPreview>.Success(new(installed.Value!, CyberneticsRules.Body(installed.Value!, trial)!)) : Result<CyberPreview>.Fail(installed.Error!);
    }
    private static bool QuickhackActivation(this CyberModel model) => model.Activation?.QuickhackId is not null;

    // Mesmos identificadores e mesmas operações da prévia. Se o acervo perdeu uma delas, a instalação é recusada em vez de trocar por outra. Quando o mestre mandou comprar, cada peça instalada é a que saiu do estoque.
    public static Result<CampaignState> Install(CampaignState state, Guid character, CandidateCyberPlan plan, bool approved = false, IReadOnlyDictionary<Guid, string>? purchased = null)
    {
        var next = CyberneticsEngine.Apply(state, plan.System.Installation, new(CyberAction.InstallSystem, Reason, character, ModelId: plan.System.ModelId, ModelVersion: plan.System.Version, Rarity: plan.System.Rarity, ApproveOrigin: approved, ItemId: purchased?.GetValueOrDefault(plan.System.Installation),
            Quickhacks: plan.Quickhacks.Length == 0 ? null : [.. plan.Quickhacks.Select(h => new DefinitionPin(h.Id, h.Version))]));
        foreach (var piece in plan.Implants)
        {
            if (!next.IsSuccess) return next;
            next = CyberneticsEngine.Apply(next.Value!, piece.Installation, new(CyberAction.InstallImplant, Reason, character, ModelId: piece.ModelId, ModelVersion: piece.Version, Rarity: piece.Rarity, ItemId: purchased?.GetValueOrDefault(piece.Installation)));
        }
        return next;
    }

    // ---- Medida da busca

    // Estimativa grosseira para comparar conjuntos, à parte do Índice de Poder: quanto cada efeito mexe em bater ou aguentar, pesado pelo tempo ligado.
    private static bool Measured(CyberPropertyKind kind) => kind is CyberPropertyKind.AttributeFraction or CyberPropertyKind.EffectiveAttributeFraction or CyberPropertyKind.Accuracy or CyberPropertyKind.CriticalMargin
        or CyberPropertyKind.GuaranteedCritical or CyberPropertyKind.CriticalDamage or CyberPropertyKind.PhysicalDamage or CyberPropertyKind.PhysicalReduction or CyberPropertyKind.SkillBonus or CyberPropertyKind.MovementFraction
        or CyberPropertyKind.MovementMultiplier or CyberPropertyKind.MainActions or CyberPropertyKind.BonusActions or CyberPropertyKind.MovementActions or CyberPropertyKind.Reactions or CyberPropertyKind.HealFraction;
    private static decimal Score(CyberModel model, AttributeDerived[] attributes)
    {
        var uptime = model.Activation is not { } a ? 1m : (decimal)Math.Max(1, a.Rounds) / (Math.Max(1, a.Rounds) + a.Cooldown);
        return model.Properties.Sum(p => (p.Phase == CyberPhase.Active ? uptime : p.Phase == CyberPhase.Passive ? 1 : 0) * p.Kind switch
        {
            CyberPropertyKind.AttributeFraction or CyberPropertyKind.EffectiveAttributeFraction => .05m * (p.Attribute is { } kind ? Gain(kind) : (model.Activation?.Choices ?? []).Select(Gain).DefaultIfEmpty().Max()),
            CyberPropertyKind.Accuracy => .05m * p.Value,
            CyberPropertyKind.CriticalMargin => .025m * p.Value,
            CyberPropertyKind.GuaranteedCritical => .4m,
            CyberPropertyKind.CriticalDamage => .075m * p.Value,
            CyberPropertyKind.PhysicalDamage => p.Value,
            CyberPropertyKind.PhysicalReduction => p.Value * (p.Form is null ? 1.5m : .5m),
            CyberPropertyKind.SkillBonus => .01m * p.Value,
            CyberPropertyKind.MovementFraction => .1m * p.Value,
            CyberPropertyKind.MovementMultiplier => .1m * (p.Value - 1),
            CyberPropertyKind.MainActions => p.Value,
            CyberPropertyKind.BonusActions => .3m * p.Value,
            CyberPropertyKind.MovementActions => .1m * p.Value,
            CyberPropertyKind.Reactions => .2m * p.Value,
            CyberPropertyKind.HealFraction => p.Value,
            _ => 0
        });
        decimal Gain(AttributeKind kind)
        {
            var current = attributes.First(x => x.Kind == kind).Base; var share = model.Properties.Where(p => p.Attribute == kind || p.Attribute is null && p.Kind == CyberPropertyKind.AttributeFraction).ToArray();
            var bonus = share.Sum(p => Math.Min(p.Cap ?? decimal.MaxValue, current * p.Value)) / Math.Max(1, share.Length);
            return Numbers.AttributeModifier(new(current + bonus)) - Numbers.AttributeModifier(new(current));
        }
    }
}
