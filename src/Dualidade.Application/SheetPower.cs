using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record GenerationStarterPowerRequest([property: System.Text.Json.Serialization.JsonRequired] string Seal,
    [property: System.Text.Json.Serialization.JsonRequired] GenerationStarterRequest Selection, [property: System.Text.Json.Serialization.JsonRequired] PowerReference Reference);
public sealed record GenerationStarterPowerRow(int Slot, string Name, SheetPowerReport Report);
public sealed record GenerationStarterPower(string Seal, string Version, PowerReference Reference, GenerationStarterPowerRow[] Candidates);

// O que o mestre lê de um personagem da campanha. Grants diz quais jogadores já podem ver esta mesma leitura.
public sealed record CharacterPower(long CampaignRevision, Guid CharacterId, string Version, string Fingerprint, PowerReference Reference, SheetPowerReport Report, Guid[] Grants);
// O que o próprio jogador vê: só o índice por área. Sem valores, sem fontes e sem a lista do que não foi medido, que poderia contar um segredo da ficha.
public sealed record OwnPowerDimension(OptimizationMeasure Measure, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? Index);
public sealed record OwnPower(Guid CharacterId, string Version, PowerReference Reference, OwnPowerDimension[] Dimensions);

// D09-169, 195, 197 e 200. Toda autorização é conferida aqui, com a campanha travada; a tela só mostra.
public static class SheetPower
{
    // Réguas que podem ser liberadas a um jogador: um nível de 1 a 10, Potencial 1 e estoque 10.000. Fixas, o servidor reconhece qual foi liberada.
    public static PowerReference Standard(int level) => new(level, 1, 10_000);

    public static Result<CharacterPower> Master(CampaignState state, Guid actor, Guid character, PowerReference reference)
    {
        if (!AccessPolicy.IsGameMaster(state, actor) || state.Characters.SingleOrDefault(item => item.Id == character) is not { Sheet: { } sheet })
            return Result<CharacterPower>.Fail("not_found");
        var read = SheetPowerReading.Read(state, sheet, reference, Protection(state, character), Armed(state, character), CyberneticsRules.Body(state, character));
        if (!read.IsSuccess)
            return Result<CharacterPower>.Fail(read.Error!);
        var fingerprint = SheetPowerReading.Fingerprint(reference);
        return Result<CharacterPower>.Success(new(state.Revision, character, SheetPowerReading.Version, fingerprint, reference, read.Value!,
            [.. state.Members.Select(member => member.UserId).Where(user => GenerationPowerIndexDisclosures.Find(state, user, character, fingerprint) is not null)]));
    }

    // Sem liberação, personagem de outro jogador e personagem inexistente respondem a mesma lista vazia.
    public static Result<OwnPower[]> Own(CampaignState state, Guid actor, Guid character)
    {
        if (!AccessPolicy.IsMember(state, actor))
            return Result<OwnPower[]>.Fail("not_found");
        var allowed = Enumerable.Range(1, 10).Select(Standard).Where(reference =>
            GenerationPowerIndexDisclosures.Find(state, actor, character, SheetPowerReading.Fingerprint(reference)) is not null).ToArray();
        if (allowed.Length == 0)
            return Result<OwnPower[]>.Success([]);
        var sheet = state.Characters.Single(item => item.Id == character).Sheet!;
        var (protection, armed) = (Protection(state, character), Armed(state, character));
        var own = new List<OwnPower>();
        foreach (var reference in allowed)
        {
            var read = SheetPowerReading.Read(state, sheet, reference, protection, armed, CyberneticsRules.Body(state, character));
            if (!read.IsSuccess)
                return Result<OwnPower[]>.Fail("not_found");
            own.Add(new(character, SheetPowerReading.Version, reference, [.. read.Value!.Dimensions.Select(item => new OwnPowerDimension(item.Measure, item.Index))]));
        }
        return Result<OwnPower[]>.Success([.. own]);
    }

    // Os números da defesa moram no perfil do encontro em andamento. Fora dele, a peça vestida existe e a conta não sabe quanto ela vale.
    private static SheetProtection Protection(CampaignState state, Guid character)
    {
        if ((state.Encounters ?? []).LastOrDefault(encounter => !encounter.Ended && encounter.Participants.Any(item => item.Profile.CharacterId == character)) is { } encounter)
        {
            var profile = encounter.Participants.Last(item => item.Profile.CharacterId == character).Profile;
            return decimal.Truncate(profile.DefenseBonus) == profile.DefenseBonus && decimal.Truncate(profile.BlockBonus) == profile.BlockBonus
                && Math.Abs(profile.DefenseBonus) <= int.MaxValue && Math.Abs(profile.BlockBonus) <= int.MaxValue
                ? new(new(profile.Armor, (int)profile.DefenseBonus, (int)profile.BlockBonus)) : new(ArmorUnknown: true);
        }
        return new(ArmorUnknown: Wears(state, character, ItemKind.Armor), ShieldUnknown: Wears(state, character, ItemKind.Shield));
    }

    private static bool Armed(CampaignState state, Guid character) => Wears(state, character, ItemKind.Weapon);

    private static bool Wears(CampaignState state, Guid character, ItemKind kind) => (state.Assets?.Items ?? []).Any(item => item.OwnerCharacterId == character && item.Slot is not null
        && item.Destroyed != true && state.Assets!.Catalog?.Items?.Any(model => model.Id == item.ModelId && model.Version == item.ModelVersion && model.Kind == kind) == true);
}
