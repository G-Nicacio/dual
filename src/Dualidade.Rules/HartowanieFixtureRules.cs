using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record HartowanieFixtureProfile(EnergyPolicy Activation, decimal MaintenanceReference, MitigationPolicy Protection);
public sealed record HartowanieFixtureActivation(EnergyUseOutcome Payment, HartowanieFixtureProfile Profile)
{
    public bool BonusAvailable => false;
}

// L05-A: baseline sintética versionada; não publica definição, não concede acesso
// racial e não registra proteção ou manutenção em uma campanha.
public static class HartowanieFixtureRules
{
    private const string Identity = "hartowanie-fixture";
    private const string Version = "fixture-1";
    private const string Source = "L05-A / D08 / R015-R023 / R025-R027";

    public static Result<HartowanieFixtureProfile> Prepare(int rank)
    {
        if (rank is < 0 or > 5) return Result<HartowanieFixtureProfile>.Fail("invalid_hartowanie_fixture_mastery");
        var activation = new EnergyPolicy(Identity + ":activation", "Hartowanie sintetica", Version, EnergyCategory.Conventional, HartowanieLifecycleRules.ActivationCost,
            Source: Source, ManifestationId: Identity);
        var protection = new MitigationPolicy(Identity, Source, Reduction: .15m + .05m * rank,
            DirectOnly: true, NullBelowHpFraction: rank == 5 ? .05m : null);
        return Result<HartowanieFixtureProfile>.Success(new(activation, rank >= 4 ? 75 : 100, protection));
    }

    public static Result<HartowanieFixtureActivation> Activate(SheetState sheet, int rank, bool bonusAvailable, decimal time)
    {
        if (!bonusAvailable || time < 0 || sheet.Resources?.Health is not { Life: LifeState.Alive }
            || sheet.CurrentHp is not > 0)
            return Result<HartowanieFixtureActivation>.Fail("invalid_hartowanie_fixture_activation");
        var valid = EnergyRules.Validate(sheet);
        if (!valid.IsSuccess) return Result<HartowanieFixtureActivation>.Fail(valid.Error!);
        var prepared = Prepare(rank);
        if (!prepared.IsSuccess) return Result<HartowanieFixtureActivation>.Fail(prepared.Error!);
        var profile = prepared.Value!;
        var payment = EnergyRules.Pay(sheet, [profile.Activation], false, time);
        return payment.IsSuccess
            ? Result<HartowanieFixtureActivation>.Success(new(payment.Value!, profile))
            : Result<HartowanieFixtureActivation>.Fail(payment.Error!);
    }

    // Somente referência de R023: não decide sobretaxa de upkeep com acúmulos
    // nem agenda, paga ou encerra uma instância sustentada.
    public static Result<decimal> MaintenanceCostWithoutModifiers(int rank, int controlLevel)
    {
        var profile = Prepare(rank);
        if (!profile.IsSuccess) return Result<decimal>.Fail(profile.Error!);
        var control = EnergyRules.ControlMultiplier(controlLevel);
        if (control <= 0) return Result<decimal>.Fail("control_resolution_required");
        return Result<decimal>.Success(Numbers.Ceil(profile.Value!.MaintenanceReference / control));
    }
}
