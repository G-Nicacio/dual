namespace Dualidade.Domain;

public enum CombatAction { Create, Start, Attack, React, EndTurn, Move, Stance, Dash, Disengage, Help, Maneuver, Heal, AddCondition, RemoveCondition, ExtraTurn, Delay, End, CancelPending, ResolveRecovery, Interact, StandUp, AllocatePassive, ContinueRound, ActivateAscension, DeactivateAscension, GrantResurgence, DamageResurgenceIntegrity, AssistAwakening, DeclareStrahlSalvo, DeclareStrahlVariant, ActivateHartowanie, DeactivateHartowanie, ActivateTrwanie, DeactivateTrwanie, ActivateReactiveTrwanie, ChooseDivineMaintenance, Regenerate, ResolveRegeneration, UseRacialCapability, ResolveRacialInterruption, ResolveAnatomyProtection, Reload, InterceptAttack, InterruptShot, ActivatePerk, ActivateCyber, EndCyber, Aim, Challenge, ResolveDamageReroll, GuardAlly, Watch, Analyze, Hide, StrikeObject, Blast }
// Como se paga a mira: ação bônus, o movimento que resta ou o uso gratuito depois de se mover.
public enum AimPayment { Bonus, Movement, AfterMove }
public enum ArmorKind { None, Light, Medium, Heavy }
public enum DefenseChoice { None, Dodge, Block, Parry, HalfBlock, Strength, Speed, Precision, Opportunity }
public enum ManeuverKind { Grapple, Trip, Push, Pull, Disarm, Feint, Immobilize, Escape, Throw }
public enum DamageType { Physical, Solar, Cursed, Radiant, Primordial, Other }
public enum CombatCost { Main, Bonus, Free }
public enum TickUnit { TargetTurn, GlobalRound }
public enum ConditionNature { Unspecified, BodilyConsequence, Neurological, Mental, Spiritual, ExternalRestraint }
[Flags] public enum ActionRestriction { None = 0, Main = 1, Bonus = 2, Movement = 4, Reaction = 8, Body = 16, Speech = 32 }
public sealed record Position3(decimal X, decimal Y = 0, decimal Z = 0);
public sealed record DamageTrait(DamageType Type, bool Immune = false, bool Resistant = false, bool Vulnerable = false);
public sealed record DamageComponent(DamageType Type, decimal Amount, bool Blockable = true, bool Direct = true, HealingRestriction Restrictions = HealingRestriction.None, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool BypassesBarriers = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PhysicalForm? Form = null);
public sealed record MitigationPolicy(string Id, string Source, decimal Reduction = 0, DamageType? Type = null, bool DirectOnly = true,
    decimal? NullBelowAmount = null, decimal? NullBelowHpFraction = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] decimal FlatReduction = 0,
    // Com esta lista, a fração de cada parcela é a da forma dela; sem linha própria, a linha sem forma; sem nenhuma, zero.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ArmorReduction[]? ByForm = null);
public sealed record DamageResolution(decimal Gross, decimal Typed, decimal Blocked, decimal Mitigated, decimal Prevented, decimal Final,
    DamageComponent[] Components,
    // Quem retirou quanto em cada etapa. Prevented continua sendo bruto menos final.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PreventionStage[]? Stages = null);
public sealed record DefenseValues(decimal Passive, decimal Dodge, decimal Block, decimal Parry);
public sealed record AnatomyRegion(string Id, string Name, bool Functional = true, int Severity = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Neurological = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool TemporaryReconstruction = false);
public sealed record ConditionInstance(string Id, string DefinitionId, string Source, Guid? SourceCharacter = null, int Grade = 1,
    int Remaining = 1, TickUnit Unit = TickUnit.TargetTurn, bool Independent = false, bool TickOnExtraTurn = false,
    ActionRestriction Restrictions = ActionRestriction.None, decimal MovementMultiplier = 1, decimal PhysicalPenalty = 0,
    decimal PeriodicHpFraction = 0, DamageType PeriodicType = DamageType.Physical, bool KnownToController = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal? VoxPeriodicMagnitude = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] ConditionNature Nature = ConditionNature.Unspecified, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? RemoveAtTurnStart = null);
public sealed record CombatAttack(string Id, string Name, string Source, string Version, AttributeKind Attribute, DiceTerm[] Dice,
    DamageComponent[]? FixedDamage = null, string? WeaponId = null, string? MasteryId = null, decimal ReachMetres = 2,
    bool Melee = true, bool ParryCompatible = true, bool Blockable = true, bool EchoEligible = false, bool Area = false,
    string[]? EnergyPolicyIds = null, CombatCost Cost = CombatCost.Main, decimal AccuracyBonus = 0, string[]? RequiredRegions = null,
    bool AnatomyCompatible = false, bool PenetratesProtection = false, ConditionInstance[]? OnHitConditions = null,
    bool KnownToController = false, DamageType Type = DamageType.Physical, int MasteryRank = 0,
    bool RequiresAmmunition = false, string? AmmunitionItemId = null, bool RequiresBody = true, bool RequiresSpeech = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin? Strahl = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? StrahlAmplificationUses = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RecoveryOrigin? Recovery = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? Reflectable = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PhysicalForm? Form = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool TwoHanded = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] decimal DamageBonus = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] decimal ArmorPenetration = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] decimal ExtraDefensiveWear = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AccuracyRule[]? AccuracyRules = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? ImplantId = null,
    // Peça de vestir que reforça este golpe desarmado. Uma por golpe; os números são relidos do modelo a cada ataque.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? GearId = null,
    // A forma acima veio da peça, e esta é a do golpe sem ela. Quem grava é o servidor: sem a peça funcionando, a forma também vai embora.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool GearForm = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PhysicalForm? BareForm = null,
    // A munição deste disparo. O servidor preenche na hora do golpe.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AmmunitionEffect? Round = null);
public sealed record CombatHeal(string Id, string Name, string Source, decimal Amount, CombatCost Cost = CombatCost.Main,
    string[]? EnergyPolicyIds = null, HealingMethod Method = HealingMethod.Cure, decimal RangeMetres = 2, bool KnownToController = false, bool RequiresBody = true,
    // A maestria que esta cura usa. Sem ela, vale a da manifestação ligada à política de Energy; sem nenhuma das duas, a cura não treina nada.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? MasteryId = null);
public sealed record ManeuverApproval(ManeuverKind Kind, Guid TargetId, string Source);
public sealed record CombatProfile(Guid CharacterId, Position3 Position, string Source, CombatAttack[] Attacks, CombatHeal[]? Heals = null,
    ArmorKind Armor = ArmorKind.None, string? ArmorId = null, string? ShieldId = null, string? CounterAttackId = null,
    decimal DefenseBonus = 0, decimal BlockBonus = 0, decimal ParryBonus = 0, int ReactionCapacity = 1,
    bool ShieldMasterHalfBlock = false, bool ShieldExpert = false, bool AnatomyProtection = true,
    DamageTrait[]? Traits = null, MitigationPolicy[]? Mitigations = null, AnatomyRegion[]? Anatomy = null,
    string InitiativeSkill = "reflexes", string? PendingAllocationApproval = null, bool MortalPlane = true,
    decimal CriticalExtraResistance = 0, bool OpportunityOnEntry = false, bool ManualGeometryApproved = false,
    int? StanceNormalTurns = null, bool StanceTickOnExtraTurn = false, decimal? ThrowRangeMetres = null, string? Team = null,
    ManeuverApproval[]? ManeuverApprovals = null, decimal? ApprovedLoadMultiplier = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin[]? StrahlSalvos = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin[]? StrahlVariants = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin? Hartowanie = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin? Trwanie = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DefinitionPin? Regeneration = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DefinitionPin[]? RacialCapabilities = null);
public sealed record TurnState(Guid CharacterId, bool MainAvailable = true, bool BonusAvailable = true, decimal MovementRemaining = 0,
    bool Stance = false, bool Disengaging = false, bool Acted = false, bool Extra = false, bool FreeInteractionAvailable = true,
    decimal MovementSpent = 0, int MovementGrants = 0,
    // Alvo atingido por contundente de Mestre neste turno: uma tentativa gratuita de empurrar ou derrubar.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? ImpactOpening = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool ImpactUsed = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CrossbowOpening = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CrossbowFollowed = false,
    // Metros somados ou retirados por perks neste turno. Renunciar ao movimento zera o que resta, inclusive o de uma corrida posterior.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] decimal PerkMovement = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool MovementForfeited = false,
    // Ações além das normais neste turno. A normal é gasta primeiro; estas só depois.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int ExtraMain = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int ExtraBonus = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int ExtraMoves = 0,
    // Já atacou neste turno. Só é anotado para quem leva uma arma que favorece o primeiro ataque.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Struck = false,
    // Movimento gasto quando mirou. Diferente do atual, a mira já se perdeu.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? AimedAt = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool MovingShotTaken = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Position3? StartedAt = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool ImpulseTaken = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] StrikeMemory? LastStrike = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] HitMemory? LastHit = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool HeldTripUsed = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool FreeFeintUsed = false,
    // Os metros de perseguição saem uma vez por turno; quem resistiu à passagem não é testado de novo.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Pursued = false,
    // Acertou um ataque comum: vale para quem emenda um Vox curto.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool VoxOpening = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid[]? HeldPassages = null,
    // Metros devolvidos por derrubar ou derrotar alguém, uma vez por turno.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] decimal TalentMovement = 0);
public sealed record Participant(CombatProfile Profile, decimal Initiative = 0, int ReactionsUsed = 0,
    ConditionInstance[]? Conditions = null, AnatomyRegion[]? Anatomy = null, int DeathSuccesses = 0,
    int CrimsonRounds = 0, Guid? HelpedBy = null, Guid? FeintedBy = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? AwakeningAssist = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    HartowanieActive? Hartowanie = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    TrwanieActive? Trwanie = null,
    // Metros do último turno normal, só para quem tem um benefício que depende disso.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal? LastTurnMovement = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PerkCombatState? Perks = null,
    // Reações somadas ou perdidas enquanto a cibernética durar. O limite do perfil não muda.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int ExtraReactions = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool MindActed = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool MindReacted = false,
    // Maestrias usadas na luta, só no encontro que tem recompensa.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string[]? Practised = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentCombatState? Talents = null)
{
    [System.Text.Json.Serialization.JsonIgnore] public int ReactionLimit => Math.Max(0, Profile.ReactionCapacity + ExtraReactions);
}
// Missed, Pressed e Dodged ajudam quem as guarda contra Against. Broken e Covered atrapalham quem as guarda. Guard soma à própria CA passiva.
// Pierce atravessa parte do Bloqueio, Unanswered tira a defesa do próximo ataque e Slipped evita oportunidade daquele adversário.
public enum TalentOpeningKind { Missed, Pressed, Dodged, Broken, Covered, Guard, Crossed, Pierce, Unanswered, Slipped, Shielded, Suppressed }
public sealed record TalentOpening(TalentOpeningKind Kind, Guid Against, decimal Value,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int OwnTurnEnds = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? UntilTurnOf = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int Dice = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Persistent = false);
public sealed record UnarmedStrike(int Round, AttributeKind Attribute, bool Hit);
public sealed record TalentCombatState([property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentOpening[]? Openings = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] UnarmedStrike? Unarmed = null,
    // O adversário designado e quem foi atacado no turno atual e no anterior.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? Challenge = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DuelMemory? Duel = null,
    // A região vigiada até o próprio próximo turno e o disparo guardado para ela.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] VigilZone? Vigil = null);
public sealed record VigilZone(Position3 Center, string AttackId);
public sealed record DuelMemory(Guid[] Now, Guid[] Before);
public enum HeavyStrike { None, Heavy, Committed }
// Ataque adicional: com a segunda arma (gastando ação bônus ou não), nova tentativa depois de errar, sequência desarmada,
// varredura de Golpe Pesado (segundo alvo ou todos), ou a segunda arma dividida entre dois alvos.
public enum FollowStrike { None, SecondWeapon, SecondWeaponFree, SecondAttempt, Combo, Sweep, SweepAll, SplitFirst, SplitSecond, BurstFirst, BurstSecond }
public sealed record FollowOption(FollowStrike Kind, string[] AttackIds, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] HeavyStrike Heavy = HeavyStrike.None);
// Manobra aberta por talento: finta rápida ou livre, agarrar e derrubar depois do golpe desarmado, derrubar quem está agarrado,
// derrubar ou empurrar depois do Golpe Pesado, e o par agarrar e derrubar sem gastar ação.
public enum TalentManeuver { None, QuickFeint, FreeFeint, UnarmedGrapple, UnarmedTrip, HeldTrip, HeavyTrip, HeavyPush, SupremeGrapple, SupremeTrip, ImpactTrip }
// O que a finta concede: acerto, sair sem oportunidade do alvo, ou atravessar parte do Bloqueio.
public enum FeintUse { Accuracy, Slip, Pierce }
public sealed record ManeuverOption(TalentManeuver Kind, ManeuverKind Maneuver, Guid? Target = null);
// O último golpe do turno que acertou e as manobras que ele já abriu. Só é anotado para quem tem talento que usa.
public sealed record HitMemory(Guid Target, bool Unarmed = false, bool Heavy = false, bool Blocked = false, bool Grappled = false, bool Tripped = false, bool Pushed = false, bool Supreme = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Slammed = false);
// O último ataque comum do turno. Só é anotado para quem tem talento de ataque adicional.
public sealed record StrikeMemory(string AttackId, string? WeaponId, Guid Target, bool Hit, string Form, bool Sequence = false, bool Followed = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] HeavyStrike Heavy = HeavyStrike.None, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid[]? Struck = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Sweeping = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Splitting = false,
    // Pago, mas sem desfecho: evitado ou refletido não é acerto nem erro.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Unresolved = false,
    // A fração de dano da fonte que pagou este adicional, quando ela tem uso limitado.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? Share = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Burst = false);
public sealed record ActionPlan(string Id, Guid ActorId, Guid? TargetId = null, string? AttackId = null,
    ManeuverKind? Maneuver = null, Position3? Destination = null, string? RegionId = null, bool Counter = false, Position3? OpportunityPosition = null, AttributeKind? ManeuverAttribute = null, string? PaymentApproval = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool StrahlAmplified = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool StrahlReaction = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Interruption = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool UsePerk = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? CyberId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CyberEnergy = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] HeavyStrike Heavy = HeavyStrike.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] FollowStrike Follow = FollowStrike.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] TalentManeuver Talent = TalentManeuver.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] FeintUse Feint = FeintUse.Accuracy,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Unanswered = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Projected = false,
    // Quem se defende declara gastar o talento que corta pela metade o que passar do Bloqueio.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool HalveBlocked = false,
    // Quem bloqueia no lugar do alvo, gastando a própria reação.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? Guardian = null,
    // Fração do dano da arma, para o golpe que um talento concede pela metade.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? Share = null);
public sealed record StrahlSalvoDeclaration(DefinitionPin Definition, Guid[] Targets);
public sealed record PendingStrahlSalvo(Guid DeclarationId, StrahlSalvoDeclaration Declaration, bool Amplified, string PaymentApproval,
    DefenseChoice[] Choices, int BeamIndex);
public sealed record StrahlVariantDeclaration(DefinitionPin Definition, Guid? TargetId = null, Position3? Aim = null, string[]? DrainParcels = null);
public sealed record PendingStrahlVariant(Guid DeclarationId, StrahlVariantDeclaration Declaration, bool Amplified, string Approval,
    Guid[] Targets, DefenseChoice[] Choices, int TargetIndex);
public sealed record PendingResolution(ActionPlan Plan, Guid ReactorId, string Kind, Guid[]? ResolvedReactors = null, string[]? EligibleAttackIds = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool VoxReactionUsed = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PendingStrahlSalvo? StrahlSalvo = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PendingStrahlVariant? StrahlVariant = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool TrwanieReactionUsed = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialResponse? RacialResponse = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PaidReflectedAttack? ReflectedAttack = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialFormation? Formation = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid[]? ContactQueue = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ReactionPriority? Priority = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialResponse? Bastion = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialResponse? PrimaryRacial = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool PriorityCompleted = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PendingQuickhack? Quickhack = null);
public sealed record ReactionWindow(string Id, Guid ReactorId, Guid? ActorId, Guid? TargetId, string Kind, DefenseChoice[] Choices, string[]? EligibleAttackIds = null,
    bool TrwanieAvailable = false, bool TrwanieCommitted = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CanIntercept = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string[]? InterruptAttackIds = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CanAnchor = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CyberOption[]? CyberOptions = null,
    // A defesa é contra um disparo de interrupção; o golpe de quem responde continua guardado.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Interruption = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CanHalveBlocked = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CanGuard = false,
    // Metros que a Esquiva bem-sucedida deixa andar, e se a oportunidade admite a segunda arma.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? EvasiveStep = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CanStrikeTwice = false);
// Replay é o comando que chegou até a rolagem; ele é refeito inteiro com a escolha, pelos mesmos dados. Plan serve ao golpe que
// fecha um trajeto no mapa, cujo movimento já ficou valendo. Drawn e Unused guardam os dados físicos do mestre, usados e por usar.
public sealed record DamageRerollWindow(string Id, Guid ActorId, Guid TargetId, Guid CommandId, DiceRoll[] Rolls, decimal Total, bool[] Decisions,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CombatChange? Replay = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ActionPlan? Plan = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DiceRoll[]? Drawn = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DiceRoll[]? Unused = null);
public sealed record DamageRerollView(string Id, Guid ActorId, Guid? TargetId, DiceRoll[] Rolls, decimal Total, int Remaining);
public sealed record PendingRecovery(string Id, Guid CharacterId, decimal Amount, string Source);
public sealed record EncounterRevision(Guid ActorId, long Revision);
public sealed record CombatEvent(long Sequence, Guid CommandId, decimal At, string Kind, Guid? ActorId = null, Guid? TargetId = null,
    string Message = "", DiceRoll[]? Rolls = null, int? Natural = null, decimal? AttackTotal = null, bool Hit = false,
    bool Critical = false, bool Echo = false, int? EchoDie = null, DamageResolution? Damage = null,
    decimal Effective = 0, decimal Overkill = 0, string? RegionId = null, bool AnatomyProtected = false, bool PhysicalDice = false);
// O que valia para quem aprendeu quando a luta acabou. A aptidão que chega depois não refaz o passado com a ficha de hoje.
public sealed record LearningContext(decimal Intelligence, decimal Natural, decimal Novice, decimal Transfer);
public sealed record LearningOwed(Guid CharacterId, string MasteryId, int Level, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] LearningContext? Context = null);
public sealed record Encounter(string Id, string Name, string RuleVersion, string Seed, long RandomCursor, Participant[] Participants,
    Guid[] Order, int NextIndex = 0, int Round = 1, TurnState? Turn = null, PendingResolution? Pending = null,
    Guid[]? ExtraTurns = null, bool RoundDue = false, bool Started = false, bool Ended = false,
    CombatEvent[]? Events = null, PendingRecovery[]? Recoveries = null, string? ScopeId = null, EncounterRevision[]? Revisions = null, decimal? RoundTargetTime = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DivineMaintenanceDecision? DivineMaintenance = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RegenerationWindow? RegenerationWindow = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialInterruptionResolution? RacialInterruption = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AnatomyProtectionWindow[]? AnatomyProtections = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CombatScore? Score = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CombatReward? Reward = null,
    // Aprendizado que espera o mestre dizer a aptidão da pessoa naquela maestria.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] LearningOwed[]? Learning = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool ZeroHpPolicy = false,
    // Golpe que espera o desfecho de um disparo de interrupção.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PendingResolution? Interrupted = null,
    // Golpe que acertou e espera quem atacou decidir se rerrola o dano. Nada dele foi aplicado ainda.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DamageRerollWindow? DamageReroll = null);
public sealed record CombatChange(CombatAction Action, string? Reason = null, string? EncounterId = null, string? Name = null,
    CombatProfile[]? Profiles = null, Guid? ActorId = null, Guid? TargetId = null, string? AttackId = null,
    DefenseChoice Defense = DefenseChoice.None, Position3? Destination = null, ManeuverKind? Maneuver = null,
    string? RegionId = null, string? HealId = null, string[]? ParcelIds = null, ConditionInstance? Condition = null,
    string? ConditionId = null, DiceRoll[]? PhysicalRolls = null, bool AuthorizeFirstEcho = false,
    long LevelExperience = 0, long MasteryExperience = 0, string[]? RelevantMasteries = null, string? RecoveryId = null,
    string? ItemId = null, string? ItemPosition = null, string? ItemSlot = null, bool Consume = false, PassiveAllocation[]? Passive = null, AttributeKind? ManeuverAttribute = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? ResurgenceHistoryConfirmed = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal? ResurgenceIntegrity = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool StrahlAmplified = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    StrahlSalvoDeclaration? Salvo = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? SalvoWindowId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    StrahlVariantDeclaration? Variant = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? VariantWindowId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? TrwanieWindowId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? DivineMaintenanceId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DivineMaintenancePriority? DivineMaintenancePriority = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RegenerationRequest? Regeneration = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? RegenerationWindowId = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? RegenerationAccepted = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialCapabilityRequest? Racial = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? AnatomyWindowId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CombatReward? Reward = null,
    // A resposta de quem viu a primeira rolagem do dano: rerrolar ou ficar com ela.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool RerollDamage = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? DamageWindowId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool UsePerk = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? AmmunitionId = null,
    // Cibernética: o que é ativado, a peça mirada no alvo, os alvos de uma operação em rede e a operação repetida neles.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? CyberId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CyberEnergy = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AttributeKind? CyberAttribute = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? CyberUnitId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid[]? CyberTargets = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? CyberInnerId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] AimPayment AimPayment = AimPayment.Bonus,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] HeavyStrike Heavy = HeavyStrike.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool AsBonus = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] FollowStrike Follow = FollowStrike.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] TalentManeuver Talent = TalentManeuver.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] FeintUse Feint = FeintUse.Accuracy,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Unanswered = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Projected = false,
    // Quem se defende declara gastar o talento que corta pela metade o que passar do Bloqueio.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool HalveBlocked = false,
    // Declara gastar, nesta ação, o talento de uso limitado que ela admite.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool UseTalent = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? ObjectId = null);
public sealed record StrahlBenefits(int Mastery, bool IgnoresCover, bool EntryReaction, decimal AccuracyBonus, decimal ProximityMultiplier,
    decimal GrossDamage, int? AmplificationRemaining, bool Amplified);
public sealed record CombatParticipantView(Guid CharacterId, Position3? Position, decimal? Initiative, int? ReactionsRemaining,
    ConditionInstance[]? Conditions, AnatomyRegion[]? Anatomy,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? HartowanieActive = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TrwanieView? Trwanie = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RegenerationView? Regeneration = null);
public sealed record CombatEventView(long Sequence, string Kind, Guid? ActorId, Guid? TargetId, string Message,
    int? Natural = null, decimal? AttackTotal = null, bool? Hit = null, bool? Critical = null, bool? Echo = null, decimal? Effective = null, bool Corrected = false);
public sealed record StrahlDrainOption(string Id, decimal Remaining);
public sealed record StrahlDrainAllocation(Guid CharacterId, StrahlDrainOption[] Options);
public sealed record SensedPresence(Guid SensorId, decimal Metres, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Name = null);
public sealed record CombatView(string Id, string Name, int Round, bool Started, bool Ended, Guid? ActiveCharacterId,
    long Revision, CombatParticipantView[] Participants, TurnState? Turn, ReactionWindow? Reaction,
    CombatEventView[] Events, CombatProfile[] Profiles, PendingRecovery[] Recoveries, Encounter? Private, StrahlDrainAllocation[]? DrainAllocations = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DivineMaintenanceDecision? DivineMaintenance = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RegenerationWindowView? RegenerationWindow = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialArsenalView? Racial = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialInterruptionView? RacialInterruption = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AnatomyProtectionWindowView? AnatomyProtection = null,
    // Perks que podem ser ativados agora, e os ataques cujo perk se declara antes da rolagem.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PerkOption[]? PerkOptions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string[]? PerkAttackIds = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AimPayment[]? AimOptions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] HeavyStrike[]? HeavyOptions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CombatAction[]? BonusActions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] FollowOption[]? FollowOptions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ManeuverOption[]? ManeuverOptions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentEffectKind[]? ManeuverExtras = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? Challenge = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DamageRerollView? DamageReroll = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] SensedPresence[]? Sensed = null);

public sealed record ReactionPriority(Guid PrimaryReactorId, Guid[] Order, int Index = 0, CombatChange? PrimaryResponse = null);
