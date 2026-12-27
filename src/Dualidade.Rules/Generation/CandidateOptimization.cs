using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum OptimizationMeasure { Attack, Endurance, EnergyReserve, EnergyLimit, Movement, Initiative, Skills, Coherence, MasteryBenefits }
public enum OptimizationStatus
{
    Improved,       // A busca parou porque nenhuma troca que ela conhece melhora mais o conjunto.
    NothingBetter,  // O ponto de partida já era o melhor que ela sabe encontrar, ou não havia o que mover.
    OperationLimit  // Parou no limite de contas do esforço escolhido; pode haver algo melhor adiante.
}
// Quanto cada área importa, de 0 a 10. Tudo zero não descreve objetivo nenhum e é recusado.
public sealed record OptimizationFocus(int Attack = 1, int Endurance = 1, int Energy = 1, int Mobility = 1, int Skills = 1);
// Quality é quanto do ganho encontrado vale, de 0 a 1; Careful é só esforço de busca. Âncoras nulas deixam a busca escolher.
public sealed record OptimizationRecipe(decimal Quality, decimal Coherence, bool Careful, OptimizationFocus Focus,
    AttributeKind? Attribute = null, string? Mastery = null, decimal Variability = 0,
    // O papel do arquétipo. Presente, a busca também conta o que Expert e Mestre acrescentam; ausente, tudo é medido como nas receitas antigas.
    SpecializationRole? Role = null,
    // Piso de Controle que a ficha não pode perder, como o de quem já viveu o Primeiro Eco.
    decimal MinimumControl = 0);
// Before e After são o valor do próprio personagem; Mirror é o do oponente de referência. Todos na unidade da medida.
public sealed record OptimizationEffect(OptimizationMeasure Measure, decimal Before, decimal After, decimal Mirror);
public sealed record OptimizationOutcome(OptimizationStatus Status, int Operations, AttributeKind Attribute,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mastery, OptimizationEffect[] Effects);
// Leitura contra uma referência fixa. Index é 100 vezes valor sobre referência; sem referência positiva, não há índice.
public sealed record PowerReference(int Level, decimal Potential, decimal EnergyStock);
public sealed record PowerDimension(OptimizationMeasure Measure, decimal Value, decimal Reference,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Index);
// O que o corpo modificado muda sem ninguém ligar nada: a ficha com os atributos do implante, perícias, defesa e deslocamento.
internal sealed record PowerCybernetics(SheetState Sheet, IReadOnlyDictionary<string, int> Skills, int Defense, decimal Movement);
public sealed record PowerReading(AttributeKind Attribute, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mastery, PowerDimension[] Dimensions);
// O que a referência traz para uma luta, sem equipamento.
public sealed record ReferenceOpponent(int Level, decimal Potential, decimal Hp, decimal Attack, decimal Passive, decimal Dodge, decimal Block, decimal Parry);
public sealed record OptimizationBound(int Minimum, int Maximum, decimal Weight = 1);
public sealed record OptimizedAllocation(IReadOnlyDictionary<AttributeKind, int> Attributes, IReadOnlyDictionary<string, int> Skills,
    IReadOnlyDictionary<string, int> Masteries, OptimizationOutcome Outcome);

// D09-034, 042 a 045, 051, 054, 056, 131, 133 a 135 e 140. Só muda onde os pontos já concedidos são gastos: nunca cria ponto,
// talento, item ou exceção, e nunca sai dos limites. A referência é um espelho: ficha do mesmo nível e Potencial, sem naturais
// especiais, com os mesmos orçamentos divididos por igual. Assim nenhum número de oponente precisa ser inventado.
// Não simula combate, não garante o melhor possível e não dá nota ao personagem: a utilidade só ordena trocas do mesmo candidato.
public static class CandidateOptimization
{
    public const string Version = "candidate-optimization-v1";
    public const int QuickOperations = 2_000;
    public const int CarefulOperations = 6_000;
    // Trocas consideradas por categoria em cada passo: as melhores entradas com as saídas que menos custam.
    private const int Shortlist = 4;
    private const int PackageMoves = 8;

    private static readonly EvaluationReference Reference = new("mirror", Version, "same-level-even-budgets", EvaluationHorizon.Immediate);
    private static readonly OptimizationMeasure[] Measures = Enum.GetValues<OptimizationMeasure>();

    private sealed record Plan(int[] Attributes, int[] Skills, int[] Masteries);
    private readonly record struct Move(int Category, int From, int To, int Amount);
    private sealed record Reading(decimal[] Values, AttributeKind Attribute, int Mastery, decimal Control = 0);
    private sealed record Point(Plan Plan, Reading Reading, decimal Utility);

    // Attributes traz os pontos investidos, não o valor final. Bounds de atributo também são em pontos investidos.
    public static Result<OptimizedAllocation> Improve(CandidateMasteries candidate, IReadOnlyDictionary<AttributeKind, OptimizationBound> attributes,
        IReadOnlyDictionary<string, OptimizationBound> skills, IReadOnlyDictionary<string, OptimizationBound> masteries,
        OptimizationRecipe recipe, GenerationSeed seed, string recipeId, ulong slot)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return Improve(candidate.Project(), attributes, skills, masteries, recipe, seed, recipeId, slot);
    }

    // D09-171: a mesma busca sobre uma ficha que já existe, contando os talentos que ela tem.
    public static Result<OptimizedAllocation> Improve(SheetState projected, IReadOnlyDictionary<AttributeKind, OptimizationBound> attributes,
        IReadOnlyDictionary<string, OptimizationBound> skills, IReadOnlyDictionary<string, OptimizationBound> masteries,
        OptimizationRecipe recipe, GenerationSeed seed, string recipeId, ulong slot, PassiveCombatBonuses talents = default,
        // Quanto vale cada posto de quem não é arma nem escudo, na escala de MasteryBenefits. Sem isto, a busca não o enxerga.
        IReadOnlyDictionary<string, decimal>? rankWorth = null)
    {
        ArgumentNullException.ThrowIfNull(projected);
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(masteries);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(seed);
        var skillIds = projected.Skills.Select(skill => skill.Id).ToArray();
        // A ficha só lista família treinada; as outras entram com rank zero, para também poderem receber.
        var groups = masteries.Keys.Order(StringComparer.Ordinal).ToArray();
        var sheet = projected with { Masteries = groups.Select(id => projected.Masteries.SingleOrDefault(entry => entry.GroupId == id) ?? new(id, 0, 0)).ToArray() };
        if (!Valid(recipe) || recipe.Mastery is { } anchor && !groups.Contains(anchor, StringComparer.Ordinal))
            return Fail("invalid_candidate_optimization");
        var bounds = new[]
        {
            sheet.Attributes.Select(entry => attributes.GetValueOrDefault(entry.Kind)).ToArray(),
            skillIds.Select(id => skills.GetValueOrDefault(id)).ToArray(),
            groups.Select(id => masteries.GetValueOrDefault(id)).ToArray()
        };
        var start = new Plan(sheet.Attributes.Select(entry => entry.InvestedPoints).ToArray(),
            sheet.Skills.Select(skill => skill.Points).ToArray(), sheet.Masteries.Select(mastery => mastery.Rank).ToArray());
        if (bounds.Any(category => category.Any(bound => bound is null || bound.Minimum < 0 || bound.Minimum > bound.Maximum || bound.Weight < 0))
            || projected.Masteries.Any(entry => !masteries.ContainsKey(entry.GroupId))
            || new[] { start.Attributes, start.Skills, start.Masteries }.Where((amounts, category) =>
                amounts.Where((amount, index) => amount < bounds[category][index]!.Minimum || amount > bounds[category][index]!.Maximum).Any()).Any())
            return Fail("candidate_optimization_start_outside_bounds");

        try
        {
            return Result<OptimizedAllocation>.Success(new Search(sheet, start, bounds!, recipe, seed.CreateStream(recipeId, slot, Version), bonuses: talents, worth: rankWorth is null ? null : [.. groups.Select(id => rankWorth.GetValueOrDefault(id))]).Run());
        }
        catch (OverflowException)
        {
            return Fail("numeric_overflow");
        }
    }

    // D09-129, 169 e 170: as mesmas medidas da busca contra uma referência que não depende do candidato. Dimensões separadas, sem nota somada.
    public static Result<PowerReading> Read(CandidateMasteries candidate, PowerReference reference)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (!Valid(reference))
            return Result<PowerReading>.Fail("invalid_power_reference");
        try
        {
            var sheet = candidate.Project();
            return Result<PowerReading>.Success(new Search(sheet, ReferenceSheet(reference), new(0, 0, false, new())).Compare());
        }
        catch (OverflowException)
        {
            return Result<PowerReading>.Fail("numeric_overflow");
        }
    }

    // D09-126, 128, 169, 170 e 195: a mesma régua para uma ficha inteira. Cada camada soma o que a anterior não tinha: ficha, talentos, proteção.
    internal static Result<PowerReading[]> Read(SheetState sheet, PowerReference reference, PassiveCombatBonuses talents, IReadOnlyDictionary<string, int>? talentSkills, EquipmentDefenseProfile? protection, PowerCybernetics? cybernetics = null)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (!Valid(reference))
            return Result<PowerReading[]>.Fail("invalid_power_reference");
        try
        {
            var opponent = ReferenceSheet(reference);
            SheetState Trained(SheetState current, IReadOnlyDictionary<string, int>? extra) => current with
            {
                Skills = [.. current.Skills.Select(skill => skill with { ExternalBonus = checked(skill.ExternalBonus + (talentSkills?.GetValueOrDefault(skill.Id) ?? 0) + (extra?.GetValueOrDefault(skill.Id) ?? 0)) })]
            };
            var trained = Trained(sheet, null);
            PowerReading Layer(SheetState current, PassiveCombatBonuses bonuses, EquipmentDefenseProfile? worn) => new Search(current, opponent, new(0, 0, false, new()), null, bonuses, worn).Compare();
            var layers = new List<PowerReading> { Layer(sheet, default, null), Layer(trained, talents, null), Layer(trained, talents, protection) };
            if (cybernetics is { } body)
            {
                // O deslocamento do implante multiplica o total, e não só a base: vira a diferença que o combate mostraria.
                var ground = Math.Max(1, 9 + CombatMath.Mod(body.Sheet, AttributeKind.Speed));
                layers.Add(Layer(Trained(body.Sheet, body.Skills), talents with { MovementBeforeConditionMultiplier = (ground + talents.MovementBeforeConditionMultiplier) * body.Movement - ground },
                    body.Defense == 0 ? protection : (protection ?? new(ArmorKind.None, 0, 0)) with { DefenseBonus = checked((protection?.DefenseBonus ?? 0) + body.Defense) }));
            }
            return Result<PowerReading[]>.Success([.. layers]);
        }
        catch (OverflowException)
        {
            return Result<PowerReading[]>.Fail("numeric_overflow");
        }
    }

    // D09-073, 081 e 133: quanto cada talento, sozinho, aumenta a utilidade desta ficha pronta. Só entra efeito que o motor aplica sem depender de cena.
    public static Result<IReadOnlyDictionary<string, decimal>> TalentGains(CandidateMasteries candidate, OptimizationRecipe recipe, IReadOnlyDictionary<string, decimal> skillWeights,
        IReadOnlyList<(string Id, PassiveCombatBonuses Bonuses, IReadOnlyDictionary<string, int> Skills)> talents)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return TalentGains(candidate.Project(), recipe, skillWeights, talents);
    }

    public static Result<IReadOnlyDictionary<string, decimal>> TalentGains(SheetState sheet, OptimizationRecipe recipe, IReadOnlyDictionary<string, decimal> skillWeights,
        IReadOnlyList<(string Id, PassiveCombatBonuses Bonuses, IReadOnlyDictionary<string, int> Skills)> talents)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(skillWeights);
        ArgumentNullException.ThrowIfNull(talents);
        if (!Valid(recipe))
            return Result<IReadOnlyDictionary<string, decimal>>.Fail("invalid_candidate_optimization");
        try
        {
            decimal Utility(PassiveCombatBonuses bonuses, IReadOnlyDictionary<string, int>? skills) => new Search(sheet with
            {
                Skills = sheet.Skills.Select(skill => skill with { ExternalBonus = checked(skill.ExternalBonus + (skills?.GetValueOrDefault(skill.Id) ?? 0)) }).ToArray()
            }, null, recipe, sheet.Skills.Select(skill => skillWeights.GetValueOrDefault(skill.Id, 1)).ToArray(), bonuses).Utility();
            var plain = Utility(default, null);
            return Result<IReadOnlyDictionary<string, decimal>>.Success(talents.ToDictionary(talent => talent.Id, talent => Utility(talent.Bonuses, talent.Skills) - plain, StringComparer.Ordinal));
        }
        catch (OverflowException)
        {
            return Result<IReadOnlyDictionary<string, decimal>>.Fail("numeric_overflow");
        }
    }

    // D09-074: o que dois talentos valem juntos além da soma de cada um sozinho. Negativo quer dizer que um tira valor do outro.
    public static Result<IReadOnlyList<(string First, string Second, decimal Gain)>> TalentPairGains(CandidateMasteries candidate, OptimizationRecipe recipe, IReadOnlyDictionary<string, decimal> skillWeights,
        IReadOnlyList<(string Id, PassiveCombatBonuses Bonuses, IReadOnlyDictionary<string, int> Skills)> talents, IReadOnlyDictionary<string, decimal> alone)
    {
        ArgumentNullException.ThrowIfNull(talents);
        ArgumentNullException.ThrowIfNull(alone);
        // Quem não muda nada sozinho não tem número: dizer que combina seria inventar.
        var measured = talents.Where(talent => alone.GetValueOrDefault(talent.Id) != 0).ToArray();
        var pairs = measured.SelectMany((first, index) => measured.Skip(index + 1).Select(second => (First: first, Second: second))).ToArray();
        var joint = TalentGains(candidate, recipe, skillWeights, pairs.Select((pair, index) => (index.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new PassiveCombatBonuses(pair.First.Bonuses.Dodge + pair.Second.Bonuses.Dodge, pair.First.Bonuses.Block + pair.Second.Bonuses.Block,
                pair.First.Bonuses.Parry + pair.Second.Bonuses.Parry, pair.First.Bonuses.MovementBeforeConditionMultiplier + pair.Second.Bonuses.MovementBeforeConditionMultiplier),
            (IReadOnlyDictionary<string, int>)pair.First.Skills.Concat(pair.Second.Skills).GroupBy(entry => entry.Key, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Value), StringComparer.Ordinal))).ToArray());
        return !joint.IsSuccess ? Result<IReadOnlyList<(string, string, decimal)>>.Fail(joint.Error!)
            : Result<IReadOnlyList<(string, string, decimal)>>.Success([.. pairs.Select((pair, index) => (pair.First.Id, pair.Second.Id,
                joint.Value![index.ToString(System.Globalization.CultureInfo.InvariantCulture)] - alone[pair.First.Id] - alone[pair.Second.Id]))]);
    }

    public static Result<ReferenceOpponent> Opponent(PowerReference reference)
    {
        if (!Valid(reference))
            return Result<ReferenceOpponent>.Fail("invalid_power_reference");
        try
        {
            var sheet = ReferenceSheet(reference);
            var defenses = CombatMath.Defense(sheet, ArmorKind.None);
            return Result<ReferenceOpponent>.Success(new(reference.Level, reference.Potential, SheetRules.HpMaximum(sheet), BestAttack(sheet),
                defenses.Passive, defenses.Dodge, defenses.Block, defenses.Parry));
        }
        catch (OverflowException)
        {
            return Result<ReferenceOpponent>.Fail("numeric_overflow");
        }
    }

    // Defesa do espelho da ficha pronta, sem armadura: a melhor entre a passiva e a esquiva.
    internal static int MirrorDefense(SheetState sheet)
    {
        var defenses = CombatMath.Defense(Mirror(sheet), ArmorKind.None);
        return (int)Math.Max(0, Numbers.RoundAway(Math.Max(defenses.Passive, defenses.Dodge)));
    }

    // Fração do golpe do espelho que passa pela melhor reação desta ficha com a peça vestida ou empunhada.
    internal static decimal BlowShare(SheetState sheet, OptimizationRecipe recipe, EquipmentDefenseProfile profile, PassiveCombatBonuses talents) =>
        new Search(sheet, null, recipe).Share(CombatMath.Defense(sheet, profile.Armor, profile.DefenseBonus, profile.BlockBonus, passiveBonuses: talents));

    public static bool Valid(PowerReference reference) => reference is { Level: >= 1 and <= 10, Potential: >= .1m and <= 10, EnergyStock: >= 0 and <= 1_000_000_000 };

    public static bool Valid(OptimizationRecipe recipe) => recipe is { Quality: >= 0 and <= 1, Coherence: >= 0 and <= 1, Variability: >= 0 and <= 1, Focus: { } focus }
        && new[] { focus.Attack, focus.Endurance, focus.Energy, focus.Mobility, focus.Skills } is var weights
        && weights.All(weight => weight is >= 0 and <= 10) && weights.Any(weight => weight > 0)
        && (recipe.Attribute is not { } kind || Enum.IsDefined(kind)) && (recipe.Role is not { } role || Enum.IsDefined(role));

    // O que depende só dos atributos.
    private sealed class Body(AttributeDerived[] attributes, decimal hp, decimal movement)
    {
        internal decimal Hp => hp;
        internal decimal Movement => movement;
        internal AttributeDerived Of(AttributeKind kind) => attributes.Single(entry => entry.Kind == kind);
    }

    private sealed class Search
    {
        private readonly SheetState sheet;
        private readonly Plan start;
        private readonly OptimizationBound[][] bounds;
        private readonly OptimizationRecipe recipe;
        private readonly GenerationRandom random;
        private readonly AttributeKind[] weapons;
        private readonly decimal[] skillWeights;
        private readonly decimal[][] shares;
        private readonly Reading mirror;
        private readonly CandidateUtilityProfile profile;
        private readonly int limit;
        private readonly int attributePoints;
        private readonly int mirrorLevel;
        private readonly PassiveCombatBonuses bonuses;
        private readonly decimal[]? worth;
        private readonly EquipmentDefenseProfile? protection;
        private int operations;
        // Com o papel na conta, a primeira fase decide só as famílias: são poucas contas, e o resto da ficha se ajusta à arma escolhida.
        private bool families;
        // As mesmas contas se repetem em quase toda troca; guardar o resultado não muda nenhum número. Trocar perícia ou maestria
        // conserva a mesma lista de atributos, e a chave é essa lista, não o conteúdo dela.
        private readonly Dictionary<int[], Body> bodies = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<(Body, decimal, decimal), DefenseValues> guards = [];
        private readonly Dictionary<(Body, decimal), Result<EnergyDerived>> energies = [];
        private readonly Dictionary<(decimal, DefenseValues, DefenseChoice, int), decimal> blows = [];
        private readonly Dictionary<decimal, decimal> contests = [];

        // O que o espelho faz contra o candidato.
        private readonly decimal mirrorAttack, mirrorInitiative, mirrorSkill;
        private readonly DefenseValues mirrorDefenses;

        // Só leitura: a ficha como está, contra o próprio espelho ou uma referência de fora.
        internal Search(SheetState sheet, SheetState? opponent, OptimizationRecipe recipe, decimal[]? weights = null, PassiveCombatBonuses bonuses = default,
            EquipmentDefenseProfile? protection = null) : this(sheet,
            new(sheet.Attributes.Select(entry => entry.InvestedPoints).ToArray(), sheet.Skills.Select(skill => skill.Points).ToArray(), sheet.Masteries.Select(mastery => mastery.Rank).ToArray()),
            [sheet.Attributes.Select(_ => new OptimizationBound(0, int.MaxValue)).ToArray(), sheet.Skills.Select((_, index) => new OptimizationBound(0, 10, weights?[index] ?? 1)).ToArray(),
                sheet.Masteries.Select(_ => new OptimizationBound(0, 5)).ToArray()], recipe, null!, opponent, bonuses, protection)
        {
        }

        internal Search(SheetState sheet, Plan start, OptimizationBound[][] bounds, OptimizationRecipe recipe, GenerationRandom random, SheetState? reference = null, PassiveCombatBonuses bonuses = default,
            EquipmentDefenseProfile? protection = null, decimal[]? worth = null)
        {
            this.sheet = sheet;
            this.bonuses = bonuses;
            this.worth = worth;
            this.protection = protection;
            this.start = start;
            this.bounds = bounds;
            this.recipe = recipe;
            this.random = random;
            families = recipe.Role is not null;
            limit = recipe.Careful ? CarefulOperations : QuickOperations;
            attributePoints = start.Attributes.Sum();
            shares = Enumerable.Range(0, 2).Select(category => Shares(Amounts(start, category))).ToArray();
            var weights = bounds[1].Select(bound => bound.Maximum == 0 ? 0 : bound.Weight).ToArray();
            skillWeights = weights.Sum() == 0 ? weights : weights.Select(weight => weight / weights.Sum()).ToArray();
            // Sem âncora vale o melhor ataque físico. Constituição e atributos mentais só entram quando o mestre diz que é com eles.
            weapons = recipe.Attribute is { } chosen ? [chosen] : [AttributeKind.Strength, AttributeKind.Speed, AttributeKind.Precision];

            var opponent = reference ?? Mirror(sheet);
            mirrorLevel = opponent.Level;
            mirrorAttack = BestAttack(opponent, weapons);
            mirrorDefenses = CombatMath.Defense(opponent, ArmorKind.None);
            mirrorInitiative = Initiative(CombatMath.Mod(opponent, AttributeKind.Speed), CombatMath.Skill(opponent, "instinct"), CombatMath.Skill(opponent, "reflexes"));
            mirrorSkill = (decimal)opponent.Skills.Sum(skill => skill.Points) / opponent.Skills.Length;
            mirror = Read(opponent, null);
            profile = Profile();
        }

        internal decimal Share(DefenseValues defenses) => Suffered(defenses);

        internal decimal Utility() => Evaluate(start)!.Utility;

        internal PowerReading Compare()
        {
            var reading = Read(sheet, start);
            return new(reading.Attribute, reading.Mastery < 0 ? null : sheet.Masteries[reading.Mastery].GroupId,
                Measures.Where(measure => measure is not (OptimizationMeasure.Coherence or OptimizationMeasure.MasteryBenefits)).Select(measure =>
                {
                    var (value, reference) = (Shown(reading, measure), Shown(mirror, measure));
                    return new PowerDimension(measure, value, reference, reference > 0 ? decimal.Round(100 * value / reference, 1, MidpointRounding.AwayFromZero) : null);
                }).ToArray());
        }

        private static decimal Shown(Reading reading, OptimizationMeasure measure) => decimal.Round(reading.Values[(int)measure], 4, MidpointRounding.AwayFromZero);

        internal OptimizedAllocation Run()
        {
            var first = Evaluate(start)!;
            var path = new List<Point> { first };
            var status = OptimizationStatus.NothingBetter;
            if (recipe.Quality > 0)
                while (true)
                {
                    var current = path[^1];
                    var next = Step(current, out var exhausted);
                    if (next is null)
                    {
                        if (families && !exhausted)
                        {
                            families = false;
                            continue;
                        }
                        status = exhausted ? OptimizationStatus.OperationLimit
                            : path.Count > 1 ? OptimizationStatus.Improved : OptimizationStatus.NothingBetter;
                        break;
                    }
                    path.Add(next);
                }
            // Qualidade não muda o caminho, só até onde ele é seguido: com a mesma seed, mais qualidade nunca dá utilidade menor.
            var target = first.Utility + recipe.Quality * (path[^1].Utility - first.Utility);
            var chosen = path.First(point => point.Utility >= target);
            var mastery = chosen.Reading.Mastery;
            var effects = Measures.Where(Applies).Select(measure =>
                new OptimizationEffect(measure, Shown(first.Reading, measure), Shown(chosen.Reading, measure), Shown(mirror, measure))).ToArray();
            return new(new ReadOnlyDictionary<AttributeKind, int>(sheet.Attributes.Select((entry, index) => (entry.Kind, Points: chosen.Plan.Attributes[index]))
                    .ToDictionary(entry => entry.Kind, entry => entry.Points)),
                new ReadOnlyDictionary<string, int>(sheet.Skills.Select((skill, index) => (skill.Id, Points: chosen.Plan.Skills[index]))
                    .ToDictionary(entry => entry.Id, entry => entry.Points, StringComparer.Ordinal)),
                new ReadOnlyDictionary<string, int>(sheet.Masteries.Select((entry, index) => (entry.GroupId, Rank: chosen.Plan.Masteries[index]))
                    .ToDictionary(entry => entry.GroupId, entry => entry.Rank, StringComparer.Ordinal)),
                new(status, operations, chosen.Reading.Attribute, mastery < 0 ? null : sheet.Masteries[mastery].GroupId, effects));
        }

        // Um passo: retorno marginal de cada entrada e cada saída, avaliação exata das melhores trocas e sorteio entre as que melhoram.
        private Point? Step(Point current, out bool exhausted)
        {
            // Sem conta sobrando, o passo não termina: as trocas medidas só nele são descartadas e vale o último passo concluído.
            // Escolher entre metade das trocas faria o resultado depender da ordem em que elas são medidas.
            exhausted = true;
            var tried = new List<(Move Move, Point Point)>();
            if (Candidates(current) is not { } moves)
                return null;
            foreach (var move in moves)
            {
                if (Evaluate(Apply(current.Plan, move)) is not { } point)
                    return null;
                tried.Add((move, point));
            }
            var better = tried.Where(option => option.Point.Utility > current.Utility).Select(option => option.Point).ToArray();
            // Pacote (D09-133): duas trocas que sozinhas não compensam podem compensar juntas, inclusive entre categorias.
            if (better.Length == 0 && recipe.Careful)
            {
                var promising = tried.OrderByDescending(option => option.Point.Utility).Take(PackageMoves).ToArray();
                var packages = new List<Point>();
                for (var left = 0; left < promising.Length; left++)
                    for (var right = left + 1; right < promising.Length; right++)
                    {
                        var plan = Apply(current.Plan, promising[left].Move);
                        if (!Fits(plan, promising[right].Move))
                            continue;
                        if (Evaluate(Apply(plan, promising[right].Move)) is not { } package)
                            return null;
                        packages.Add(package);
                    }
                better = packages.Where(point => point.Utility > current.Utility).ToArray();
            }
            exhausted = false;
            if (better.Length == 0)
                return null;
            // A diferença entre candidatos vem da variabilidade da receita; com zero, vale sempre a melhor troca.
            var gain = better.Max(point => point.Utility) - current.Utility;
            return better[CandidateUtility.SelectIndex(better.Select(point => point.Utility).ToArray(), (double)(recipe.Variability * gain) / 2, random)];
        }

        private HashSet<Move>? Candidates(Point current)
        {
            var moves = new HashSet<Move>();
            for (var category = families ? 2 : 0; category < 3; category++)
            {
                var amounts = Amounts(current.Plan, category);
                foreach (var amount in category switch
                {
                    0 => Sizes(current.Plan),
                    1 => [1, 3],
                    // Vale tentar levar a família inteira: posto a posto, trocar de arma sempre piora antes de melhorar.
                    _ => families ? [1, 2, 3, 4, 5] : [1]
                })
                {
                    if (Rank(category, amount, amounts, current) is not { } gains || Rank(category, -amount, amounts, current) is not { } losses)
                        return null;
                    foreach (var to in gains)
                        foreach (var from in losses)
                            if (from != to)
                                moves.Add(new(category, from, to, amount));
                }
            }
            return moves;
        }

        // Quem mais ganha com a entrada, ou quem menos perde com a saída, medido um de cada vez.
        private int[]? Rank(int category, int amount, int[] amounts, Point current)
        {
            var options = new List<(int Index, decimal Utility)>();
            for (var index = 0; index < amounts.Length; index++)
            {
                if (amount > 0 ? amounts[index] + amount > bounds[category][index].Maximum : amounts[index] + amount < bounds[category][index].Minimum)
                    continue;
                var changed = amounts.ToArray();
                changed[index] += amount;
                if (Evaluate(Replace(current.Plan, category, changed)) is not { } point)
                    return null;
                options.Add((index, point.Utility));
            }
            return [.. options.OrderByDescending(option => option.Utility).ThenBy(option => option.Index).Take(Shortlist).Select(option => option.Index)];
        }

        // Pontos até o próximo aumento de modificador (D09-043) e três tamanhos proporcionais ao orçamento.
        private int[] Sizes(Plan plan)
        {
            var sizes = new SortedSet<int> { 1, Math.Max(1, attributePoints / 100), Math.Max(1, attributePoints / 20), Math.Max(1, attributePoints / 5) };
            for (var index = 0; index < plan.Attributes.Length; index++)
                if (ToNextModifier(sheet.Attributes[index].NaturalValue + plan.Attributes[index]) is { } needed && needed <= attributePoints)
                    sizes.Add(needed);
            return [.. sizes];
        }

        private static int? ToNextModifier(decimal value)
        {
            var now = Numbers.AttributeModifier(new(value));
            // Do modificador m, o seguinte começa perto de 10 vezes 2 elevado a (m + 0,5) / 3; a conferência usa a regra real.
            var guess = decimal.Ceiling((decimal)(10 * Math.Pow(2, ((double)now + .5) / 3)));
            for (var target = Math.Max(value + 1, guess - 1); target <= guess + 2; target++)
                if (Numbers.AttributeModifier(new(target)) > now)
                    return (int)decimal.Ceiling(target - value);
            return null;
        }

        private bool Fits(Plan plan, Move move)
        {
            var amounts = Amounts(plan, move.Category);
            return amounts[move.From] - move.Amount >= bounds[move.Category][move.From].Minimum
                && amounts[move.To] + move.Amount <= bounds[move.Category][move.To].Maximum;
        }

        private static Plan Apply(Plan plan, Move move)
        {
            var amounts = Amounts(plan, move.Category).ToArray();
            amounts[move.From] -= move.Amount;
            amounts[move.To] += move.Amount;
            return Replace(plan, move.Category, amounts);
        }

        private static int[] Amounts(Plan plan, int category) => category switch { 0 => plan.Attributes, 1 => plan.Skills, _ => plan.Masteries };
        private static Plan Replace(Plan plan, int category, int[] amounts) => category switch
        {
            0 => plan with { Attributes = amounts },
            1 => plan with { Skills = amounts },
            _ => plan with { Masteries = amounts }
        };

        // Toda conta passa por aqui, e aqui o limite vale: nulo quer dizer que ele acabou, não que o plano é ruim.
        private Point? Evaluate(Plan plan)
        {
            if (operations >= limit)
                return null;
            operations++;
            var reading = Read(Build(plan), plan);
            var metrics = Measures.Where(Applies).Select(measure => new DimensionMetric(Dimension(measure),
                new(Id(measure), Unit(measure), Reference, reading.Values[(int)measure], MetricCoverage.Complete, Version))).ToArray();
            // Abaixo do piso de Controle nenhuma troca compensa.
            return new(plan, reading, CandidateUtility.Evaluate(metrics, profile).Value!.Score!.Value - (reading.Control < recipe.MinimumControl ? 10 : 0));
        }

        private SheetState Build(Plan plan) => sheet with
        {
            Attributes = sheet.Attributes.Select((entry, index) => entry with { InvestedPoints = plan.Attributes[index] }).ToArray(),
            Skills = sheet.Skills.Select((entry, index) => entry with { Points = plan.Skills[index] }).ToArray(),
            Masteries = sheet.Masteries.Select((entry, index) => entry with { Rank = plan.Masteries[index] }).ToArray()
        };

        // Tudo vem das regras do motor: modificador, acerto por face, crítico, defesas, HP, deslocamento e Energy.
        private Reading Read(SheetState current, Plan? plan)
        {
            var values = new decimal[Measures.Length];
            // Bônus de talento são do candidato medido, nunca do espelho.
            var passive = plan is null ? default : bonuses;
            // Escudo é defesa: a maestria dele não conta como a da arma, a não ser que o mestre a escolha.
            var mastery = current.Masteries.Length == 0 ? -1 : recipe.Mastery is { } anchor ? Array.FindIndex(current.Masteries, entry => entry.GroupId == anchor)
                : Enumerable.Range(0, current.Masteries.Length).Where(index => current.Masteries[index].GroupId is not ("shields" or "vox") && RacialKnowledgeRules.ByMastery(current.Masteries[index].GroupId) is null).DefaultIfEmpty(-1)
                    .MaxBy(index => (index < 0 ? 0 : current.Masteries[index].Rank, -index));
            var rank = mastery < 0 ? 0 : current.Masteries[mastery].Rank;
            var body = Remember(bodies, plan?.Attributes ?? [], () => new Body(SheetRules.Derive(current).Value!, SheetRules.HpMaximum(current),
                CombatMath.Movement(current, new(new(Guid.Empty, new(0), Version, [])), passive)));
            var attack = weapons.Select(kind => (Kind: kind, Value: Blow(body, kind, rank, current.Level))).MaxBy(option => (option.Value, -(int)option.Kind));
            values[(int)OptimizationMeasure.Attack] = attack.Value;
            var (instinct, reflexes) = (CombatMath.Skill(current, "instinct"), CombatMath.Skill(current, "reflexes"));
            var defenses = Remember(guards, (body, instinct, reflexes), () => plan is null || protection is not { } worn ? CombatMath.Defense(current, ArmorKind.None, passiveBonuses: passive)
                : CombatMath.Defense(current, worn.Armor, worn.DefenseBonus, worn.BlockBonus, passiveBonuses: passive));
            values[(int)OptimizationMeasure.Endurance] = body.Hp / Suffered(defenses);
            var control = 0m;
            if (Remember(energies, (body, CombatMath.Skill(current, "manipulation")), () => EnergyRules.Derive(current)) is { IsSuccess: true, Value: { } energy })
            {
                values[(int)OptimizationMeasure.EnergyReserve] = energy.Reserve;
                values[(int)OptimizationMeasure.EnergyLimit] = energy.Limit;
                control = energy.Control;
            }
            values[(int)OptimizationMeasure.Movement] = body.Movement;
            values[(int)OptimizationMeasure.Initiative] = Contest(Initiative(body.Of(AttributeKind.Speed).Modifier, instinct, reflexes) - mirrorInitiative);
            values[(int)OptimizationMeasure.Skills] = current.Skills.Select((entry, index) =>
                skillWeights[index] == 0 ? 0 : skillWeights[index] * Contest(CombatMath.Skill(current, entry.Id) - mirrorSkill)).Sum();
            // Maestria fica fora: juntar os poucos ranks numa família é a própria ideia de uma construção, e a prioridade já pesou no sorteio.
            values[(int)OptimizationMeasure.Coherence] = plan is null ? 1 : 1 - Enumerable.Range(0, 2).Sum(category =>
                Shares(Amounts(plan, category)).Select((share, index) => Math.Abs(share - shares[category][index])).Sum() / 2) / 2;
            // O espelho vale 1: é a escala, não um oponente. Só entram a arma principal e o escudo.
            values[(int)OptimizationMeasure.MasteryBenefits] = plan is null || recipe.Role is not { } role ? 1 : 1 + Benefits(role, current, mastery, rank, body.Of(attack.Kind).Modifier + rank)
                + (worth is null ? 0 : current.Masteries.Select((entry, index) => worth[index] * entry.Rank).Sum());
            return new(values, attack.Kind, rank == 0 && recipe.Mastery is null ? -1 : mastery, control);
        }

        private static decimal[] Shares(int[] amounts)
        {
            var total = amounts.Sum();
            return amounts.Select(amount => total == 0 ? 0 : (decimal)amount / total).ToArray();
        }

        // Dano esperado de um ataque comum com arma de um dado, em médias desse dado, contra a melhor reação do espelho sem equipamento.
        private decimal Benefits(SpecializationRole role, SheetState current, int mastery, int rank, decimal attack)
        {
            // Quem quase nunca acerta teria um ganho relativo enorme e enganoso: o teto evita que a condição mande na escolha.
            decimal Best(decimal bonus) => Reactions.Min(reaction => Expected(attack + bonus, mirrorDefenses, reaction, current.Level));
            var usual = Best(0);
            var accuracy = usual <= 0 ? 0 : Math.Min(Best(3) / usual - 1, .5m);
            var critical = usual <= 0 ? 0 : (CombatMath.CriticalMultiplier(current.Level, false) - 1) / 20m / Math.Max(usual, .5m);
            var weapon = mastery < 0 ? 0 : MasteryBenefitUtility.Value(role, current.Masteries[mastery].GroupId, rank, accuracy, critical) * Wanted(mastery);
            var shield = mastery >= 0 && current.Masteries[mastery].GroupId == "shields" ? 0
                : MasteryBenefitUtility.Value(role, "shields", CombatMath.Mastery(current, "shields"), accuracy, critical) * Wanted(Array.FindIndex(current.Masteries, entry => entry.GroupId == "shields"));
            return weapon + shield;
        }

        // O que a receita prefere entre as famílias, em torno de 1. Sem preferência, todas valem o mesmo.
        private decimal Wanted(int mastery)
        {
            var mean = bounds[2].Average(bound => bound.Weight);
            return mean <= 0 || mastery < 0 ? 1 : Math.Clamp(bounds[2][mastery].Weight / mean, .4m, 3);
        }

        // D09-062: cada posto até o terceiro acrescenta um dado, como no combate; do quarto em diante, só o acerto continua subindo.
        private decimal Blow(Body body, AttributeKind kind, int rank, int level) => !body.Of(kind).Available ? 0
            : Reactions.Min(reaction => Expected(body.Of(kind).Modifier + rank, mirrorDefenses, reaction, level)) * body.Of(kind).Effective / 100 * (1 + Math.Min(rank, 3));

        // Fração do golpe do espelho que passa pela melhor reação do candidato.
        private decimal Suffered(DefenseValues defenses) => Reactions.Min(reaction => Expected(mirrorAttack, defenses, reaction, mirrorLevel));

        // Aparo fica fora: ele exige postura ativa e contra-ataque definido no perfil, e a prévia não tem nenhum dos dois.
        private static readonly DefenseChoice[] Reactions = [DefenseChoice.None, DefenseChoice.Dodge, DefenseChoice.Block];

        // Média das vinte faces. Do bloqueio conta só a metade certa: o desconto fixo dele depende do dano da arma, que aqui não existe.
        private decimal Expected(decimal attack, DefenseValues defenses, DefenseChoice reaction, int level) =>
            Remember(blows, (attack, defenses, reaction, level), () => Enumerable.Range(1, 20).Sum(face =>
            {
                var total = CombatMath.AttackTotal(face, attack, 0, 0, 0, 0, 0, 0, 0);
                var (hit, critical) = CombatMath.AttackOutcome(face, total, defenses, reaction, false);
                return !hit ? 0 : (critical ? CombatMath.CriticalMultiplier(level, false) : 1) * (reaction == DefenseChoice.Block && total <= defenses.Block ? .5m : 1);
            }) / 20m);

        private static decimal Initiative(decimal speed, decimal instinct, decimal reflexes) => speed + Math.Max(instinct, reflexes);

        // Chance de um d20 com essa vantagem superar outro d20; empate vale meio.
        private decimal Contest(decimal advantage) => Remember(contests, advantage, () => Enumerable.Range(1, 20).Sum(face =>
        {
            var reach = face + advantage;
            var below = Math.Clamp(decimal.Ceiling(reach) - 1, 0, 20);
            return below + (reach == decimal.Truncate(reach) && reach is >= 1 and <= 20 ? .5m : 0);
        }) / 400m);

        private static TValue Remember<TKey, TValue>(Dictionary<TKey, TValue> known, TKey key, Func<TValue> compute) where TKey : notnull =>
            known.TryGetValue(key, out var value) ? value : known[key] = compute();

        private bool Applies(OptimizationMeasure measure) => Weight(measure) > 0 && mirror.Values[(int)measure] > 0;

        private decimal Weight(OptimizationMeasure measure) => measure switch
        {
            OptimizationMeasure.Attack => recipe.Focus.Attack,
            OptimizationMeasure.Endurance => recipe.Focus.Endurance,
            OptimizationMeasure.EnergyReserve or OptimizationMeasure.EnergyLimit => recipe.Focus.Energy / 2m,
            OptimizationMeasure.Movement or OptimizationMeasure.Initiative => recipe.Focus.Mobility / 2m,
            OptimizationMeasure.Skills => skillWeights.Sum() == 0 ? 0 : recipe.Focus.Skills,
            OptimizationMeasure.MasteryBenefits => recipe.Role is null ? 0 : (recipe.Focus.Attack + recipe.Focus.Endurance) / 2m,
            // A coerência pesa em relação ao objetivo inteiro, para não sumir quando o mestre aumenta todos os focos. Em 100%, vale um terço dele.
            _ => recipe.Coherence / 3 * (recipe.Focus.Attack + recipe.Focus.Endurance + recipe.Focus.Energy + recipe.Focus.Mobility + recipe.Focus.Skills)
        };

        // Cada medida vira valor / (valor + espelho): 0,5 é igualar o espelho, e cada ganho seguinte vale menos que o anterior.
        private CandidateUtilityProfile Profile() => new("quick-optimization", Version, EvaluationArchetype.Optimized,
            Measures.Where(Applies).Select(measure => new MetricWeight(new(Id(measure), Reference), Unit(measure), Dimension(measure),
                Id(measure), Weight(measure), mirror.Values[(int)measure],
                measure == OptimizationMeasure.Coherence ? MetricNormalization.BoundedIncrease : MetricNormalization.SaturatingIncrease)).ToArray());

        private static string Id(OptimizationMeasure measure) => $"optimization.{measure}";
        private static string Unit(OptimizationMeasure measure) => measure switch
        {
            OptimizationMeasure.Attack => "damage-per-die-point",
            OptimizationMeasure.Endurance => "hp-per-blow-share",
            OptimizationMeasure.EnergyReserve or OptimizationMeasure.EnergyLimit => "energy",
            OptimizationMeasure.Movement => "metres",
            OptimizationMeasure.Coherence => "fraction",
            OptimizationMeasure.MasteryBenefits => "attack-share",
            _ => "probability"
        };
        private static EvaluationDimension Dimension(OptimizationMeasure measure) => measure switch
        {
            OptimizationMeasure.Attack => EvaluationDimension.Offense,
            OptimizationMeasure.Endurance => EvaluationDimension.Defense,
            OptimizationMeasure.EnergyReserve or OptimizationMeasure.EnergyLimit => EvaluationDimension.Sustainability,
            OptimizationMeasure.Movement => EvaluationDimension.Movement,
            OptimizationMeasure.Initiative => EvaluationDimension.ActionEconomy,
            OptimizationMeasure.Skills => EvaluationDimension.Versatility,
            OptimizationMeasure.MasteryBenefits => EvaluationDimension.ActionEconomy,
            _ => EvaluationDimension.Reliability
        };
    }

    // Vantagem de ataque de quem dividiu os pontos por igual: o melhor atributo físico e a maior maestria.
    private static decimal BestAttack(SheetState opponent, AttributeKind[]? weapons = null) =>
        CombatMath.Mod(opponent, (weapons ?? [AttributeKind.Strength, AttributeKind.Speed, AttributeKind.Precision]).MaxBy(kind => CombatMath.Attribute(opponent, kind)))
        + opponent.Masteries.Select(mastery => mastery.Rank).DefaultIfEmpty(0).Max();

    // Humano convencional com os números que o mestre digitou e tudo dividido por igual, inclusive entre as famílias de maestria.
    private static SheetState ReferenceSheet(PowerReference reference)
    {
        var blank = SheetRules.Create();
        return Mirror(blank with
        {
            Level = reference.Level,
            Secrets = blank.Secrets with { Potential = reference.Potential, EnergyStock = reference.EnergyStock },
            // Na mesma ordem da ficha gerada, para a sobra da divisão cair nas mesmas perícias.
            Skills = blank.Skills.OrderBy(skill => skill.Id, StringComparer.Ordinal).ToArray(),
            Masteries = SheetCatalog.Masteries.Where(group => group.Conventional).Select(group => group.Id).Order(StringComparer.Ordinal).Select(id => new MasteryProgress(id, 0, 0)).ToArray()
        });
    }

    private static SheetState Mirror(SheetState sheet)
    {
        var budget = SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet));
        static int[] Even(int points, int count, int maximum) =>
            CandidatePointAllocation.Allocate(points, Enumerable.Repeat(new AllocationPreference(0, maximum, 1), count).ToArray()).Value!;
        var attributes = Even(budget.Attributes, sheet.Attributes.Length, budget.Attributes);
        var skills = Even(budget.Skills, sheet.Skills.Length, 10);
        var masteries = Even(budget.Masteries, sheet.Masteries.Length, 5);
        var conventional = SheetRules.Create().Attributes.ToDictionary(entry => entry.Kind);
        return sheet with
        {
            Attributes = sheet.Attributes.Select((entry, index) => conventional[entry.Kind] with { InvestedPoints = attributes[index] }).ToArray(),
            Skills = sheet.Skills.Select((entry, index) => new SkillAllocation(entry.Id, skills[index], 0)).ToArray(),
            Masteries = sheet.Masteries.Select((entry, index) => entry with { Rank = masteries[index] }).ToArray()
        };
    }

    private static Result<OptimizedAllocation> Fail(string error) => Result<OptimizedAllocation>.Fail(error);
}
