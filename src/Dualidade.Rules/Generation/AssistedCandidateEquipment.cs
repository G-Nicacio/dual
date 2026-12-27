using System.Globalization;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Peso de cada modelo indicado, pela raridade dele. Não é cota nem garantia: só entra no sorteio.
// Os dois campos são obrigatórios no JSON: ausente é recusado, nunca lido como zero. Zero escrito é uma escolha.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EquipmentRarityWeight([property: JsonRequired] int Rarity, [property: JsonRequired] int Weight);
// Sem ModelId é a posição vazia. Chance zero: peso zero, ou a peça não cabe com o resto nas mãos ou na carga deste candidato.
public sealed record EquipmentChance(EquipmentPlacement Placement, string? ModelId, string? Version, double Chance);

// Quantas vezes a escolha inteligente pesou esta arma, nesta posição, para este candidato. Só aparece acima de 1.
public sealed record EquipmentAdvice(EquipmentPlacement Placement, string ModelId, string Version, int Factor);

// D09-094: chance por candidato, em porcentagem, de o sorteio usar uma das peças lendárias indicadas. Uma só, seja qual for o número de posições.
// MaximumPrice é o teto de preço do conjunto, quando o mestre digita um: sem preço conhecido, o conjunto não cabe nele.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LegendaryEquipmentRecipe([property: JsonRequired] decimal Percent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? MaximumPrice = null);
public enum LegendaryEquipmentProblem
{
    NotNominated, // Nenhuma peça lendária entre as alternativas de posição.
    Unavailable,  // Há peça indicada, mas nenhuma cabe nas mãos, na carga e nos pesos deste candidato.
    Price         // Caberia, mas passa do teto de preço digitado ou não tem preço conhecido.
}
// Só quando o evento saiu. Com Problem, o candidato segue com o sorteio comum, sem peça lendária.
public sealed record LegendaryEquipmentOutcome(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LegendaryEquipmentProblem? Problem = null);

// D09-162: o que saiu nesta posição para este candidato fica, e só o resto é sorteado de novo. Sem ModelId, a posição fica vazia.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EquipmentLock([property: JsonRequired] int Slot, [property: JsonRequired] EquipmentPlacement Placement,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Version = null);

// Explicitly nominated alternatives, not blanket automatic-generation authorization.
public static class AssistedCandidateEquipment
{
    public const int MaximumRarityWeight = 1_000_000;
    public const int LegendaryRarity = 4;
    public const string InvalidLock = "generation_equipment_lock_invalid";
    // A peça travada não cabe mais nas mãos ou na carga desta ficha. Recusar é melhor que trocar em silêncio o que o mestre segurou.
    public const string UnfitLock = "generation_equipment_lock_unfit";

    // Só trava o que está entre as alternativas indicadas, uma vez por posição e candidato. A mochila já é fixa.
    public static bool ValidLocks(EquipmentLock[] locks, ManualEquipmentChoice[] choices, IEnumerable<int> slots) => locks.Length is > 0 and <= 400
        && locks.All(item => item is not null && item.Placement != EquipmentPlacement.Carried && slots.Contains(item.Slot) && choices.Any(choice => choice?.Placement == item.Placement)
            && (item.ModelId is null ? item.Version is null : choices.Any(choice => choice.Placement == item.Placement && choice.ModelId == item.ModelId && choice.Version == item.Version)))
        && locks.Select(item => (item.Slot, item.Placement)).Distinct().Count() == locks.Length;

    // Alternativas e pesos conferidos sem ficha, para o conjunto reutilizável e para a preparação recusarem a mesma coisa.
    public static string? Error(CampaignState state, ManualEquipmentChoice[] choices, EquipmentRarityWeight[]? rarityWeights,
        LegendaryEquipmentRecipe? legendary = null)
    {
        if (legendary is not null && (!RareEvent.ValidPercent(legendary.Percent) || legendary.MaximumPrice is < 0))
            return "generation_legendary_invalid";
        if (choices is null || choices.Length is < 1 or > 12 || choices.Any(c => c is null)
            || ManualCandidateEquipment.Repeats(state, choices))
            return "generation_equipment_invalid_plan";
        foreach (var choice in choices.OrderBy(c => c.Placement).ThenBy(c => c.ModelId, StringComparer.Ordinal).ThenBy(c => c.Version, StringComparer.Ordinal))
            if (ManualCandidateEquipment.Check(state, [choice]) is { IsSuccess: false } invalid)
                return invalid.Error;
        if (rarityWeights is null)
            return null;
        if (rarityWeights.Length is < 1 or > 5 || rarityWeights.Any(w => w is null || w.Rarity is < 0 or > 4 || w.Weight is < 0 or > MaximumRarityWeight)
            || rarityWeights.Select(w => w.Rarity).Distinct().Count() != rarityWeights.Length)
            return "generation_equipment_rarity_weights_invalid";
        // Raridade sorteável sem peso digitado é recusada: nenhum valor é suposto por ela.
        return choices.Where(c => c.Placement != EquipmentPlacement.Carried).All(choice => rarityWeights.Any(w => w.Rarity
            == state.Assets!.Catalog!.Items!.Single(m => m.Id == choice.ModelId && m.Version == choice.Version).Rarity))
            ? null : "generation_equipment_rarity_weight_missing";
    }

    public static Result<ManualEquipmentPlan> Prepare(CampaignState state, SheetState sheet,
        ManualEquipmentChoice[] choices, GenerationSeed seed, ulong slot, EquipmentRarityWeight[]? rarityWeights = null,
        LegendaryEquipmentRecipe? legendary = null, EquipmentAdvice[]? advice = null, EquipmentLock[]? locks = null) =>
        Prepare(state, sheet, choices, seed, slot, rarityWeights, legendary, explained: rarityWeights is not null || advice is { Length: > 0 }, advice, locks);

    // Escolha inteligente (D09-084 e 085): entre as armas indicadas, pesa mais a que causa mais dano esperado nas mãos deste candidato, contra o espelho dele.
    // Armadura e escudo entram quando o mestre digita os números que o perfil de combate vai usar: pesa mais a peça que deixa passar menos do golpe do espelho,
    // com o corpo, as perícias e os talentos deste candidato e a melhor reação dele. Peça leve pode ganhar da pesada numa ficha ágil.
    public static EquipmentAdvice[] Advise(CampaignState state, SheetState sheet, ManualEquipmentChoice[] choices, OptimizationRecipe recipe,
        PassiveCombatBonuses talents = default)
    {
        if (!CandidateOptimization.Valid(recipe) || recipe.Quality == 0 || Error(state, choices, null) is not null)
            return [];
        var defense = CandidateOptimization.MirrorDefense(sheet);
        // A comparação é entre armas da mesma posição e da mesma raridade: ser melhor não torna uma peça rara mais comum (D09-094).
        return choices.Where(c => c.Placement is EquipmentPlacement.PrimaryHand or EquipmentPlacement.SecondaryHand ? recipe.Focus.Attack > 0
                : c.Placement is EquipmentPlacement.WornArmor or EquipmentPlacement.ShieldHand && recipe.Focus.Endurance > 0)
            .Select(c => (c.Placement, c.Profile, Model: state.Assets!.Catalog!.Items!.Single(m => m.Id == c.ModelId && m.Version == c.Version)))
            .GroupBy(option => (option.Placement, option.Model.Rarity)).SelectMany(peers =>
            {
                var pieces = peers.Select(option => (option.Placement, option.Model, Value: option.Placement is EquipmentPlacement.PrimaryHand or EquipmentPlacement.SecondaryHand
                    ? Damage(sheet, option.Placement, option.Model, defense, recipe.Attribute)
                    : option.Profile is not { } profile ? null : -CandidateOptimization.BlowShare(sheet, recipe, profile, talents)
                        // Só a armadura vestida reduz o dano pela fração do modelo, como no combate.
                        * (option.Placement == EquipmentPlacement.WornArmor ? 1 - ItemMechanicsRules.TypicalReduction(option.Model) : 1))).ToArray();
                // Peça sem conta não é peça ruim: com uma desconhecida, comparar as outras seria punir a que o gerador não sabe medir.
                if (pieces.Any(piece => piece.Value is null))
                    return [];
                var (least, most) = (pieces.Min(piece => piece.Value!.Value), pieces.Max(piece => piece.Value!.Value));
                return most == least ? [] : pieces.Select(piece => new EquipmentAdvice(piece.Placement, piece.Model.Id, piece.Model.Version,
                    (int)Numbers.RoundAway(1 + recipe.Quality * (ReviewedStarterTalents.MaximumSuggestion - 1) * (piece.Value!.Value - least) / (most - least))));
            }).Where(item => item.Factor >= 2).OrderBy(item => item.Placement).ThenBy(item => item.ModelId, StringComparer.Ordinal).ThenBy(item => item.Version, StringComparer.Ordinal).ToArray();
    }

    private static decimal? Damage(SheetState sheet, EquipmentPlacement placement, ItemModel model, int defense, AttributeKind? anchor)
    {
        var read = ScenarioReading.Read(sheet, [(placement, model)], default, new(new(defense))).Weapons!;
        var usable = read.Where(item => anchor is null || item.Attribute == anchor).ToArray();
        // Com atributo fixado pelo mestre, arma que não o aceita vale zero para esta construção.
        return usable.Length == 0 ? anchor is null ? null : 0 : usable.Any(item => item.Expected is null) ? null : usable.Max(item => item.Expected);
    }

    // O mesmo sorteio, com as chances mesmo quando o mestre não digitou pesos. Só para explicar: a ficha preparada não as traz.
    public static Result<EquipmentChance[]> Chances(CampaignState state, SheetState sheet, ManualEquipmentChoice[] choices, GenerationSeed seed, ulong slot,
        EquipmentRarityWeight[]? rarityWeights = null, LegendaryEquipmentRecipe? legendary = null, EquipmentAdvice[]? advice = null, EquipmentLock[]? locks = null)
    {
        var plan = Prepare(state, sheet, choices, seed, slot, rarityWeights, legendary, explained: true, advice, locks);
        return plan.IsSuccess ? Result<EquipmentChance[]>.Success(plan.Value!.Chances!) : Result<EquipmentChance[]>.Fail(plan.Error!);
    }

    private static Result<ManualEquipmentPlan> Prepare(CampaignState state, SheetState sheet,
        ManualEquipmentChoice[] choices, GenerationSeed seed, ulong slot, EquipmentRarityWeight[]? rarityWeights,
        LegendaryEquipmentRecipe? legendary, bool explained, EquipmentAdvice[]? advice, EquipmentLock[]? locks)
    {
        if (Error(state, choices, rarityWeights, legendary) is { } invalid)
            return Result<ManualEquipmentPlan>.Fail(invalid);
        var ordered = choices.OrderBy(c => c.Placement).ThenBy(c => c.ModelId, StringComparer.Ordinal)
            .ThenBy(c => c.Version, StringComparer.Ordinal).ToArray();
        var fixedItems = ordered.Where(c => c.Placement == EquipmentPlacement.Carried).ToArray();
        var baseline = ManualCandidateEquipment.Prepare(state, sheet, fixedItems);
        if (!baseline.IsSuccess)
            return baseline;
        var pins = ordered.Select(c => (c.ModelId, c.Version)).ToHashSet();
        var models = (state.Assets?.Catalog?.Items ?? []).Where(m => pins.Contains((m.Id, m.Version))).ToDictionary(m => (m.Id, m.Version));
        var groups = ordered.Where(c => c.Placement != EquipmentPlacement.Carried).GroupBy(c => c.Placement).ToArray();
        var plans = new List<(ManualEquipmentPlan Plan, double Weight)>();
        var selected = new List<ManualEquipmentChoice>(fixedItems);
        string? failure = null;
        var held = (locks ?? []).Where(item => item.Slot == (int)slot).ToDictionary(item => item.Placement);
        ItemModel Model(ManualEquipmentChoice choice) => models[(choice.ModelId, choice.Version)];
        int Rank(ManualEquipmentChoice choice) => Model(choice) is { Weapon: { } weapon } ? CombatMath.Mastery(sheet, weapon.Family)
            : Model(choice).Kind == ItemKind.Shield ? CombatMath.Mastery(sheet, "shields") : 0;
        int Typed(ManualEquipmentChoice choice) => rarityWeights!.Single(w => w.Rarity == Model(choice).Rarity).Weight;
        // A escolha inteligente só redistribui entre conjuntos que cabem e que têm, em cada posição, a mesma raridade ou a mesma mão vazia.
        // Feito depois de mãos, carga, conforto e evento lendário: a chance de cada raridade e de cada mão vazia continua exatamente a de antes.
        (ManualEquipmentPlan Plan, double Weight)[] Push((ManualEquipmentPlan Plan, double Weight)[] legal) => legal.GroupBy(entry =>
                string.Join('|', groups.Select(group => entry.Plan.Items.SingleOrDefault(item => item.Placement == group.Key) is { } item ? models[(item.ModelId, item.Version)].Rarity : -1)))
            .SelectMany(peers =>
            {
                var pushed = peers.Select(entry => (entry.Plan, entry.Weight, Value: advice!.Where(pin => entry.Plan.Items.Any(item => item.Placement == pin.Placement
                    && item.ModelId == pin.ModelId && item.Version == pin.Version)).Aggregate(entry.Weight, (value, pin) => value * pin.Factor))).ToArray();
                var (before, after) = (pushed.Sum(entry => entry.Weight), pushed.Sum(entry => entry.Value));
                return pushed.Select(entry => (entry.Plan, after == 0 ? entry.Weight : entry.Value * (before / after)));
            }).ToArray();
        void Visit(int depth, double weight)
        {
            if (depth == groups.Length)
            {
                var plan = ManualCandidateEquipment.Prepare(state, sheet, selected.ToArray());
                if (plan.IsSuccess)
                    plans.Add((plan.Value!, weight));
                else if (plan.Error is not ("equipment_load_limit" or "equipment_hands_occupied"))
                    failure = plan.Error;
                return;
            }
            // Empty positions are legitimate; a trained unarmed fighter need not carry a weapon.
            var group = groups[depth];
            var emptyWeight = group.Key == EquipmentPlacement.PrimaryHand ? 1 + CombatMath.Mastery(sheet, "martial-arts") : 1;
            // Travada, a posição tem um resultado só, com peso 1: nem peso zero digitado depois a tira do candidato.
            if (held.GetValueOrDefault(group.Key) is { } kept)
            {
                if (kept.ModelId is null)
                {
                    Visit(depth + 1, weight);
                    return;
                }
                selected.Add(group.Single(choice => choice.ModelId == kept.ModelId && choice.Version == kept.Version));
                Visit(depth + 1, weight);
                selected.RemoveAt(selected.Count - 1);
                return;
            }
            Visit(depth + 1, weight * emptyWeight);
            foreach (var choice in group)
            {
                // Com pesos digitados, eles ocupam o lugar da redução padrão por raridade. A afinidade com a maestria continua.
                var (rank, rarity) = (Rank(choice), 1.0 + Model(choice).Rarity);
                var affinity = rarityWeights is null ? weight * (1 + rank) / (rarity * rarity) : weight * (1 + rank) * Typed(choice);
                selected.Add(choice);
                Visit(depth + 1, affinity);
                selected.RemoveAt(selected.Count - 1);
            }
        }
        Visit(0, 1);
        if (failure is not null)
            return Result<ManualEquipmentPlan>.Fail(failure);
        LegendaryEquipmentOutcome? outcome = null;
        if (legendary is not null)
        {
            // Sem o evento, a lendária indicada fica fora do sorteio. Com ele, só entram conjuntos com exatamente uma.
            var counted = plans.Select(p => (Entry: p, Pieces: p.Plan.Items.Count(item => item.Placement != EquipmentPlacement.Carried
                && models[(item.ModelId, item.Version)].Rarity == LegendaryRarity))).ToArray();
            plans = counted.Where(p => p.Pieces == 0).Select(p => p.Entry).ToList();
            // A lendária travada já saiu no sorteio raro: o evento não é sorteado outra vez.
            if (held.Values.Any(item => item.ModelId is { } id && models[(id, item.Version!)].Rarity == LegendaryRarity) || RareEvent.Occurs(legendary.Percent, seed, "starter", slot, "legendary-equipment-v1/occurs"))
            {
                var fitting = counted.Where(p => p is { Pieces: 1, Entry.Weight: > 0 }).Select(p => p.Entry).ToList();
                var payable = fitting.Where(p => legendary.MaximumPrice is not { } ceiling || p.Plan.TotalPrice <= ceiling).ToList();
                outcome = payable.Count > 0 ? new(null, null) : new(null, null, fitting.Count > 0 ? LegendaryEquipmentProblem.Price
                    : groups.Any(group => group.Any(choice => models[(choice.ModelId, choice.Version)].Rarity == LegendaryRarity))
                        ? LegendaryEquipmentProblem.Unavailable : LegendaryEquipmentProblem.NotNominated);
                if (payable.Count > 0)
                    plans = payable;
            }
        }
        // Prefer comfortable load; mandatory carried items may already exceed that threshold.
        var comfortable = plans.Where(p => p.Plan.WeightKg <= p.Plan.ComfortableKg).ToArray();
        var pool = comfortable.Length > 0 ? comfortable : plans.ToArray();
        if (pool.Length == 0)
            return Result<ManualEquipmentPlan>.Fail(held.Count > 0 ? UnfitLock : "equipment_load_limit");
        if (advice is { Length: > 0 })
            pool = Push(pool);
        var distribution = new CategoricalDistribution(pool.Select((p, i) => new WeightedCategory(i.ToString(CultureInfo.InvariantCulture), p.Weight)));
        var index = int.Parse(distribution.Sample(seed.CreateStream("starter", slot, "assisted-equipment-v1")), CultureInfo.InvariantCulture);
        var drawn = pool[index].Plan;
        if (outcome is not null)
        {
            var piece = outcome.Problem is not null ? null : drawn.Items.Single(item => item.Placement != EquipmentPlacement.Carried
                && models[(item.ModelId, item.Version)].Rarity == LegendaryRarity);
            drawn = drawn with { Legendary = outcome with { ModelId = piece?.ModelId, Version = piece?.Version } };
        }
        if (advice is { Length: > 0 })
            drawn = drawn with { Advice = advice };
        if (!explained)
            return Result<ManualEquipmentPlan>.Success(drawn);
        var total = pool.Sum(p => p.Weight);
        double Chance(EquipmentPlacement placement, ManualEquipmentChoice? choice) => pool.Where(p => choice is null
            ? p.Plan.Items.All(item => item.Placement != placement)
            : p.Plan.Items.Any(item => item.Placement == placement && item.ModelId == choice.ModelId && item.Version == choice.Version)).Sum(p => p.Weight) / total;
        return Result<ManualEquipmentPlan>.Success(drawn with
        {
            Chances = groups.SelectMany(group => group.Select(choice => new EquipmentChance(group.Key, choice.ModelId, choice.Version, Chance(group.Key, choice)))
                .Append(new(group.Key, null, null, Chance(group.Key, null)))).ToArray()
        });
    }
}
