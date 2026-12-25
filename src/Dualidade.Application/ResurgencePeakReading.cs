using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Campo ausente é recusado. Zero escrito é uma escolha.
public sealed record PeakWeight([property: JsonRequired] AttributeKind Kind, [property: JsonRequired] int Weight);
// NeverUsedInCampaign é a palavra do mestre sobre o que o sistema não registrou. Falso quer dizer "não confirmado", nunca "usado".
public sealed record PeakReadingRequest([property: JsonRequired] long ExpectedRevision, [property: JsonRequired] bool NeverUsedInCampaign,
    [property: JsonRequired] PeakWeight[] Weights);
public sealed record PeakAttributeReading(AttributeKind Kind, decimal Natural, int InvestedNow, int InvestedAtPeak, decimal ValueNow, decimal ValueAtPeak,
    decimal ModifierNow, decimal ModifierAtPeak, int Weight);
public sealed record PeakReading(Guid CharacterId, long CampaignRevision, string Version, CharacterClass Class, int LevelNow, int LevelAtPeak,
    decimal Potential, int AttributeBudget, PeakAttributeReading[] Attributes, SheetSpent Preserved, decimal HpMaximumNow, decimal HpMaximumAtPeak,
    decimal EnergyStock, decimal ProtectedEnergy, decimal EnergyMaximumAtPeak, decimal ExperimentalIntegrity, string[] Pending)
{
    public bool ActivationAvailable => false;
}

// D09-180: leitura do ápice para o mestre. Só lê o estado: não consome a oportunidade, recurso, sorteio ou relógio, e não autoriza nada.
public static class ResurgencePeakReading
{
    // Nenhum avaliador de arsenal participa: a distribuição vem só dos pesos do mestre.
    private const string Kit = "master-weights-without-kit-evaluator";
    public const int MaximumWeight = 1_000_000;

    public static Result<PeakReading> Build(CampaignState state, Guid actor, Guid character, PeakReadingRequest input)
    {
        if (!AccessPolicy.IsGameMaster(state, actor))
            return Fail("not_found");
        if (input.ExpectedRevision != state.Revision)
            return Fail("stale_revision");
        if (state.Characters.SingleOrDefault(row => row.Id == character) is not { } found)
            return Fail("not_found");
        if (found.Sheet is not { } sheet)
            return Fail("resurgence_peak_sheet_required");
        if (input.Weights is null || input.Weights.Any(row => row is null || !Enum.IsDefined(row.Kind) || row.Weight is < 0 or > MaximumWeight)
            || input.Weights.Select(row => row.Kind).Distinct().Count() != input.Weights.Length)
            return Fail("invalid_resurgence_peak_weights");
        // A ficha não guarda os vínculos: uma Liberação aberta só aparece aqui e precisa ser encerrada antes, como a Imposição.
        if (state.Assets?.Bonds?.Any(bond => bond.BearerId == character && bond.End is null && bond.Release) == true)
            return Fail("resurgence_peak_effect_resolution_required");
        var built = ResurgencePeakGeneration.Build(sheet, new(state.Id, state.Revision, character, Kit), input.NeverUsedInCampaign ? false : null,
            input.Weights.ToDictionary(row => row.Kind, row => (decimal)row.Weight), definitions: SheetCatalog.Masteries.Concat(state.MasteryCatalog ?? []).ToArray());
        if (!built.IsSuccess)
            return Fail(built.Error!);
        var now = SheetRules.Derive(sheet);
        if (!now.IsSuccess)
            return Fail(now.Error!);
        var peak = built.Value!;
        // O retrato integral da ficha original fica no servidor; a leitura leva só o que a tela mostra.
        return Result<PeakReading>.Success(new(character, state.Revision, peak.Version, peak.Class, peak.OriginalLevel, peak.PeakLevel, peak.Potential,
            peak.AttributeBudget, peak.Attributes.Select(row =>
            {
                var kind = row.Allocation.Kind;
                var current = now.Value!.Single(value => value.Kind == kind);
                return new PeakAttributeReading(kind, row.Allocation.NaturalValue, sheet.Attributes.Single(value => value.Kind == kind).InvestedPoints,
                    row.Allocation.InvestedPoints, current.Effective, row.Derived.Effective, current.Modifier, row.Derived.Modifier, (int)row.Weight);
            }).ToArray(), peak.PreservedSpent, SheetRules.HpMaximum(sheet), peak.HpMaximum, peak.EnergyStock, peak.ProtectedEnergy, peak.EnergyMaximum,
            peak.ExperimentalIntegrity, peak.Pending.ToArray()));
    }

    private static Result<PeakReading> Fail(string error) => Result<PeakReading>.Fail(error);
}
