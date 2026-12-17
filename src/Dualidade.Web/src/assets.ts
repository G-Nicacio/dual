export type StructuredEffect = { order: number; operation: number; description: string; onResult: string; amount?: number | null; voxDice?: { count: number; sides: number } | null; referenceId?: string | null; propertyAction?: number | null; propertyValue?: { number?: number; text?: string; boolean?: boolean } | null; propertyDurationSeconds?: number | null; capabilitySeal?: { characterId: string; definitionId: string; durationSeconds?: number | null; destructionAnchorItemId?: string | null } | null; targetProperty?: { definitionKey: string; definitionVersion: string } | null };
export type Model = { id: string; version: string; name: string; source: string; kind: number; verified: boolean; visibility: number; weightKg: number | null; price: number | null; maximumIntegrity: number; rarity: number };
export type Definition = { id: string; version: string; name: string; publicDescription: string; mechanics: string; source: string; manualOnly: boolean; verified: boolean; category: number; visibility: number; voxGrade?: number | null; voxOriginalCreatorId?: string | null; origin?: { entityKind: number; techniqueId?: string | null; relicId?: string | null; sourceId?: string | null }; access?: { masteryId?: string | null; eligible?: boolean }; activation?: { kind?: number; recitation?: string; actionCost?: string; trigger?: string }; inheritsId?: string | null; duration?: { unit?: string; seconds?: number | null; tick?: string }; effects?: StructuredEffect[] };
export type PropertyDefinition = { key: string; version: string; name: string; type: number; unit: string; onErase: number; source: string };
export type Item = { id: string; name: string; modelId: string; modelVersion: string; ownerCharacterId: string; position: string; slot: string | null; integrityBand: string; quantity: number; ammunition: number; weightKg: number | null; exactIntegrity: number | null; accuracyBonus: number | null; destroyed: boolean; needsSeparation: boolean; baseIntegrity: number | null };
export type Assets = { models: Model[]; definitions: Definition[]; propertyDefinitions: PropertyDefinition[]; items: Item[];
  techniques: { id: string; name: string; concept: string; description: string; limitations: string; accessibleBy: string[] }[];
  relics: { id: string; name: string; form: string; integrityBand: string; bondId: string | null; bearerId: string | null; consent: boolean; release: boolean; techniqueId: string | null }[];
  properties: { id: string; entityId: string; entityKind: number; name: string; unit: string; value: { number: number | null; text: string | null; boolean: boolean | null } | null; unavailable: boolean; manualConsequence: boolean }[];
  instances: { id: string; definitionId: string; definitionVersion: string; casterId: string; status: number; start: number; end: number | null }[];
  loads: { characterId: string; weightKg: number | null; comfortableKg: number | null; transportKg: number | null; liftKg: number | null; incomplete: boolean; state: string }[];
  executableOriginalDefinitions?: { id: string; version: string }[] | null;
  passiveOriginalDefinitions?: { id: string; version: string }[] | null;
  automaticOriginalDefinitions?: { id: string; version: string }[] | null;
  private: { catalog: { items?: Model[]; manifestations?: Definition[]; properties?: PropertyDefinition[] } | null;
    souls: { id: string; name: string; characterId: string | null; frederickException: boolean }[] | null;
    techniques: { id: string; name: string }[] | null; ownership: { techniqueId: string; soulId: string }[] | null;
    relics: { id: string; name: string; originalSoulId: string }[] | null;
    bonds: { id: string; relicId: string; bearerId: string; end: number | null; consent: boolean; release: boolean; personalizedForm: string }[] | null;
    entities: { id: string; name: string; kind: number }[] | null;
    properties: { id: string; entityId: string; definitionKey: string; definitionVersion: string; binding: number; erased: boolean; expiresAt: number | null }[] | null;
    scopes: { id: string; end: number | null; pins: { id: string; version: string }[] }[] | null;
    instances: { id: string; effects: StructuredEffect[]; appliedEffectOrders: number[] | null; resolutionOutcome: string; voxOriginalMasteryRank?: number | null; voxOriginalPassive?: boolean; voxHealing?: { intelligence: number; masteryRank: number; extraDice: number; magnitudeMultiplier: number } | null; voxDamage?: { intelligence: number; extraDice: number; magnitudeMultiplier: number; accuracyBonus: number; resolution: number; saveAttribute?: number | null } | null; voxDamageResult?: { hit: boolean; critical: boolean; total: number; difficulty: number; hpLost: number } | null; voxHealingResult?: { order: number; targetId: string; rolls: number[]; magnitude: number; hpRestored: number } | null }[] | null;
    recitations?: { id: string; casterId: string; definition: { id: string; version: string }; scopeId: string; encounterId: string; firstRound: number; lastCommittedRound: number; committedActions: number; useMovement?: boolean; useMasterBonus?: boolean; clock?: { elapsedSeconds: number; runningSince?: string | null } | null }[] | null;
    capabilitySeals?: { id: string; characterId: string; definitionId: string; sourceInstanceId: string; effectOrder: number; start: number; expiresAt: number | null; releasedAt: number | null; destructionAnchorItemId?: string | null }[] | null;
    history: { commandId: string; action: string; entityId: string; reason: string }[] | null } | null };
export function propertyText(value: Assets['properties'][number]['value']): string {
  return value === null ? 'INDISPONÍVEL' : value.number !== null ? String(value.number) : value.text !== null ? value.text : value.boolean ? 'sim' : 'não';
}
