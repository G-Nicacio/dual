// Espelho do que o servidor projeta. O jogador só recebe o próprio corpo e o que escaneou; o catálogo só chega ao mestre.
export type CyberProperty = { kind: number; value: number; phase: number; attribute?: number; cap?: number; text?: string };
export type CyberModel = { id: string; version: string; name: string; kind: number; source: string; verified?: boolean; rarities: number[]; integration: number; basePrice: number; properties: CyberProperty[]; architecture?: number; description: string; occupies?: string[] | null; mind?: boolean; slots?: { rare: number; epic: number; legendary: number } | null; items?: { modelId: string; version: string; rarity: number }[] | null };
export type CyberDefect = { id: string; version: string; name: string; description: string; architecture?: number };
export type Quickhack = { id: string; version: string; name: string; tier: number; charge: number; description: string; verified: boolean; offensive: boolean };
export type CyberOption = { id: string; name: string; unitId: string; cost: number; charge: number; energy: number; rounds: number; effect: string; ready: boolean; readyRound: number | null; active?: boolean; choices?: number[]; needsTarget?: boolean; needsUnit?: boolean; byMind?: boolean; reach?: number; needsInner?: boolean };
export type CyberUnit = { id: string; name: string; rarity: number; integration: number; integrityBand: string; integrity?: number; maximumIntegrity?: number; working: boolean; description: string; effects: string[]; defects: string[]; condition?: number; manufacturer?: string | null; provenance?: string | null };
export type Pin = { id: string; version: string };
export type CyberMind = { name: string; contained: boolean; intelligence: number; precision: number; will: number; integrity: number; maximumIntegrity: number; charge: number; maximumCharge: number; quickhacks?: Pin[] | null; personality: string; mayAttack: boolean };
export type CyberBody = { characterId: string; architecture: number; system: CyberUnit; implants: CyberUnit[]; charge: number; maximumCharge: number; integrationUsed: number; integrationMaximum: number; masteryRank: number; costReduction: number; canPayWithEnergy: boolean; options: CyberOption[]; effects: string[]; mind?: CyberMind | null; blocked?: string };
export type Cybernetics = { bodies: CyberBody[]; scanned: { characterId: string; system: string; implants: string[] }[]; catalog?: { models?: CyberModel[] | null; defects?: CyberDefect[] | null; quickhacks?: Quickhack[] | null } | null; settings?: { energyPerCharge: number; recoveryPerMinute: number; masteryReduction?: number[] | null } | null };

export const cyberCommand = 29;
export const act = { import: 0, configure: 1, installSystem: 2, installImplant: 3, removeImplant: 4, setCharge: 5, addDefect: 6, removeDefect: 7, revealDefect: 8, setIntegrity: 9, setMind: 10, learn: 11, use: 12, recharge: 13, approveOrigin: 14 };
export const combatAct = { activate: 45, end: 46 };
export const architectures = ['Neutro', 'Aceleração', 'Sobremarcha', 'Sincronia', 'Intrusão', 'Integração', 'Simbiose'];
export const costs = ['ação bônus', 'ação principal', 'movimento', 'reação', 'ação bônus ou reação', 'junto do golpe', 'sem ação'];
export const conditions = ['Certificado', 'Recondicionado', 'Modificado', 'Contrafeito', 'Defeituoso', 'Experimental'];
export const rarities = ['Comum', 'Incomum', 'Raro', 'Épico', 'Lendário'];
export const attributes = ['Força', 'Velocidade', 'Constituição', 'Precisão', 'Inteligência', 'Vontade'];
export const Strike = 5, Reaction = 3, BonusOrReaction = 4;
export const amount = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 2 });
export const price = (option: CyberOption) => `${amount(option.charge)} de carga, ${option.byMind ? 'ação digital' : costs[option.cost]}`;
// "id|nome" é como o servidor manda a peça escaneada.
export const seenUnits = (cyber: Cybernetics | null | undefined, character: string) => cyber?.bodies.find(b => b.characterId === character)?.implants.map(i => ({ id: i.id, name: i.name }))
  ?? cyber?.scanned.find(s => s.characterId === character)?.implants.map(line => { const cut = line.indexOf('|'); return { id: line.slice(0, cut), name: line.slice(cut + 1) }; }) ?? [];
export const latest = <T extends { id: string }>(rows: T[]) => [...new Map(rows.map(r => [r.id, r])).values()];
