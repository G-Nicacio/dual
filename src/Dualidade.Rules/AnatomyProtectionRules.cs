using System.Globalization;
using System.Text;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Proteção instintiva (norma, seção de anatomia; decisão do diretor em 25/12/2026): a cada golpe que vá ferir
// uma região, quem controla o alvo escolhe um membro funcional para pôr na frente ou deixa passar. O teste
// d20+MOD(VEL)+Reflexos só é rolado depois da escolha. Não consome reação, não muda o HP e não é recursivo.
public static class AnatomyProtectionRules
{
    // Cabeça e tronco nunca servem de escudo, em qualquer das grafias usadas nas fichas.
    private static readonly string[] Core = ["head", "neck", "torso", "chest", "abdomen", "cabeca", "pescoco", "tronco", "torax", "peito", "abdome"];
    private static string Plain(string text) => new(text.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    public static bool CoreRegion(string id) => Core.Any(core => Plain(id).Contains(core, StringComparison.OrdinalIgnoreCase));
    public static bool Limb(AnatomyRegion region) => !region.Neurological
        && !Core.Any(core => Plain(region.Id).Contains(core, StringComparison.OrdinalIgnoreCase) || Plain(region.Name).Contains(core, StringComparison.OrdinalIgnoreCase));

    public static AnatomyProtectionOption[] Options(Participant defender, string region) => (defender.Anatomy ?? [])
        .Where(r => r.Functional && r.Id != region && Limb(r)).Select(r => new AnatomyProtectionOption(r.Id, r.Name, r.Severity)).ToArray();

    // Avaliado no impacto, antes do HP: quem cai com este golpe ainda pôde tentar se proteger.
    public static bool CanAttempt(CombatSession s, Guid defender, Guid attacker, string region)
    {
        var target = s.Participant(defender); var sheet = s.Sheet(defender);
        return target.Profile.AnatomyProtection && CombatValidation.Living(sheet) && !CombatValidation.Restricted(target, ActionRestriction.Body)
            && CombatMath.Available(sheet, AttributeKind.Speed) && Options(target, region).Length > 0
            && StrahlMasterRules.Perceived(s.State, s.Encounter, defender, attacker);
    }
    public static decimal Bonus(SheetState sheet) => CombatMath.Mod(sheet, AttributeKind.Speed) + CombatMath.Skill(sheet, "reflexes");

    public static Result<bool> Validate(Encounter e, CombatChange c)
    {
        if (e.AnatomyProtections is not [var w, ..] || c.AnatomyWindowId != w.Id || c.ActorId != w.DefenderId) return Result<bool>.Fail("anatomy_protection_unavailable");
        if (c != new CombatChange(CombatAction.ResolveAnatomyProtection, Reason: c.Reason, EncounterId: c.EncounterId, ActorId: c.ActorId,
            RegionId: c.RegionId, PhysicalRolls: c.PhysicalRolls, AnatomyWindowId: c.AnatomyWindowId)) return Result<bool>.Fail("invalid_combat_command");
        return c.RegionId is null || Options(e.Participants.Single(p => p.Profile.CharacterId == w.DefenderId), w.RegionId).Any(o => o.Id == c.RegionId)
            ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_protection_region");
    }
    public static void Settle(CombatSession s, AnatomyProtectionWindow window, bool protectable)
    {
        if (protectable) Open(s, window); else Wound(s, window, window.RegionId);
    }
    private static void Open(CombatSession s, AnatomyProtectionWindow window)
    {
        // Morto pelo próprio golpe não escolhe: o ferimento fica onde acertou.
        if (s.Sheet(window.DefenderId).Resources!.Health!.Life == LifeState.Dead) { Wound(s, window, window.RegionId); return; }
        s.Encounter = s.Encounter with { AnatomyProtections = [.. s.Encounter.AnatomyProtections ?? [], window] };
        s.Event("anatomy_protection_window", window.AttackerId, window.DefenderId, "Ferimento aguarda a escolha de quem foi atingido.", new(0, s.CommandId, s.Time, "", RegionId: window.RegionId));
    }
    public static void Respond(CombatSession s, CombatChange c)
    {
        s.Require(Validate(s.Encounter, c)); var w = s.Encounter.AnatomyProtections![0];
        if (c.RegionId is not { } limb)
        {
            Wound(s, w, w.RegionId);
            s.Event("anatomy_protection_declined", w.DefenderId, w.AttackerId, "Escolheu não proteger.", new(0, s.CommandId, s.Time, "", RegionId: w.RegionId));
        }
        else
        {
            var start = s.Dice.Rolls.Count; var natural = s.Dice.Draw(20); natural = GuardTalents.Retry(s, w.DefenderId, natural, natural + w.Bonus >= w.Difficulty, TalentEffectKind.ReflexRetry, "Corpo fantasma: o teste de Reflexos foi rolado de novo.");
            // Dado contra número já definido: igualar basta, como nos demais testes contra CD.
            var held = natural + w.Bonus >= w.Difficulty;
            if (!held || w.Penetrates) Wound(s, w, w.RegionId);
            if (held) Wound(s, w, limb);
            s.Event(held ? "anatomy_protected" : "anatomy_protection_failed", w.DefenderId, w.AttackerId, held ? "Membro posto na frente do golpe." : "Não deu tempo de proteger.",
                new(0, s.CommandId, s.Time, "", Rolls: s.Dice.Rolls.Skip(start).ToArray(), Natural: natural, AttackTotal: natural + w.Bonus, RegionId: held ? limb : w.RegionId, AnatomyProtected: held));
        }
        var rest = s.Encounter.AnatomyProtections!.Skip(1).ToList();
        // Um ferimento anterior da mesma salva pode ter inutilizado o último membro que restava.
        while (rest is [var next, ..] && Options(s.Participant(next.DefenderId), next.RegionId).Length == 0) { Wound(s, next, next.RegionId); rest.RemoveAt(0); }
        s.Encounter = s.Encounter with { AnatomyProtections = rest.Count == 0 ? null : rest.ToArray() };
    }
    public static int Severity(decimal damage, decimal maximum, bool aimed) =>
        damage <= maximum * (aimed ? .25m : .5m) ? 0 : damage > maximum ? 3 : damage > maximum * .75m ? 2 : 1;
    public static void Wound(CombatSession s, AnatomyProtectionWindow w, string region)
    {
        var sheet = s.Sheet(w.DefenderId);
        if (sheet.Resources!.Health!.Frozen)
        {
            var queued = TrwanieRules.AttachAnatomy(sheet, w.ImpactId, new(region, w.Severity, w.Aimed, w.MaximumAtImpact));
            if (!queued.IsSuccess) throw new InvalidOperationException(queued.Error); s.SetSheet(w.DefenderId, queued.Value!); return;
        }
        // Ferimento de um impacto que ficou na dívida descartada pela quebra da Auréola some com ela.
        if ((sheet.Resources.Health.TrwanieSettlements ?? []).Any(t => t.Discarded && t.Impacts.Any(i => i.Id == w.ImpactId))) return;
        // Pior condição prevalece também no registro de saúde, não só na anatomia do encontro.
        var severity = Math.Max(w.Severity, (s.Participant(w.DefenderId).Anatomy ?? []).FirstOrDefault(r => r.Id == region)?.Severity ?? 0);
        s.SetParticipant(w.DefenderId, p => p with { Anatomy = (p.Anatomy ?? []).Select(r => r.Id == region ? r with { Severity = severity, Functional = r.Functional && severity < 2 } : r).ToArray() });
        var result = HealthRules.Apply(sheet, new(HealthAction.RecordInjury, Injury: new("combat:" + region, region, severity == 3 ? "destruída" : severity == 2 ? "incapacitada" : "comprometida")), "injury", s.Time);
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error); s.SetSheet(w.DefenderId, result.Value!);
    }
}
