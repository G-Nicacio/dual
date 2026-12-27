using Dualidade.Domain;

namespace Dualidade.Rules;

// Cadastro e cirurgia fora do combate. Cada comando devolve o estado inteiro ou um erro, sem meia instalação.
public static class CyberneticsEngine
{
    private static Result<CampaignState> Fail(string error) => Result<CampaignState>.Fail(error);
    private static Result<CampaignState> Ok(CampaignState state) => Result<CampaignState>.Success(state);
    private static bool Text(string? value, int maximum = 100, bool required = true) => AssetCatalogRules.Text(value, maximum, required);

    public static Result<CampaignState> Apply(CampaignState state, Guid commandId, CyberChange c)
    {
        if (!Text(c.Reason, 1000)) return Fail("reason_required");
        if (!Enum.IsDefined(c.Action)) return Fail("invalid_cyber_command");
        var cyber = state.Cybernetics ?? new(new());
        if (c.Action == CyberAction.Import)
        {
            var merged = CyberneticsRules.Merge(cyber.Catalog, c.Catalog ?? new());
            return merged.IsSuccess ? Ok(state with { Cybernetics = cyber with { Catalog = merged.Value! } }) : Fail(merged.Error!);
        }
        if (c.Action == CyberAction.Configure)
            return c.Settings is { EnergyPerCharge: > 0 and <= 1_000_000, RecoveryPerMinute: >= 0 and <= 1 } settings
                && (settings.MasteryReduction is not { } r || r.Length == 6 && r.All(x => x is >= 0 and < 1) && r.SequenceEqual(r.Order())) ? Ok(state with { Cybernetics = cyber with { Settings = settings } }) : Fail("cyber_settings_invalid");
        if (state.Characters.FirstOrDefault(x => x.Id == c.CharacterId) is not { Sheet: { } sheet } character) return Fail("sheet_not_initialized");
        // Mexer no corpo no meio de uma rodada mudaria um golpe já declarado.
        if (CyberneticsRules.Fight(state, character.Id) is not null) return Fail("cyber_in_combat");
        state = state with { Cybernetics = cyber };
        return c.Action switch
        {
            CyberAction.InstallSystem => System(state, commandId, c, character.Id, sheet),
            CyberAction.InstallImplant => Implant(state, commandId, c, character.Id),
            _ => CyberneticsRules.Body(state, character.Id) is { } body ? Change(state, c, body, sheet) : Fail("cyber_system_required")
        };
    }

    // Demônio e Deusa puros e quem usa técnica inata não têm onde instalar. Origem que a fonte não fechou depende do mestre dizer sim.
    public static string? Eligibility(CampaignState state, SheetState sheet, bool approved)
    {
        if (sheet.RacialIdentity?.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess) return "cyber_origin_incompatible";
        if (sheet.ManagedAccess?.Innate ?? sheet.Secrets.Access?.Innate ?? false) return "cyber_innate_active";
        return sheet.RacialIdentity?.Origin is RacialOrigin.Hybrid or RacialOrigin.Profane && !approved ? "cyber_origin_requires_gm" : null;
    }
    private static CyberModel? Find(CampaignState state, CyberChange c, CyberKind kind) =>
        (state.Cybernetics!.Catalog.Models ?? []).FirstOrDefault(m => m.Id == c.ModelId && m.Version == c.ModelVersion && m.Kind == kind && m.Verified);
    // Instalar a partir de uma peça da mochila gasta a peça, da mesma raridade que está na etiqueta.
    private static Result<CampaignState> Consume(CampaignState state, Guid commandId, CyberChange c, CyberModel model, Guid character)
    {
        if (c.ItemId is null) return Ok(state);
        var item = (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == c.ItemId && i.OwnerCharacterId == character && i.Quantity > 0 && !InventoryRules.IsDestroyed(i));
        if (item is null || model.ItemModelId is null || !item.ModelId.StartsWith(model.ItemModelId, StringComparison.Ordinal)
            || (state.Assets!.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion)?.Rarity != c.Rarity) return Fail("cyber_item_incompatible");
        return AssetEngine.Apply(state, commandId, new(AssetAction.ConsumeItem, Id: item.Id, Reason: c.Reason), DateTimeOffset.UnixEpoch);
    }
    private static Result<CampaignState> System(CampaignState state, Guid commandId, CyberChange c, Guid id, SheetState sheet)
    {
        if (Find(state, c, CyberKind.OperatingSystem) is not { } model || !model.Rarities.Contains(c.Rarity)) return Fail("cyber_model_unknown");
        if (Eligibility(state, sheet, c.ApproveOrigin) is { } refusal) return Fail(refusal);
        if (!Text(c.Manufacturer ?? "", 200, false) || !Text(c.Provenance ?? "", 1000, false) || !Enum.IsDefined(c.Condition)) return Fail("invalid_cyber_command");
        var old = CyberneticsRules.Body(state, id); var unit = new CyberUnit(commandId.ToString("N"), model.Id, model.Version, c.Rarity, 1, c.Condition, null, c.Manufacturer, c.Provenance);
        unit = unit with { Integrity = CyberneticsRules.IntegrityMaximum(state, unit) };
        if (model.Slots is { } slots && model.Architecture == CyberArchitecture.Intrusion)
        {
            var drawn = Quickhacks.Draw(state.Cybernetics!.Catalog, slots, $"{state.Id:N}|{unit.Id}", _ => true); if (!drawn.IsSuccess) return Fail(drawn.Error!);
            unit = unit with { Quickhacks = drawn.Value };
        }
        // Trocar por um sistema menor não arranca implante de ninguém: primeiro remove, depois troca.
        if (CyberneticsRules.IntegrationUsed(state, unit, old?.Implants ?? []) > CyberneticsRules.IntegrationMaximum(state, unit)) return Fail("cyber_capacity_short");
        var consumed = Consume(state, commandId, c, model, id); if (!consumed.IsSuccess) return consumed;
        state = consumed.Value!;
        var body = new CyberBody(id, unit, old?.Implants, RevealedTo: null) { }; var maximum = CyberneticsRules.ChargeMaximum(state, body);
        // O primeiro sistema sai carregado. A troca leva só a carga que já existia.
        body = body with { Charge = old is null ? maximum : Math.Min(old.Charge, maximum) };
        return Ok(state with { Cybernetics = state.Cybernetics! with { Bodies = [.. (state.Cybernetics.Bodies ?? []).Where(b => b.CharacterId != id), body] } });
    }
    private static Result<CampaignState> Implant(CampaignState state, Guid commandId, CyberChange c, Guid id)
    {
        if (CyberneticsRules.Body(state, id) is not { } body) return Fail("cyber_system_required");
        if (Find(state, c, CyberKind.Implant) is not { } model || !model.Rarities.Contains(c.Rarity)) return Fail("cyber_model_unknown");
        if (!Text(c.Manufacturer ?? "", 200, false) || !Text(c.Provenance ?? "", 1000, false) || !Enum.IsDefined(c.Condition)) return Fail("invalid_cyber_command");
        if ((body.Implants ?? []).Length >= 100) return Fail("cyber_capacity_short");
        if ((body.Implants ?? []).Any(i => i.ModelId == model.Id || (CyberneticsRules.Model(state, i).Occupies ?? []).Intersect(model.Occupies ?? []).Any())) return Fail("cyber_place_occupied");
        var unit = new CyberUnit(commandId.ToString("N"), model.Id, model.Version, c.Rarity, 1, c.Condition, null, c.Manufacturer, c.Provenance);
        unit = unit with { Integrity = CyberneticsRules.IntegrityMaximum(state, unit) };
        if (CyberneticsRules.IntegrationUsed(state, body.System, [.. body.Implants ?? [], unit]) > CyberneticsRules.IntegrationMaximum(state, body.System)) return Fail("cyber_capacity_short");
        var consumed = Consume(state, commandId, c, model, id);
        return consumed.IsSuccess ? Ok(CyberneticsRules.Store(consumed.Value!, body with { Implants = [.. body.Implants ?? [], unit] })) : consumed;
    }
    private static Result<CampaignState> Change(CampaignState state, CyberChange c, CyberBody body, SheetState sheet)
    {
        var unit = CyberneticsRules.Units(body).FirstOrDefault(u => u.Id == c.UnitId);
        CampaignState With(CyberUnit next) => CyberneticsRules.Store(state, next.Id == body.System.Id ? body with { System = next } : body with { Implants = body.Implants!.Select(i => i.Id == next.Id ? next : i).ToArray() });
        switch (c.Action)
        {
            case CyberAction.RemoveImplant:
                return unit is null || unit.Id == body.System.Id ? Fail("cyber_unit_unknown") : Ok(CyberneticsRules.Store(state, body with { Implants = body.Implants!.Where(i => i.Id != unit.Id).ToArray() }));
            case CyberAction.SetCharge:
                return c.Amount is { } amount && amount >= 0 && amount <= CyberneticsRules.ChargeMaximum(state, body) ? Ok(CyberneticsRules.Store(state, body with { Charge = amount })) : Fail("cyber_charge_invalid");
            case CyberAction.Recharge:
                return Ok(CyberneticsRules.Store(state, body with { Charge = CyberneticsRules.ChargeMaximum(state, body), Mind = body.Mind is { } m ? m with { Charge = m.MaximumCharge } : null }));
            case CyberAction.SetIntegrity:
                return unit is not null && c.Amount is { } integrity && integrity >= 0 && integrity <= CyberneticsRules.IntegrityMaximum(state, unit) ? Ok(With(unit with { Integrity = integrity })) : Fail("cyber_integrity_invalid");
            case CyberAction.AddDefect:
                {
                    var defect = (state.Cybernetics!.Catalog.Defects ?? []).LastOrDefault(d => d.Id == c.DefectId);
                    if (unit is null || defect is null || defect.Architecture is { } only && CyberneticsRules.Model(state, unit).Architecture != only) return Fail("cyber_defect_incompatible");
                    if ((unit.Defects ?? []).Any(d => d.DefectId == defect.Id)) return Fail("cyber_defect_repeated");
                    var next = With(unit with { Defects = [.. unit.Defects ?? [], new(defect.Id, defect.Version)] }); var after = CyberneticsRules.Body(next, body.CharacterId)!;
                    return CyberneticsRules.IntegrationUsed(next, after.System, after.Implants ?? []) > CyberneticsRules.IntegrationMaximum(next, after.System) ? Fail("cyber_capacity_short") : Ok(next);
                }
            case CyberAction.RemoveDefect:
            case CyberAction.RevealDefect:
                if (unit is null || !(unit.Defects ?? []).Any(d => d.DefectId == c.DefectId)) return Fail("cyber_defect_unknown");
                return Ok(With(unit with
                {
                    Defects = c.Action == CyberAction.RemoveDefect ? unit.Defects!.Where(d => d.DefectId != c.DefectId).ToArray() is { Length: > 0 } left ? left : null
                    : unit.Defects!.Select(d => d.DefectId == c.DefectId ? d with { Known = true } : d).ToArray()
                }));
            case CyberAction.LearnQuickhack: return Learn(state, c, body);
            case CyberAction.SetMind: return Mind(state, c, body);
            case CyberAction.Use:
                {
                    // Fora de combate a operação é narrativa: paga a carga inteira e o mestre conta o que acontece.
                    if (!CyberneticsRules.SystemWorks(state, body, null)) return Fail("cyber_unavailable");
                    var readings = CyberneticsRules.Read(state, body, null); decimal charge;
                    if (unit is not null && CyberneticsRules.Model(state, unit) is { Activation: { } activation } model && CyberneticsRules.UnitWorks(state, body, unit, null))
                        charge = CyberneticsRules.Cost(state, sheet, readings, activation.Charge, CyberneticsCombat.Specific(model));
                    else if ((body.System.Quickhacks ?? []).Any(h => h.Id == c.UnitId))
                        charge = CyberneticsRules.Cost(state, sheet, readings, state.Cybernetics!.Catalog.Quickhacks!.Last(h => h.Id == c.UnitId).Charge, CyberPropertyKind.QuickhackCost);
                    else return Fail("cyber_unavailable");
                    var paid = CyberneticsRules.Pay(state, sheet, body, charge, c.PayWithEnergy); if (!paid.IsSuccess) return Fail(paid.Error!);
                    state = CyberneticsRules.Store(state, paid.Value.Body);
                    return Ok(state with { Characters = state.Characters.Select(x => x.Id == body.CharacterId ? x with { Sheet = paid.Value.Sheet } : x).ToList() });
                }
            default: return Fail("invalid_cyber_command");
        }
    }
    private static bool Known(CampaignState state, DefinitionPin[]? pins) => (pins ?? []).All(p => p is not null && (state.Cybernetics!.Catalog.Quickhacks ?? []).Any(h => h.Id == p.Id && h.Version == p.Version && h.Verified))
        && (pins ?? []).Select(p => p.Id).Distinct().Count() == (pins ?? []).Length;
    // Biblioteca escrita à mão pelo mestre: a exceção dele, fora do sorteio.
    private static Result<CampaignState> Learn(CampaignState state, CyberChange c, CyberBody body) =>
        CyberneticsRules.Model(state, body.System).Architecture == CyberArchitecture.Intrusion && c.Quickhacks is not null && Known(state, c.Quickhacks)
            ? Ok(CyberneticsRules.Store(state, body with { System = body.System with { Quickhacks = c.Quickhacks } })) : Fail("cyber_quickhack_invalid");
    private static Result<CampaignState> Mind(CampaignState state, CyberChange c, CyberBody body)
    {
        if (c.Mind is null) return Ok(CyberneticsRules.Store(state, body with { Mind = null }));
        var m = c.Mind; var model = CyberneticsRules.Model(state, body.System); var slots = model.Slots;
        if (!model.Mind || !Text(m.Name) || !Text(m.Personality ?? "", 2000, false) || m.Intelligence is not (> 0 and <= 100000) || m.Precision is not (> 0 and <= 100000) || m.Will is not (> 0 and <= 100000)
            || m.MaximumIntegrity is not (> 0 and <= 1_000_000) || m.Integrity < 0 || m.Integrity > m.MaximumIntegrity || m.MaximumCharge is not (>= 0 and <= 10000) || m.Charge < 0 || m.Charge > m.MaximumCharge
            || (m.Capabilities ?? []).Length > 20 || (m.Capabilities ?? []).Any(x => !Text(x, 200)) || !Known(state, m.Quickhacks)) return Fail("cyber_mind_invalid");
        var hacks = (m.Quickhacks ?? []).Select(p => state.Cybernetics!.Catalog.Quickhacks!.First(h => h.Id == p.Id && h.Version == p.Version)).ToArray();
        // Vaga é limite, não obrigação; e o que a mente não pode executar nem entra na biblioteca dela.
        return hacks.Count(h => h.Tier == 2) > (slots?.Rare ?? 0) || hacks.Count(h => h.Tier == 3) > (slots?.Epic ?? 0) || hacks.Count(h => h.Tier == 4) > (slots?.Legendary ?? 0) || hacks.Any(h => !Quickhacks.Allowed(m, h))
            ? Fail("cyber_mind_library_invalid") : Ok(CyberneticsRules.Store(state, body with { Mind = m }));
    }

    // ---- O que cada pessoa vê

    // Mestre vê tudo; quem controla vê o próprio corpo, sem defeito ainda não diagnosticado. O resto só existe para quem escaneou.
    public static CyberneticsView? Project(CampaignState state, bool gm, Func<Guid, bool> own)
    {
        if (state.Cybernetics is not { } cyber) return null;
        var bodies = (cyber.Bodies ?? []).Where(b => (gm || own(b.CharacterId)) && state.Characters.FirstOrDefault(c => c.Id == b.CharacterId)?.Sheet is not null).Select(b => View(state, b, gm)).ToArray();
        var scanned = gm ? [] : (cyber.Bodies ?? []).Where(b => !own(b.CharacterId) && (b.RevealedTo ?? []).Any(own))
            .Select(b => new CyberSightView(b.CharacterId, CyberneticsRules.Model(state, b.System).Name, [.. (b.Implants ?? []).Select(i => $"{i.Id}|{CyberneticsRules.Model(state, i).Name}")])).ToArray();
        return !gm && bodies.Length == 0 && scanned.Length == 0 ? null : new(bodies, scanned, gm ? cyber.Catalog : null, gm ? cyber.Settings ?? new() : null);
    }
    private static CyberBodyView View(CampaignState state, CyberBody body, bool gm)
    {
        var sheet = CombatValidation.Sheet(state, body.CharacterId); var e = CyberneticsRules.Fight(state, body.CharacterId); var system = CyberneticsRules.Model(state, body.System);
        CyberUnitView Unit(CyberUnit u)
        {
            var model = CyberneticsRules.Model(state, u);
            return new(u.Id, model.Name, u.Rarity, model.Kind == CyberKind.Implant ? model.Integration : 0, u.Integrity, CyberneticsRules.IntegrityMaximum(state, u), CyberneticsRules.UnitWorks(state, body, u, e), model.Description,
                [.. model.Properties.Select(Describe)], [.. (u.Defects ?? []).Where(d => gm || d.Known).Select(d => (state.Cybernetics!.Catalog.Defects!.First(x => x.Id == d.DefectId && x.Version == d.DefectVersion).Name) + (gm && !d.Known ? " (oculto)" : ""))],
                u.Condition, u.Manufacturer, gm ? u.Provenance : null);
        }
        return new(body.CharacterId, system.Architecture!.Value, Unit(body.System), [.. (body.Implants ?? []).Select(Unit)], body.Charge, CyberneticsRules.ChargeMaximum(state, body),
            CyberneticsRules.IntegrationUsed(state, body.System, body.Implants ?? []), CyberneticsRules.IntegrationMaximum(state, body.System), CyberneticsRules.Rank(sheet), CyberneticsRules.Reduction(state, sheet),
            CyberneticsRules.Rank(sheet) >= ConventionalMasteryRules.Master, CyberneticsCombat.Options(state, e, body), [.. (body.Effects ?? []).Where(x => CyberneticsRules.Now(x, e)).Select(x => $"{x.Name}: {Describe(x.Property)}")], body.Mind);
    }
    private static string Skill(string id) => id switch
    {
        "athletics" => "Atletismo",
        "acrobatics" => "Acrobacia",
        "stealth" => "Furtividade",
        "sleight-of-hand" => "Prestidigitação",
        "reflexes" => "Reflexos",
        "instinct" => "Instinto",
        "perception" => "Percepção",
        "investigation" => "Investigação",
        "insight" => "Intuição",
        "medicine" => "Medicina",
        "knowledge" => "Conhecimento",
        "manipulation" => "Manipulação",
        "persuasion" => "Persuasão",
        "deception" => "Enganação",
        "intimidation" => "Intimidação",
        "performance" => "Atuação",
        _ => id
    };
    public static string Describe(CyberProperty p)
    {
        static string Number(decimal value) => value.ToString("0.##", global::System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        static string Percent(decimal value) => (value > 0 ? "+" : "") + Number(value * 100) + "%"; static string Plain(decimal value) => (value > 0 ? "+" : "") + Number(value);
        var main = p.Kind switch
        {
            CyberPropertyKind.Narrative => p.Text!,
            CyberPropertyKind.AttributeFraction => $"{Percent(p.Value)} de {(p.Attribute is { } a ? CyberneticsCombat.Label(a) : "atributo à escolha")} base{(p.Cap is { } cap ? $", até {Number(cap)}" : "")}",
            CyberPropertyKind.EffectiveAttributeFraction => $"{Percent(p.Value)} de {CyberneticsCombat.Label(p.Attribute!.Value)} efetiva{(p.Cap is { } cap ? $", até {Number(cap)}" : "")}",
            CyberPropertyKind.Accuracy => $"{Plain(p.Value)} em ataque físico",
            CyberPropertyKind.CriticalMargin => $"{Plain(p.Value)} de margem crítica",
            CyberPropertyKind.GuaranteedCritical => "todo acerto físico é crítico",
            CyberPropertyKind.CriticalDamage => $"{Percent(p.Value)} de dano físico em crítico",
            CyberPropertyKind.PhysicalDamage => $"{Percent(p.Value)} de dano físico",
            CyberPropertyKind.AimedRelief => $"-{Number(p.Value * 100)}% da penalidade de ataque direcionado",
            CyberPropertyKind.PhysicalReduction => $"-{Number(p.Value * 100)}% do dano físico que passa das defesas{(p.Form == PhysicalForm.Blunt ? ", só contundente" : p.Form is null ? "" : ", só uma forma")}",
            CyberPropertyKind.SkillBonus => $"{Plain(p.Value)} em {Skill(p.SkillId!)}",
            CyberPropertyKind.DefenseBonus => $"{Plain(p.Value)} de defesa",
            CyberPropertyKind.MovementFraction => $"{Percent(p.Value)} de deslocamento",
            CyberPropertyKind.MovementMultiplier => $"deslocamento ×{Number(p.Value)}",
            CyberPropertyKind.LeapMultiplier => $"salto de até {Number(p.Value)}× o deslocamento",
            CyberPropertyKind.CarryFraction => $"{Percent(p.Value)} de carga transportada",
            CyberPropertyKind.ForcedMovementReduction => $"-{Number(p.Value * 100)}% de deslocamento forçado",
            CyberPropertyKind.MainActions => $"{Plain(p.Value)} ação principal",
            CyberPropertyKind.BonusActions => $"{Plain(p.Value)} ação bônus",
            CyberPropertyKind.MovementActions => $"{Plain(p.Value)} movimento",
            CyberPropertyKind.Reactions => $"{Plain(p.Value)} reação",
            CyberPropertyKind.HealFraction => $"recupera {Number(p.Value * 100)}% do HP máximo",
            CyberPropertyKind.IntegrationFraction => $"{Percent(p.Value)} de capacidade de integração",
            CyberPropertyKind.IntegrationMultiplier => $"capacidade de integração ×{Number(p.Value)}",
            CyberPropertyKind.IntegrationCost => $"{Percent(p.Value)} no espaço dos implantes",
            CyberPropertyKind.ChargeMaximum => $"{Plain(p.Value)} de carga máxima",
            CyberPropertyKind.ChargePerTurn => $"{Plain(p.Value)} de carga ao fim do turno, sem nada sustentado",
            CyberPropertyKind.SystemCost => $"{Percent(p.Value)} no custo de carga",
            CyberPropertyKind.ImplantCost => $"{Percent(p.Value)} no custo dos implantes",
            CyberPropertyKind.QuickhackCost => $"{Percent(p.Value)} no custo de Quickhacks",
            CyberPropertyKind.QuickhackCooldown => $"{Plain(p.Value)} rodada de recarga em Quickhacks",
            CyberPropertyKind.AmplifyPassive => $"{Percent(p.Value)} nos efeitos passivos ampliáveis",
            CyberPropertyKind.AmplifyActive => $"{Percent(p.Value)} nos efeitos ativos ampliáveis",
            CyberPropertyKind.DigitalAttack => $"{Plain(p.Value)} em intrusão",
            CyberPropertyKind.DigitalDefense => $"{Plain(p.Value)} de defesa digital",
            CyberPropertyKind.DigitalDefenseAfterHack => $"{Plain(p.Value)} de defesa digital depois de sofrer uma operação",
            CyberPropertyKind.HackBacklash => $"falhar numa operação ofensiva causa {Number(p.Value * 100)}% do HP máximo",
            CyberPropertyKind.WeaponWear => $"{Percent(p.Value)} de desgaste das armas",
            CyberPropertyKind.Incapacitated => "incapacitado por uma rodada",
            CyberPropertyKind.SystemDisabled => "sistema desligado",
            CyberPropertyKind.ImplantDisabled => "implante desligado",
            CyberPropertyKind.ImplantActivationBlocked => "não pode ativar implantes",
            _ => $"{Plain(p.Value)} contra rastreamento"
        };
        var when = p.Phase switch { CyberPhase.Active => "ativo: ", CyberPhase.AfterEnd => "ao encerrar: ", CyberPhase.AfterFull => "na duração máxima: ", _ => "" };
        return when + main + (p.Kind != CyberPropertyKind.Narrative && p.Text is { } text ? $" ({text})" : "");
    }
}
