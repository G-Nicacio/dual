import type { StageSeed } from './generationReview.ts';

// Escolha inteligente (D09-034, D09-135, D09-140): troca de lugar os pontos que o sorteio já deu, sem criar nenhum.
export type OptimizationFocus = { attack: number; endurance: number; energy: number; mobility: number; skills: number };
export type Optimization = { quality: number; coherence: number; careful?: boolean; focus?: OptimizationFocus; attribute?: number; mastery?: string; synergy?: number };
export type OptimizationEffect = { measure: number; before: number; after: number; mirror: number };
export type OptimizationOutcome = { status: number; operations: number; attribute: number; mastery?: string; effects: OptimizationEffect[] };
export const focusNames = { attack: 'Ataque', endurance: 'Resistência', energy: 'Energy', mobility: 'Mobilidade e iniciativa', skills: 'Perícias' } as const satisfies Record<keyof OptimizationFocus, string>;
export const focusKeys = Object.keys(focusNames) as (keyof OptimizationFocus)[];
export const optimizationPresets = { '': 'Desligada: fica o que o sorteio deu', '25': 'Leve', '60': 'Boa', '100': 'Otimizada', own: 'Qualidade personalizada' } as const;
const statusText = [
  'A busca parou porque nenhuma troca que ela conhece melhora mais este candidato.',
  'O ponto de partida já era o melhor que a busca conhece, ou não havia pontos livres para trocar.',
  'A busca parou no limite de contas do esforço escolhido. O esforço cuidadoso pode achar algo melhor.',
];
// Ataque, resistência e Energy valem pela comparação com o espelho; as chances já são porcentagem.
const measures: { name: string; format: 'ratio' | 'metres' | 'percent' }[] = [
  { name: 'Dano esperado por ataque', format: 'ratio' }, { name: 'Golpes que aguenta', format: 'ratio' }, { name: 'Reserva de Energy', format: 'ratio' },
  { name: 'Limite de Energy', format: 'ratio' }, { name: 'Deslocamento', format: 'metres' }, { name: 'Agir antes do espelho', format: 'percent' },
  { name: 'Vencer o espelho num teste de perícia', format: 'percent' }, { name: 'Atributos e perícias que ficaram como sorteados', format: 'percent' },
  { name: 'Benefícios de Expert e Mestre', format: 'ratio' },
];
const number = (value: number, digits = 2) => value.toLocaleString('pt-BR', { maximumFractionDigits: digits });
const whole = (value: unknown, minimum: number, maximum: number): value is number => Number.isInteger(value) && (value as number) >= minimum && (value as number) <= maximum;

export function normalizeOptimization(input: unknown, masteries: string[]): Optimization | null | undefined {
  if (input === undefined) return undefined;
  if (input === null || typeof input !== 'object' || Array.isArray(input)) return null;
  const { quality, coherence, careful, focus, attribute, mastery, synergy, ...rest } = input as Record<string, unknown>;
  if (Object.keys(rest).length || !whole(quality, 0, 100) || !whole(coherence, 0, 100) || careful !== undefined && typeof careful !== 'boolean'
    || attribute !== undefined && !whole(attribute, 0, 5) || mastery !== undefined && !masteries.includes(mastery as string)
    || synergy !== undefined && !whole(synergy, 1, 100)) return null;
  if (focus !== undefined) {
    if (focus === null || typeof focus !== 'object' || Object.keys(focus).length !== focusKeys.length) return null;
    const weights = focusKeys.map(key => (focus as Record<string, unknown>)[key]);
    if (weights.some(weight => !whole(weight, 0, 10)) || weights.every(weight => weight === 0)) return null;
  }
  const own = focus as OptimizationFocus | undefined;
  return { quality, coherence, ...(careful && { careful }), ...(own && { focus: Object.fromEntries(focusKeys.map(key => [key, own[key]])) as OptimizationFocus }),
    ...(attribute !== undefined && { attribute }), ...(mastery !== undefined && { mastery: mastery as string }), ...(synergy !== undefined && { synergy: synergy as number }) };
}
// Qualidade em branco desliga. Focos todos em 1 são o padrão e não entram na receita.
export function parseOptimizationForm(text: (name: string) => string, masteries: string[]): Optimization | null | undefined {
  const quality = text('smartQuality').trim();
  if (quality === '') return undefined;
  // Zero ou em branco é a ausência do campo: cada talento avaliado sozinho.
  const synergy = text('smartSynergy').trim();
  const value = (name: string) => /^\d{1,3}$/.test(text(name).trim()) ? Number(text(name)) : NaN;
  const focus = Object.fromEntries(focusKeys.map(key => [key, value(`smartFocus-${key}`)])) as OptimizationFocus;
  return normalizeOptimization({ quality: value('smartQuality'), coherence: value('smartCoherence'), ...(text('smartEffort') === 'careful' && { careful: true }),
    ...(focusKeys.some(key => focus[key] !== 1) && { focus }), ...(text('smartAttribute') !== '' && { attribute: value('smartAttribute') }),
    ...(text('smartMastery') !== '' && { mastery: text('smartMastery') }), ...(!['', '0'].includes(synergy) && { synergy: value('smartSynergy') }) }, masteries);
}
// D09-031, 032 e 064: montar a ficha para uma arma do catálogo é fixar a maestria e o atributo que ela usa. Com mais de um atributo, a escolha segue do mestre.
export function weaponAnchor(weapon: { family: string; allowedAttributes: number[] }, attributes: string[], masteries: string[]): { attribute: string; mastery: string; note: string } {
  const allowed = [...new Set(weapon.allowedAttributes)].filter(kind => attributes[kind] !== undefined).sort((a, b) => a - b), trained = masteries.includes(weapon.family);
  return { attribute: allowed.length === 1 ? String(allowed[0]) : '', mastery: trained ? weapon.family : '',
    note: [allowed.length > 1 ? `Ela aceita ${allowed.map(kind => attributes[kind]).join(', ')}: escolha o atributo abaixo, ou deixe o gerador ficar com o melhor.` : '',
      trained ? '' : 'Ela não usa nenhuma das dez maestrias convencionais, então a maestria ficou por sua conta.'].filter(Boolean).join(' ') };
}
// Conjunto guardado: vale o que todas as armas de mão dele têm em comum. Armas que não combinam deixam o campo com o mestre, em vez de escolher uma por ele.
export function setAnchor(weapons: { family: string; allowedAttributes: number[] }[], attributes: string[], masteries: string[]): { attribute: string; mastery: string; note: string } {
  if (weapons.length === 0) return { attribute: '', mastery: '', note: 'Este conjunto não tem arma de mão, então não há golpe para seguir.' };
  if (weapons.length === 1) return weaponAnchor(weapons[0]!, attributes, masteries);
  const shared = weapons[0]!.allowedAttributes.filter(kind => weapons.every(weapon => weapon.allowedAttributes.includes(kind)));
  const families = [...new Set(weapons.map(weapon => weapon.family))];
  const anchor = weaponAnchor({ family: families.length === 1 ? families[0]! : '', allowedAttributes: shared }, attributes, masteries);
  return { ...anchor, note: [shared.length === 0 ? 'As armas deste conjunto não têm atributo em comum: escolha qual delas ele vai usar.' : shared.length > 1 ? anchor.note.split(' Ela não usa')[0]! : '',
    families.length > 1 ? 'As armas são de maestrias diferentes: escolha a que importa.' : ''].filter(Boolean).join(' ') };
}
// Capacidade e técnica seguem um atributo só quando a regra ou a revisão registrada dizem qual. O resto não aparece na lista, em vez de receber um palpite.
export type CapabilityAnchor = { key: string; name: string; attribute: number };
const [intelligence, will] = [4, 5];
const racialByWill = ['Strahl', 'Höllenschrei', 'Zbrojownia', 'Bastion', 'Klatka', 'Odbicie', 'Rozbicie'];
export function capabilityAnchors(definitions: { id: string; version: string; name: string; verified: boolean; category: number; origin?: { techniqueId?: string | null; relicId?: string | null }; targeting?: { resolution?: number; attribute?: number | null } }[]): CapabilityAnchor[] {
  return [{ key: 'vox', name: 'Vox', attribute: intelligence }, ...racialByWill.map(name => ({ key: `racial:${name}`, name, attribute: will })),
    // Em ataque o atributo é o de quem usa; em teste de resistência seria o do alvo.
    ...definitions.filter(item => item.verified && (item.origin?.techniqueId || item.origin?.relicId) && item.targeting?.resolution === 1 && item.targeting.attribute != null)
      .map(item => ({ key: JSON.stringify([item.id, item.version]), name: `${item.name} (${item.version})`, attribute: item.targeting!.attribute! }))];
}
export function optimizationFields(own?: Optimization): Record<string, string> {
  const quality = own ? String(own.quality) : '';
  return { smartPreset: Object.hasOwn(optimizationPresets, quality) ? quality : 'own', smartQuality: quality, smartCoherence: String(own?.coherence ?? 50), smartEffort: own?.careful ? 'careful' : 'quick',
    ...Object.fromEntries(focusKeys.map(key => [`smartFocus-${key}`, String(own?.focus?.[key] ?? 1)])), smartAttribute: String(own?.attribute ?? ''), smartMastery: own?.mastery ?? '', smartSynergy: String(own?.synergy ?? 0) };
}
export function optimizationText(own: Optimization, attributes: string[], masteries: Record<string, string>): string {
  const focus = own.focus && focusKeys.map(key => `${focusNames[key].toLowerCase()} ${own.focus![key]}`).join(', ');
  return [`qualidade ${own.quality}%`, `coerência ${own.coherence}%`, own.careful ? 'busca cuidadosa' : 'busca rápida', ...(focus ? [`focos: ${focus}`] : []),
    ...(own.attribute === undefined ? [] : [`ataque com ${attributes[own.attribute]}`]), ...(own.mastery === undefined ? [] : [`maestria ${masteries[own.mastery] ?? own.mastery}`]), ...(own.synergy === undefined ? [] : [`sinergia entre talentos ${own.synergy}%`])].join(', ');
}
// Sem pedido não pode haver relato; com pedido, todo candidato traz o seu, com medidas conhecidas e sem repetição.
export function respectsOptimization(rows: { optimization?: OptimizationOutcome }[], own: Optimization | undefined): boolean {
  return rows.every(({ optimization }) => {
    if (own === undefined || optimization === undefined) return own === undefined && optimization === undefined;
    const { status, operations, attribute, mastery, effects } = optimization;
    return statusText[status] !== undefined && whole(operations, 1, 1_000_000) && whole(attribute, 0, 5) && (own.attribute === undefined || own.attribute === attribute)
      && (own.mastery === undefined || own.mastery === mastery) && effects.length > 0 && new Set(effects.map(effect => effect.measure)).size === effects.length
      && effects.every(({ measure, before, after, mirror }) => measures[measure] !== undefined && [before, after, mirror].every(Number.isFinite) && mirror > 0
        && (own.quality > 0 || before === after));
  });
}
export const outcomeText = ({ status }: OptimizationOutcome): string => statusText[status];
export function effectRow({ measure, before, after, mirror }: OptimizationEffect): { name: string; before: string; after: string; mirror: string } {
  const { name, format } = measures[measure];
  const show = (value: number) => format === 'ratio' ? `${number(value / mirror)}×` : format === 'metres' ? `${number(value)} m` : `${number(value * 100, 1)}%`;
  return { name, before: show(before), after: show(after), mirror: show(mirror) };
}

// Regenerar ou transferir uma parte refaz a busca do candidato. Para o resto continuar como está, os valores dele entram como preservados.
type Held = { attributes: { kind: number; invested: number }[]; skills: { id: string; points: number }[]; masteries: { id: string; rank: number }[] | null };
export function holdOthers(own: Optimization | undefined, row: Held, seed: StageSeed, original: string, masteries: string[],
  changed: { attributes: boolean; skills: boolean; masteries: boolean }): StageSeed {
  if (!own || own.quality === 0) return seed;
  const kept = (pin?: { origin?: 1 | 2 }) => ({ origin: pin?.origin ?? 1 as const });
  const next = { ...seed };
  if (!changed.attributes) {
    next.attributesSeed = seed.attributesSeed ?? original;
    next.attributePins = [...row.attributes].sort((a, b) => a.kind - b.kind).map(item => ({ kind: item.kind, invested: item.invested, ...kept(seed.attributePins?.find(pin => pin.kind === item.kind)) }));
  }
  if (!changed.skills) {
    next.skillsSeed = seed.skillsSeed ?? original;
    next.skillPins = row.skills.map(item => ({ id: item.id, points: item.points, ...kept(seed.skillPins?.find(pin => pin.id === item.id)) })).sort((a, b) => a.id < b.id ? -1 : 1);
  }
  if (!changed.masteries) {
    next.masteriesSeed = seed.masteriesSeed ?? original;
    next.masteryPins = [...masteries].sort().map(id => ({ id, rank: row.masteries?.find(item => item.id === id)?.rank ?? 0, ...kept(seed.masteryPins?.find(pin => pin.id === id)) }));
  }
  return next;
}
