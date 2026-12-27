import { racialMasteries } from './racialAbilities.ts';
import { normalizeStockRange, parseStockForm, type StockMixture } from './stockCurve.ts';
import { normalizeSecondary, parseSecondaryForm, respectsSecondary, type SecondaryOutcome, type SecondaryTraining } from './secondaryTraining.ts';
import { normalizeGroups, normalizeTraining, parseGroupsForm, parseTrainingForm, respectsTraining, type SkillGroup, type Training } from './groupsAndTraining.ts';
import { respectsExtreme, validExtremeChance, type ExtremeOutcome } from './extreme.ts';
import { holdOthers, normalizeOptimization, type Optimization, type OptimizationOutcome } from './optimization.ts';
import { canReroll, normalizeVariability, type VariabilityOverrides } from './variability.ts';

type QuickAttribute = { kind: number; natural: number; cost: number; invested: number; base: number; modifier: number };
type QuickSkill = { id: string; points: number };
type QuickMastery = { id: string; name: string; rank: number; purchasedPoints: number; experience: number };
type QuickResources = { hpMaximum: number; currentHp: number; reserve: number; currentEnergy: number;
  protected: number; limit: number; control: number; passivePool: number };
// 1 preservada por trava, 2 manual. Ausente em rascunhos antigos: não se sabe.
export type PinOrigin = 1 | 2;
export type AttributePin = { kind: number; invested: number; origin?: PinOrigin };
export type SkillPin = { id: string; points: number; origin?: PinOrigin };
export type MasteryPin = { id: string; rank: number; origin?: PinOrigin };
// Only the conventional families in SheetCatalog. A missing mastery row represents rank zero in this quick recipe.
export const masteryName = (id: string): string => conventionalMasteries[id] ?? racialMasteries[id] ?? (id === 'vox' ? 'Vox' : id);
export const conventionalMasteries: Record<string, string> = { 'short-blades': 'Lâminas curtas', 'long-blades': 'Lâminas longas', polearms: 'Haste',
  blunt: 'Contundentes', flexible: 'Flexíveis', bows: 'Arcos', crossbows: 'Bestas', firearms: 'Armas de fogo', shields: 'Escudos', 'martial-arts': 'Artes Marciais' };
export type StageSeed = { slot: number; skillsSeed?: string | null; masteriesSeed?: string | null; attributesSeed?: string | null; attributePins?: AttributePin[];
  skillPins?: SkillPin[]; masteryPins?: MasteryPin[] };
export type QuickGenetics = { potentialChoices?: { potential: number; weight: number }[]; stockRange?: StockRange };
export type StockRange = { minimum: number; maximum: number; mode?: number; curve?: number; spread?: number; mixture?: StockMixture };
// Atributo conta natural mais investido; perícia conta os ranks comprados. Vale para todos os candidatos da receita.
export type AttributeLimit = { kind: number; minimum?: number; maximum?: number; weight?: number };
export type SkillLimit = { id: string; minimum?: number; maximum?: number; excluded?: true; weight?: number };
// Mínimo e máximo são postos finais: iguais, o posto é exatamente aquele. Família racial só entra com o posto exato.
export type MasteryLimit = { id: string; weight: number; minimum?: number; maximum?: number };
export type QuickLimits = { attributes?: AttributeLimit[]; skills?: SkillLimit[]; masteries?: MasteryLimit[]; secondary?: SecondaryTraining; skillGroups?: SkillGroup[]; training?: Training[]; voxRank?: number; role?: number };
// Papel do NPC (diretriz de 27/12/2026): guia especialização racial, Vox, talentos e benefícios de Expert e Mestre. Mesma ordem do servidor.
export const roleNames = ['Generalista', 'Artilharia', 'Tanque', 'Protetor', 'Controlador', 'Duelista', 'Combatente móvel', 'Suporte'];
export const originPresets = {
  'hybrid-demonic-unawareness': 'Híbrido demoníaco · Desconhecimento',
  'hybrid-divine-unawareness': 'Híbrido divino · Desconhecimento',
  'hybrid-demonic-conflict': 'Híbrido demoníaco · Conflito',
  'hybrid-divine-conflict': 'Híbrido divino · Conflito',
  'hybrid-demonic-coexistence': 'Híbrido demoníaco · Coexistência',
  'hybrid-divine-coexistence': 'Híbrido divino · Coexistência',
  'hybrid-demonic-acceptance-empty': 'Híbrido demoníaco · Aceitação (sem escolhas)',
  'hybrid-divine-acceptance-empty': 'Híbrido divino · Aceitação (sem escolhas)',
  'hybrid-demonic-assimilation-empty': 'Híbrido demoníaco · Assimilação (sem escolhas)',
  'hybrid-divine-assimilation-empty': 'Híbrido divino · Assimilação (sem escolhas)',
  'pure-demon': 'Demônio puro racional · Sobrenatural',
  'pure-goddess': 'Deusa pura · Sobrenatural',
  'profane-authored': 'Profano · Sobrenatural (autoral)',
} as const;
export type OriginPreset = keyof typeof originPresets;
export const originNature = (origin?: OriginPreset): 1 | 2 | null => origin === 'pure-demon' || origin?.startsWith('hybrid-demonic') ? 1 : origin === 'pure-goddess' || origin?.startsWith('hybrid-divine') ? 2 : null;
export function canConfirmOrigin(origin?: OriginPreset): boolean {
  return origin === undefined || origin === 'profane-authored' || origin === 'pure-demon' || origin === 'pure-goddess' || (Object.hasOwn(originPresets, origin) && (origin.endsWith('-unawareness') || origin.endsWith('-conflict') || origin.endsWith('-coexistence') || origin.endsWith('-acceptance-empty') || origin.endsWith('-assimilation-empty')));
}
export function supportsInitialRelic(origin?: OriginPreset): boolean {
  return origin === undefined || (Object.hasOwn(originPresets, origin) && origin.startsWith('hybrid-'));
}
export function supportsInitialVox(origin?: OriginPreset): boolean { return origin !== 'profane-authored' && origin !== 'pure-demon' && !origin?.endsWith('-unawareness'); }
export function originLevelCap(origin?: OriginPreset): number { return origin === 'profane-authored' || origin === 'pure-demon' || origin === 'pure-goddess' ? 6 : 4; }
// Teto da tela com a condição excepcional escolhida: Avatar e Primeiro Eco Sobrenaturais vão ao 10, os Marciais e o Imortal ao 6.
export function planLevelCap(mode: string, origin?: OriginPreset): number {
  if (mode === 'supernatural' || mode === 'echo-supernatural') return 10;
  return mode !== 'none' || supportsInitialRelic(origin) ? 6 : originLevelCap(origin);
}
export type InitialRelic = { slot: number; relicId: string; personalizedForm: string; consent: boolean; source: string };
export type InitialRelicPlan = { choice: InitialRelic; name: string; fingerprint: string; class: number; cap: number };
export function validHighRelicChoices(choices: InitialRelic[], quantity: number): boolean {
  const text = (value: string, maximum: number) => value.trim().length > 0 && value.length <= maximum;
  return Number.isInteger(quantity) && quantity >= 1 && quantity <= 20 && choices.length === quantity
    && choices.every((choice, slot) => choice.slot === slot && choice.consent && text(choice.relicId, 100)
      && text(choice.personalizedForm, 1000) && text(choice.source, 1000))
    && new Set(choices.map(choice => choice.relicId)).size === quantity;
}
export function highRelicSelection(preview: QuickPreview, rows: ReviewRow[], reaffirmed: number[]): InitialRelic[] | null {
  const selected = rows.filter(row => row.selected && !row.discarded).map(row => row.slot).sort((a,b) => a-b);
  if (!preview.relicPlans || !selected.length || new Set(selected).size !== selected.length
    || !validHighRelicChoices(preview.relicPlans.map(plan => plan.choice), preview.candidates.length)
    || selected.some(slot => !reaffirmed.includes(slot) || preview.relicFailures?.some(failure => failure.slot === slot))) return null;
  const choices = preview.relicPlans.filter(plan => selected.includes(plan.choice.slot)).map(plan => plan.choice);
  return choices.length === selected.length ? choices : null;
}
export type InitialInnate = { slot: number; name: string; concept: string; description: string; limitations: string };
export type InitialProfane = { slot: number; transformationSource: string; innate: InitialInnate; relic: InitialRelic };
export type InitialProfanePlan = { choice: InitialProfane; relicPlan: InitialRelicPlan };
export function validProfaneChoices(choices: InitialProfane[], quantity: number): boolean {
  const required = (value: string, maximum: number) => value.trim().length > 0 && value.length <= maximum;
  return validHighRelicChoices(choices.map(choice => choice.relic), quantity)
    && choices.every((choice, slot) => choice.slot === slot && choice.innate.slot === slot
      && required(choice.transformationSource, 1000) && required(choice.innate.name, 100)
      && choice.innate.name === choice.innate.name.trim() && !/\p{Cc}/u.test(choice.innate.name)
      && required(choice.innate.concept, 10000) && choice.innate.description.length <= 20000 && choice.innate.limitations.length <= 10000);
}
export function profaneSelection(preview: QuickPreview, rows: ReviewRow[], reaffirmed: number[]): InitialProfane[] | null {
  const selected = rows.filter(row => row.selected && !row.discarded).map(row => row.slot).sort((a,b) => a-b);
  if (preview.originPreset !== 'profane-authored' || !preview.profanePlans || !selected.length || new Set(selected).size !== selected.length
    || !validProfaneChoices(preview.profanePlans.map(plan => plan.choice), preview.candidates.length)
    || selected.some(slot => !reaffirmed.includes(slot) || preview.relicFailures?.some(failure => failure.slot === slot))) return null;
  const choices = preview.profanePlans.filter(plan => selected.includes(plan.choice.slot)).map(plan => plan.choice);
  return choices.length === selected.length ? choices : null;
}
export type InitialAvatar = { acquisition: { slot: number; moment: string; source: string }; relic: InitialRelic | null };
export type AvatarAcquisition = { commandId: string; moment: string; source: string };
export type InitialAvatarPlan = { choice: InitialAvatar; relicPlan: InitialRelicPlan | null };
export function validAvatarChoices(choices: InitialAvatar[], quantity: number): boolean {
  const text = (value: string) => value.trim().length > 0 && value.length <= 1000;
  if (!Number.isInteger(quantity) || quantity < 1 || quantity > 20 || choices.length !== quantity
    || !choices.every((choice, slot) => choice.acquisition.slot === slot && text(choice.acquisition.moment) && text(choice.acquisition.source))) return false;
  const relics = choices.flatMap(choice => choice.relic ? [choice.relic] : []);
  return relics.length === 0 || validHighRelicChoices(relics, quantity);
}
export function avatarSelection(preview: QuickPreview, rows: ReviewRow[], reaffirmed: number[]): InitialAvatar[] | null {
  const selected = rows.filter(row => row.selected && !row.discarded).map(row => row.slot).sort((a,b) => a-b);
  if (!supportsInitialRelic(preview.originPreset) || preview.level > 10 || !preview.avatarPlans || !selected.length || new Set(selected).size !== selected.length
    || !validAvatarChoices(preview.avatarPlans.map(plan => plan.choice), preview.candidates.length)
    || selected.some(slot => !reaffirmed.includes(slot) || preview.relicFailures?.some(failure => failure.slot === slot))) return null;
  const choices = preview.avatarPlans.filter(plan => selected.includes(plan.choice.acquisition.slot)).map(plan => plan.choice);
  return choices.length === selected.length ? choices : null;
}
export function matchesAvatarPreparation(plans: InitialAvatarPlan[], choices: InitialAvatar[], command: string,
  candidates: { slot: number; avatarAcquisition?: AvatarAcquisition; initialRelic?: InitialRelicPlan }[]): boolean {
  return candidates.length === choices.length && candidates.every((row, index) => {
    const choice = choices[index];
    const plan = plans.find(p => p.choice.acquisition.slot === row.slot);
    return !!plan && row.slot === choice.acquisition.slot && row.avatarAcquisition?.commandId === command
      && row.avatarAcquisition.moment === choice.acquisition.moment && row.avatarAcquisition.source === choice.acquisition.source
      && JSON.stringify(row.initialRelic ?? null) === JSON.stringify(plan.relicPlan ?? null);
  });
}
export type InitialFirstEcho = { slot: number; moment: string; source: string };
export type InitialFirstEchoChoice = { acquisition: InitialFirstEcho; relic: InitialRelic | null };
export type FirstEchoPlan = { choice: InitialFirstEchoChoice; relicPlan: InitialRelicPlan | null };
export type PreparedFirstEcho = { choice: InitialFirstEcho; relicPlan: InitialRelicPlan | null };
export function supportsFirstEcho(origin?: OriginPreset): boolean {
  return supportsInitialRelic(origin) || origin === 'pure-demon' || origin === 'pure-goddess';
}
export function validFirstEchoChoices(choices: InitialFirstEchoChoice[], quantity: number, origin?: OriginPreset): boolean {
  return supportsFirstEcho(origin) && validAvatarChoices(choices, quantity)
    && (supportsInitialRelic(origin) || choices.every(choice => choice.relic === null));
}
export function firstEchoSelection(preview: QuickPreview, rows: ReviewRow[], reaffirmed: number[]): InitialFirstEchoChoice[] | null {
  const selected = rows.filter(row => row.selected && !row.discarded).map(row => row.slot).sort((a,b) => a-b);
  if (preview.level < 1 || preview.level > 10 || !preview.firstEchoPlans || !selected.length || new Set(selected).size !== selected.length
    || !validFirstEchoChoices(preview.firstEchoPlans.map(plan => plan.choice), preview.candidates.length, preview.originPreset)
    || selected.some(slot => !reaffirmed.includes(slot) || preview.relicFailures?.some(failure => failure.slot === slot))) return null;
  const choices = preview.firstEchoPlans.filter(plan => selected.includes(plan.choice.acquisition.slot)).map(plan => plan.choice);
  return choices.length === selected.length ? choices : null;
}
export function matchesFirstEchoPreparation(plans: FirstEchoPlan[], choices: InitialFirstEchoChoice[],
  candidates: { slot: number; initialFirstEcho?: PreparedFirstEcho; initialRelic?: InitialRelicPlan; initialInnate?: InitialInnate }[], innates?: InitialInnate[]): boolean {
  return candidates.length === choices.length && candidates.every((row, index) => {
    const choice = choices[index];
    const plan = plans.find(p => p.choice.acquisition.slot === row.slot);
    const history = row.initialFirstEcho?.choice;
    return !!plan && JSON.stringify(plan.choice) === JSON.stringify(choice) && row.slot === choice.acquisition.slot && history?.slot === row.slot
      && history.moment === choice.acquisition.moment && history.source === choice.acquisition.source
      && JSON.stringify(row.initialFirstEcho?.relicPlan ?? null) === JSON.stringify(plan.relicPlan ?? null)
      && JSON.stringify(row.initialRelic ?? null) === JSON.stringify(plan.relicPlan ?? null)
      && JSON.stringify(row.initialInnate ?? null) === JSON.stringify(innates?.find(innate => innate.slot === row.slot) ?? null);
  });
}
export type InitialImmortal = { slot: number; moment: string; source: string; ageAtAcquisition: number; memoriesSacrificed: boolean };
export type InitialImmortalPlan = { choice: InitialImmortal; evidence: string };
export type PreparedImmortality = { acquisition: Omit<InitialImmortal, 'slot'> & { commandId: string }; heart: number; survival: number; regeneration: number; ageFrozen: boolean };
export function validImmortalChoices(choices: InitialImmortal[], quantity: number, origin?: OriginPreset): boolean {
  return supportsInitialRelic(origin) && Number.isInteger(quantity) && quantity >= 1 && quantity <= 20 && choices.length === quantity
    && choices.every((choice, slot) => choice.slot === slot && choice.moment.trim().length > 0 && choice.moment.length <= 1000
      && choice.source.trim().length > 0 && choice.source.length <= 1000 && Number.isFinite(choice.ageAtAcquisition)
      && choice.ageAtAcquisition >= 0 && choice.memoriesSacrificed === true);
}
export function immortalSelection(preview: QuickPreview, rows: ReviewRow[], reaffirmed: number[]): InitialImmortal[] | null {
  const selected = rows.filter(row => row.selected && !row.discarded).map(row => row.slot).sort((a,b) => a-b);
  if (preview.level < 1 || preview.level > 6 || !preview.immortalPlans || !selected.length || new Set(selected).size !== selected.length
    || !validImmortalChoices(preview.immortalPlans.map(plan => plan.choice), preview.candidates.length, preview.originPreset)
    || selected.some(slot => !reaffirmed.includes(slot))) return null;
  const choices = preview.immortalPlans.filter(plan => selected.includes(plan.choice.slot)).map(plan => plan.choice);
  return choices.length === selected.length ? choices : null;
}
export function matchesImmortalPreparation(choices: InitialImmortal[], commandId: string,
  candidates: { slot: number; immortality?: PreparedImmortality; initialInnate?: InitialInnate }[], innates?: InitialInnate[]): boolean {
  return !!commandId && candidates.length === choices.length && innates?.length === choices.length && candidates.every((row, index) => {
    const choice = choices[index];
    const state = row.immortality;
    const acquisition = state?.acquisition;
    const innate = innates?.find(item => item.slot === row.slot);
    return row.slot === choice.slot && acquisition?.commandId === commandId && acquisition.moment === choice.moment
      && acquisition.source === choice.source && acquisition.ageAtAcquisition === choice.ageAtAcquisition
      && acquisition.memoriesSacrificed === true && state?.heart === 0 && state.survival === 1 && state.regeneration === 1
      && state.ageFrozen === true && !!innate && JSON.stringify(row.initialInnate) === JSON.stringify(innate);
  });
}
// Sorteio de nível (D09-014): pesos digitados pelo mestre. Com ele, nível e orçamento são de cada candidato, não da receita.
// O que a especialização racial decidiu. Sem Arbitrated nem janela, a forma está sempre disponível.
export type RacialOutcome = { role: number; abilities: { ability: number; name: string; intrinsic: boolean; rank: number; central: boolean }[]; availability: number; windowRounds?: number; arbitrated?: boolean; payments?: RacialPayment[] };
// Status: 0 possível, 1 impossível, 2 ainda não verificável. HpCost só quando a Energy não basta e a regra completa com vida.
export type RacialPayment = { ability: number; name: string; status: number; energyCost?: number; hpCost?: number; lethal?: boolean; reason?: string };
export function paymentText({ name, status, energyCost, hpCost, lethal, reason }: RacialPayment): string {
  if (status === 2) return `${name}: pagamento ainda não verificável, depende da política aprovada na campanha ou da cena.`;
  if (status === 1) return `${name}: não dá para ativar. Custa ${energyCost ?? '?'} de Energy, ${reason === 'energy_limit_exceeded' ? 'acima da vazão' : 'e falta Energy'}.`;
  return !energyCost ? `${name}: sem custo.` : !hpCost ? `${name}: dá para ativar, por ${energyCost} de Energy.`
    : `${name}: só com sacrifício vital. Custa ${energyCost} de Energy e a falta tira ${hpCost} de HP${lethal ? ', o bastante para derrubar ou matar quem usa' : ''}.`;
}
export function racialText({ abilities, availability, windowRounds, arbitrated, payments }: RacialOutcome): string[] {
  const names = abilities.map(item => `${item.name}${item.rank ? ` no posto ${item.rank}` : ''}${item.central ? ' (central)' : ''}`).join(', ');
  return [names ? `Conhece ${names}.` : 'Nenhuma capacidade racial aprendida.',
    arbitrated ? 'Neste estágio é o mestre quem decide o que a forma alcança.' : windowRounds !== undefined ? `Só na Ascensão, por até ${windowRounds} rodadas: pesou ${Math.round(availability * 100)}% na construção. Nada é ativado sozinho.` : availability === 1 ? 'Forma sempre disponível.' : '',
    ...(payments?.length ? ['Com HP e Energy cheios, uma vez:', ...payments.map(paymentText)] : [])].filter(Boolean);
}
export type LevelChoice = { level: number; weight: number };
type QuickBudget = { attributes: number; skills: number; masteries: number; talents: number };
export type IndividualGenetics = { potential: number; energyStock: number; attributeBudget: number };
export type QuickPreview = { campaignRevision: number; seed: string; recipeVersion: string; algorithmVersion: number; masteryBudgetVersion?: string | null; level: number;
  potential: number; energyStock: number; variability: number; budget: QuickBudget;
  candidates: { slot: number; racial?: RacialOutcome | null; attributes: QuickAttribute[]; skills: QuickSkill[]; masteries: QuickMastery[] | null; provisionalResources: QuickResources; genetics?: IndividualGenetics; level?: number; budget?: QuickBudget; extreme?: ExtremeOutcome; optimization?: OptimizationOutcome; secondary?: SecondaryOutcome }[]; pending: string[];
  specialization: number; primary: number[]; secondary: number[]; masteryStatus: string; seedOverrides?: StageSeed[] | null; skillPriorities?: string[]; masteryPriorities?: string[]; genetics?: QuickGenetics; limits?: QuickLimits; originPreset?: OriginPreset; relicPlans?: InitialRelicPlan[]; profanePlans?: InitialProfanePlan[]; avatarPlans?: InitialAvatarPlan[]; firstEchoPlans?: FirstEchoPlan[]; immortalPlans?: InitialImmortalPlan[]; initialNaturals?: NaturalGrant[]; levelChoices?: LevelChoice[]; variabilityOverrides?: VariabilityOverrides; extremeChance?: number; optimization?: Optimization; relicFailures?: { slot: number; error: string }[] };
// Nível sorteado que faltar na resposta é desconhecido, nunca o nível fixo da receita.
export const candidateLevel = (preview: QuickPreview, row: QuickPreview['candidates'][number]): number | null => preview.levelChoices ? row.level ?? null : preview.level;
export const levelLabel = (preview: QuickPreview): string => preview.levelChoices ? 'sorteado' : String(preview.level);
// Atributo natural extraordinário (D09-027): concessão individual do mestre. O servidor confere tudo de novo.
export type NaturalGrant = { id: string; slot: number; kind: number; value: number; budgetCost: number; source: string };
export type NaturalPlan = { slot: number; grants: NaturalGrant[] };
export type ReviewIdentity = { name: string; description: string };
// Déficit inicial de HP ou Energy (D09-116, D09-117). Texto cru enquanto o mestre digita; só vira número ao salvar.
export type InitialInjury = { region: string; condition: string; source: string; neurological?: boolean };
// A classificação faz parte da lesão: neurológica fica fora da regeneração comum. Sem a marca, é a mesma coisa que falso.
type InjuryFacts = { region: string; condition: string; neurological?: boolean | null };
export const injuryText = (injury: InjuryFacts) => `${injury.region}: ${injury.condition}${injury.neurological ? ' (neurológica)' : ''}`;
export function injuryToday(recorded: InjuryFacts, now: InjuryFacts | undefined): string {
  if (!now) return ' (hoje, não está mais no registro da ficha)';
  if (now.region === recorded.region && now.condition === recorded.condition && !now.neurological === !recorded.neurological) return '';
  return ` (hoje, a ficha diz ${injuryText(now)}${recorded.neurological && !now.neurological ? ', sem a marca de neurológica' : ''})`;
}
export type InitialForm = { hp: string; hpSource: string; energy: string; energySource: string; hpPercent?: string; energyPercent?: string; injuries?: InitialInjury[] };
export type InitialDeficit = { amount: number; source: string };
export type InitialShare = { percent: number; source: string };
export type InitialState = { hp?: InitialDeficit; energy?: InitialDeficit; hpShare?: InitialShare; energyShare?: InitialShare; injuries?: InitialInjury[] };
export type DraftRow = { slot: number; favorite: boolean; selected: boolean; discarded: boolean; name?: string | null; description?: string | null; initialState?: InitialState };
export type ReviewRow = { initial?: InitialForm; identity?: ReviewIdentity; slot: number; favorite: boolean; selected: boolean; discarded: boolean };
export type ReviewAction = 'favorite' | 'unfavorite' | 'select' | 'unselect' | 'discard' | 'restore';
export type ReviewFilter = 'active' | 'favorites' | 'selected' | 'discarded' | 'all';
export type QuickMetric = 'hp' | 'energy' | 'limit' | 'passive' | 'for' | 'vel' | 'con' | 'pre' | 'int' | 'von' | 'potential' | 'stock';
// scope separa o que a prévia já definiu do que é calculado sem talentos, equipamento ou capacidades (D09-150).
export const metrics: { id: QuickMetric; label: string; scope: 'defined' | 'projection' }[] = [
  { id: 'hp', label: 'HP máximo preliminar', scope: 'projection' }, { id: 'energy', label: 'Energy acessível preliminar', scope: 'projection' },
  { id: 'limit', label: 'Vazão preliminar', scope: 'projection' }, { id: 'passive', label: 'Pool passivo preliminar', scope: 'projection' },
  { id: 'for', label: 'FOR base', scope: 'projection' }, { id: 'vel', label: 'VEL base', scope: 'projection' }, { id: 'con', label: 'CON base', scope: 'projection' },
  { id: 'pre', label: 'PRE base', scope: 'projection' }, { id: 'int', label: 'INT base', scope: 'projection' }, { id: 'von', label: 'VON base', scope: 'projection' },
  { id: 'potential', label: 'Potencial', scope: 'defined' }, { id: 'stock', label: 'Estoque verdadeiro de Energy', scope: 'defined' },
];
// Travar um valor conserva a origem que ele já tinha. Um pino antigo sem origem continua sem origem.
const keptOrigin = (pin?: { origin?: PinOrigin }): { origin?: PinOrigin } => pin ? pin.origin ? { origin: pin.origin } : {} : { origin: 1 };
export type ValueOrigin = 'automática' | 'manual' | 'preservada' | 'fixada, origem não registrada';
export function valueOrigin(preview: QuickPreview, slot: number, category: TransferCategory, id: string): ValueOrigin {
  const seed = (preview.seedOverrides ?? []).find(item => item.slot === slot);
  const pin = category === 'attribute' ? seed?.attributePins?.find(p => String(p.kind) === id)
    : (category === 'skill' ? seed?.skillPins : seed?.masteryPins)?.find(p => p.id === id);
  return !pin ? 'automática' : pin.origin === 2 ? 'manual' : pin.origin === 1 ? 'preservada' : 'fixada, origem não registrada';
}
// Only an explicit selection is regenerated. Existing overrides for other slots are retained.
export function stageSeeds(preview: QuickPreview, rows: ReviewRow[], seed: string, includeSkills: boolean, includeAttributes = false, lockedKinds: number[] = [], lockedSkills: string[] = [], lockedMasteries: string[] = [], includeMasteries = true): StageSeed[] | null {
  if ((!includeSkills && !includeAttributes && !includeMasteries) || (includeAttributes && !canReroll(preview, 'attributes')) || (includeSkills && !canReroll(preview, 'skills')) || (includeMasteries && !canReroll(preview, 'masteries')) || preview.masteryStatus !== 'conventional_only' || !/^\d{1,20}$/.test(seed) || BigInt(seed) > 18446744073709551615n) return null;
  const selected = filterReview(rows, 'selected');
  const ids = selected.map(row => row.slot);
  if (!ids.length || new Set(ids).size !== ids.length || ids.some(id => !preview.candidates.some(row => row.slot === id))) return null;
  if (new Set(lockedKinds).size !== lockedKinds.length || lockedKinds.some(kind => !Number.isInteger(kind) || kind < 0 || kind > 5)) return null;
  const canonical = BigInt(seed).toString();
  const result = new Map((preview.seedOverrides ?? []).map(item => [item.slot, { ...item }]));
  for (const slot of ids) {
    const old = result.get(slot);
    const attributesSeed = includeAttributes ? canonical : old?.attributesSeed;
    const pins = includeAttributes ? [...lockedKinds].sort((a, b) => a - b).map(kind => {
      const invested = preview.candidates.find(row => row.slot === slot)?.attributes.find(a => a.kind === kind)?.invested;
      return { kind, invested: invested ?? -1, ...keptOrigin(old?.attributePins?.find(pin => pin.kind === kind)) };
    }) : old?.attributePins ?? [];
    if (pins.some(pin => !Number.isSafeInteger(pin.invested) || pin.invested < 0)) return null;
    const row = preview.candidates.find(candidate => candidate.slot === slot)!;
    if (new Set(lockedSkills).size !== lockedSkills.length || new Set(lockedMasteries).size !== lockedMasteries.length
      || lockedMasteries.some(id => !Object.hasOwn(conventionalMasteries, id)) || (lockedMasteries.length > 0 && row.masteries == null)) return null;
    const skillPins = includeSkills ? [...lockedSkills].sort().map(id => ({ id, points: row.skills.find(skill => skill.id === id)?.points ?? -1, ...keptOrigin(old?.skillPins?.find(pin => pin.id === id)) })) : old?.skillPins ?? [];
    const masteryPins = includeMasteries ? [...lockedMasteries].sort().map(id => ({ id, rank: row.masteries?.find(mastery => mastery.id === id)?.rank ?? 0, ...keptOrigin(old?.masteryPins?.find(pin => pin.id === id)) })) : old?.masteryPins ?? [];
    if (skillPins.some(pin => !Number.isSafeInteger(pin.points) || pin.points < 0 || pin.points > 10)
      || masteryPins.some(pin => !Number.isSafeInteger(pin.rank) || pin.rank < 0 || pin.rank > 5)) return null;
    const seeds: StageSeed = { slot, skillsSeed: includeSkills ? canonical : old?.skillsSeed ?? null, masteriesSeed: includeMasteries ? canonical : old?.masteriesSeed ?? null,
      ...(attributesSeed != null ? { attributesSeed } : {}), ...(pins.length ? { attributePins: pins } : {}),
      ...(skillPins.length ? { skillPins } : {}), ...(masteryPins.length ? { masteryPins } : {}) };
    result.set(slot, holdOthers(preview.optimization, row, seeds, preview.seed, Object.keys(conventionalMasteries), { attributes: includeAttributes, skills: includeSkills, masteries: includeMasteries }));
  }
  return [...result.values()].sort((a, b) => a.slot - b.slot);
}

// Refuse a response that changes anything outside the explicit stage/slot boundary.
export function respectsStageLocks(before: QuickPreview, after: QuickPreview, slots: number[], includeSkills: boolean, seeds: StageSeed[], includeAttributes = false, includeMasteries = true): boolean {
  const same = (a: unknown, b: unknown) => JSON.stringify(a) === JSON.stringify(b);
  const { candidates: oldRows, seedOverrides: oldSeeds, ...oldRecipe } = before;
  const { candidates: newRows, seedOverrides: newSeeds, ...newRecipe } = after;
  if (!same(oldRecipe, newRecipe) || !same(seeds, newSeeds) || oldRows.length !== newRows.length) return false;
  // Previous seeds may be absent on a legacy preview; they are deliberately not part of oldRecipe.
  if (oldSeeds && oldSeeds.some(item => !slots.includes(item.slot) && !seeds.some(seed => same(seed, item)))) return false;
  return oldRows.every((row, i) => {
    const next = newRows[i];
    if (!next || next.slot !== row.slot || !same([row.genetics, row.level, row.budget], [next.genetics, next.level, next.budget])) return false;
    if (!slots.includes(row.slot)) return same(row, next);
    const naturals = (attributes: QuickAttribute[]) => attributes.map(a => [a.kind, a.natural, a.cost]);
    const pins = seeds.find(seed => seed.slot === row.slot)?.attributePins ?? [];
    const preserved = pins.every(pin => {
      const old = row.attributes.find(a => a.kind === pin.kind);
      const updated = next.attributes.find(a => a.kind === pin.kind);
      return old != null && updated != null && old.invested === pin.invested && same(old, updated);
    });
    const seed = seeds.find(item => item.slot === row.slot);
    const skillsPreserved = (seed?.skillPins ?? []).every(pin => {
      const old = row.skills.find(skill => skill.id === pin.id);
      const updated = next.skills.find(skill => skill.id === pin.id);
      return old != null && updated != null && old.points === pin.points && same(old, updated);
    });
    const masteriesPreserved = (seed?.masteryPins ?? []).every(pin => {
      if (row.masteries == null || next.masteries == null) return false;
      const old = row.masteries.find(mastery => mastery.id === pin.id);
      const updated = next.masteries.find(mastery => mastery.id === pin.id);
      return (old?.rank ?? 0) === pin.rank && same(old, updated);
    });
    return preserved && skillsPreserved && masteriesPreserved && (includeAttributes ? same(naturals(row.attributes), naturals(next.attributes)) : same(row.attributes, next.attributes))
      && (includeSkills || same(row.skills, next.skills))
      && (includeMasteries || same(row.masteries, next.masteries))
      && (includeSkills || includeAttributes || same(row.provisionalResources, next.provisionalResources));
  });
}

export function initialReview(preview: QuickPreview): ReviewRow[] {
  const slots = preview.candidates.map(row => row.slot);
  if (new Set(slots).size !== slots.length || slots.some(slot => !Number.isSafeInteger(slot) || slot < 0))
    throw new Error('Identidades de prévia inválidas.');
  return slots.map(slot => ({ slot, favorite: false, selected: false, discarded: false }));
}
// Local review only: partial candidates are NEVER eligible for canonical confirmation.
export function applyReview(rows: ReviewRow[], action: ReviewAction, slots: number[]): ReviewRow[] {
  const ids = new Set(slots);
  const targets = rows.filter(row => ids.has(row.slot));
  if (!slots.length || ids.size !== slots.length || targets.length !== ids.size ||
      ((action === 'select' || action === 'favorite') && targets.some(row => row.discarded))) return rows;
  return rows.map(row => !ids.has(row.slot) ? row : action === 'discard' ? { ...row, discarded: true, favorite: false, selected: false }
    : action === 'restore' ? { ...row, discarded: false } : action === 'select' ? { ...row, selected: true }
    : action === 'unselect' ? { ...row, selected: false } : { ...row, favorite: action === 'favorite' });
}
// Human-authored labels are separate from generated attributes and never canonical.
export function editIdentity(rows: ReviewRow[], slot: number, identity: ReviewIdentity): ReviewRow[] {
  if (identity.name.length > 120 || identity.description.length > 1000 || !rows.some(row => row.slot === slot && !row.discarded)) return rows;
  return rows.map(row => row.slot === slot ? { ...row, identity: { name: identity.name, description: identity.description } } : row);
}
export const emptyInitial: InitialForm = { hp: '', hpSource: '', energy: '', energySource: '' };
export function editInitial(rows: ReviewRow[], slot: number, change: Partial<InitialForm>): ReviewRow[] {
  return rows.map(row => {
    if (row.slot !== slot || row.discarded) return row;
    const { initial = emptyInitial, ...rest } = row;
    const { injuries, ...texts } = { ...initial, ...change };
    const next = { ...texts, ...(injuries?.length ? { injuries } : {}) };
    return injuries?.length || Object.values(texts).some(text => text) ? { ...rest, initial: next } : rest;
  });
}
export const maximumInjuries = 10;
// Cada lesão precisa de região, condição e fonte. Linha incompleta ou repetida não é descartada: segura o rascunho.
function parseInjuries(rows: InitialInjury[]): InitialInjury[] | null {
  const read = rows.map(row => ({ region: row.region.trim(), condition: row.condition.trim(), source: row.source.trim(), ...(row.neurological && { neurological: true }) }));
  return read.length <= maximumInjuries && new Set(read.map(row => JSON.stringify([row.region, row.condition]))).size === read.length
    && read.every(row => row.region && row.region.length <= 100 && row.condition && row.condition.length <= 300 && row.source && row.source.length <= 300) ? read : null;
}
// Vazio é o máximo. Valor sem fonte, fonte sem valor, zero ou número mal escrito são recusados, sem adivinhar.
// Cada recurso aceita o déficit em número ou a porcentagem que resta, nunca os dois. HP em 0% é estado moribundo, que este fluxo não cria.
export function parseInitial(form: InitialForm | undefined): InitialState | null | undefined {
  const read = (amount: string, source: string): InitialDeficit | null | undefined => {
    const text = amount.trim(), origin = source.trim();
    if (!text && !origin) return undefined;
    const value = Number(text.replace(',', '.'));
    return /^\d{1,10}(?:[.,]\d{1,4})?$/.test(text) && value > 0 && value <= 1000000000 && origin && origin.length <= 300 ? { amount: value, source: origin } : null;
  };
  const share = (percent: string, amount: string, source: string, least: number): InitialShare | null | undefined => {
    const text = percent.trim(), origin = source.trim();
    if (!text) return undefined;
    const value = Number(text.replace(',', '.'));
    return !amount.trim() && /^\d{1,3}(?:[.,]\d{1,2})?$/.test(text) && value >= least && value <= 100 && origin && origin.length <= 300 ? { percent: value, source: origin } : null;
  };
  const hpShare = share(form?.hpPercent ?? '', form?.hp ?? '', form?.hpSource ?? '', .01), energyShare = share(form?.energyPercent ?? '', form?.energy ?? '', form?.energySource ?? '', 0);
  if (hpShare === null || energyShare === null) return null;
  const hp = hpShare ? undefined : read(form?.hp ?? '', form?.hpSource ?? ''), energy = energyShare ? undefined : read(form?.energy ?? '', form?.energySource ?? '');
  const injuries = form?.injuries?.length ? parseInjuries(form.injuries) : undefined;
  if (hp === null || energy === null || injuries === null) return null;
  return hp || energy || hpShare || energyShare || injuries ? { ...(hp ? { hp } : {}), ...(energy ? { energy } : {}), ...(hpShare && { hpShare }), ...(energyShare && { energyShare }), ...(injuries ? { injuries } : {}) } : undefined;
}
export function toDraftRows(rows: ReviewRow[]): DraftRow[] {
  return rows.map(row => {
    const initialState = parseInitial(row.initial);
    if (initialState === null) throw new Error(`Candidato ${row.slot + 1}: confira o estado inicial. Cada recurso aceita um déficit maior que zero, com até 4 casas, ou a porcentagem que resta, com até 2 casas, e sempre a fonte. O HP não pode ficar em 0%. Cada lesão precisa de região, condição e fonte, sem repetir.`);
    return { slot: row.slot, favorite: row.favorite, selected: row.selected, discarded: row.discarded,
      name: row.identity?.name ?? null, description: row.identity?.description ?? null, ...(initialState ? { initialState } : {}) };
  });
}
export function fromDraftRows(review: DraftRow[]): ReviewRow[] {
  const text = (deficit: InitialDeficit | undefined) => deficit ? String(deficit.amount).replace('.', ',') : '';
  const percent = (share: InitialShare) => String(share.percent).replace('.', ',');
  return review.map(row => ({ slot: row.slot, favorite: row.favorite, selected: row.selected, discarded: row.discarded,
    identity: { name: row.name ?? '', description: row.description ?? '' },
    ...(row.initialState ? { initial: { hp: text(row.initialState.hp), hpSource: (row.initialState.hp ?? row.initialState.hpShare)?.source ?? '',
      energy: text(row.initialState.energy), energySource: (row.initialState.energy ?? row.initialState.energyShare)?.source ?? '',
      ...(row.initialState.hpShare && { hpPercent: percent(row.initialState.hpShare) }), ...(row.initialState.energyShare && { energyPercent: percent(row.initialState.energyShare) }),
      ...(row.initialState.injuries ? { injuries: row.initialState.injuries.map(injury => ({ ...injury })) } : {}) } } : {}) }));
}
// O servidor devolve o que guardou; vazio e nulo têm o mesmo sentido no nome e na descrição.
export function sameDraftRows(a: DraftRow[], b: DraftRow[]): boolean {
  const canonical = (rows: DraftRow[]) => JSON.stringify(toDraftRows(fromDraftRows(rows)));
  return canonical(a) === canonical(b);
}
export const sameInitial = (a?: InitialState, b?: InitialState) => {
  const text = (state?: InitialState) => JSON.stringify([state?.hp?.amount, state?.hp?.source, state?.energy?.amount, state?.energy?.source,
    state?.hpShare?.percent, state?.hpShare?.source, state?.energyShare?.percent, state?.energyShare?.source,
    state?.injuries?.map(injury => [injury.region, injury.condition, injury.source, !!injury.neurological])]);
  return text(a) === text(b);
};
export function filterReview(rows: ReviewRow[], filter: ReviewFilter): ReviewRow[] {
  return rows.filter(row => filter === 'all' || (filter === 'discarded' ? row.discarded : !row.discarded &&
    (filter === 'active' || (filter === 'favorites' ? row.favorite : row.selected))));
}
export function metricValue(row: QuickPreview['candidates'][number], metric: QuickMetric, preview?: QuickPreview): number | null {
  const resource = row.provisionalResources;
  const value = metric === 'potential' ? row.genetics?.potential ?? (preview?.genetics ? undefined : preview?.potential)
    : metric === 'stock' ? row.genetics?.energyStock ?? (preview?.genetics ? undefined : preview?.energyStock)
    : metric === 'hp' ? resource.hpMaximum : metric === 'energy' ? resource.reserve : metric === 'limit' ? resource.limit
    : metric === 'passive' ? resource.passivePool : row.attributes.find(a => a.kind === ['for', 'vel', 'con', 'pre', 'int', 'von'].indexOf(metric))?.base;
  return typeof value === 'number' && Number.isFinite(value) ? value : null;
}
export function compareMetric(preview: QuickPreview, rows: ReviewRow[], metric: QuickMetric) {
  const values = rows.map(row => ({ slot: row.slot, value: (() => {
    const candidate = preview.candidates.find(c => c.slot === row.slot);
    return candidate ? metricValue(candidate, metric, preview) : null;
  })() }));
  const measured = values.filter((row): row is { slot: number; value: number } => row.value !== null)
    .sort((a, b) => b.value - a.value || a.slot - b.slot);
  const ordered = measured.map(row => row.value);
  const n = ordered.length;
  const summary = n === 0 ? null : { min: ordered[n - 1], max: ordered[0], mean: ordered.reduce((a, b) => a + b, 0) / n,
    median: n % 2 ? ordered[Math.floor(n / 2)] : (ordered[n / 2 - 1] + ordered[n / 2]) / 2 };
  return { measured, missing: values.filter(row => row.value === null).map(row => row.slot), total: rows.length, summary };
}
// D09-155: os N primeiros de uma métrica entre os ativos. Seleciona para revisão; não aprova, descarta nem reordena.
// Quem não tem a medida não concorre. O empate no corte é resolvido pela posição do candidato e informado, nunca escondido.
export type MetricOrder = 'highest' | 'lowest';
export function topByMetric(preview: QuickPreview, rows: ReviewRow[], metric: QuickMetric, count: number, order: MetricOrder) {
  const { measured, missing } = compareMetric(preview, filterReview(rows, 'active'), metric);
  if (!Number.isInteger(count) || count < 1 || !measured.length) return null;
  const ranked = [...measured].sort((a, b) => (order === 'highest' ? b.value - a.value : a.value - b.value) || a.slot - b.slot);
  const chosen = ranked.slice(0, count), rest = ranked.slice(count);
  return { slots: chosen.map(row => row.slot), missing, tied: rest.filter(row => row.value === chosen[chosen.length - 1].value).map(row => row.slot) };
}
export function selectOnly(rows: ReviewRow[], slots: number[]): ReviewRow[] {
  const wanted = new Set(slots);
  if (!wanted.size || wanted.size !== slots.length || filterReview(rows, 'active').filter(row => wanted.has(row.slot)).length !== wanted.size) return rows;
  return rows.map(row => row.selected === wanted.has(row.slot) ? row : { ...row, selected: wanted.has(row.slot) });
}
// Explicit local export, never a canonical sheet, authorization token or replay document.
// CSV is an intentionally numeric summary; JSON includes only the selected partial projections.
export function selectedExport(preview: QuickPreview, rows: ReviewRow[]) {
  const selected = filterReview(rows, 'selected');
  if (!selected.length || new Set(selected.map(row => row.slot)).size !== selected.length) return null;
  const candidates = selected.map(row => preview.candidates.find(c => c.slot === row.slot));
  const complete = candidates.filter((c): c is QuickPreview['candidates'][number] => c !== undefined);
  if (complete.length !== candidates.length) return null;
  const initialStates = selected.flatMap(row => { const state = parseInitial(row.initial); return state ? [{ slot: row.slot, ...state, provenance: 'manual' }] : []; });
  const initialNaturals = (preview.initialNaturals ?? []).filter(grant => selected.some(row => row.slot === grant.slot));
  const payload = { kind: 'partial-preview-review', canonical: false, campaignRevision: preview.campaignRevision,
    recipeVersion: preview.recipeVersion, algorithmVersion: preview.algorithmVersion, seed: preview.seed,
    level: preview.level, potential: preview.potential, energyStock: preview.energyStock, variability: preview.variability, variabilityOverrides: preview.variabilityOverrides, extremeChance: preview.extremeChance, optimization: preview.optimization,
    specialization: preview.specialization, primary: preview.primary, secondary: preview.secondary,
    skillPriorities: preview.skillPriorities, masteryPriorities: preview.masteryPriorities, genetics: preview.genetics, limits: preview.limits, levelChoices: preview.levelChoices, originPreset: preview.originPreset,
    budget: preview.budget, pending: preview.pending, masteryStatus: preview.masteryStatus, candidates: complete,
    seedOverrides: (preview.seedOverrides ?? []).filter(item => selected.some(row => row.slot === item.slot)),
    manualIdentity: selected.filter(row => row.identity && (row.identity.name.trim() || row.identity.description.trim()))
      .map(row => ({ slot: row.slot, ...row.identity, provenance: 'manual' })),
    ...(initialStates.length ? { initialStates } : {}), ...(initialNaturals.length ? { initialNaturals } : {}) };
  const numberCell = (value: number | null) => value !== null && Number.isFinite(value) ? String(value) : '';
  const csv = ['candidate,partial,level,hpPreliminary,energyPreliminary,limitPreliminary,passivePreliminary,FOR,VEL,CON,PRE,INT,VON,potential,trueEnergyStock' + (preview.originPreset ? ',originPreset' : ''),
    ...complete.map(candidate => [numberCell(candidate.slot + 1), 'true', numberCell(candidateLevel(preview, candidate)),
      ...metrics.map(metric => numberCell(metricValue(candidate, metric.id, preview))), ...(preview.originPreset ? [Object.hasOwn(originPresets, preview.originPreset) ? preview.originPreset : ''] : [])].join(','))].join('\r\n') + '\r\n';
  return { json: JSON.stringify(payload, null, 2), csv };
}

const canonicalNaturals = (grants: NaturalGrant[]) => [...grants].sort((a, b) => a.slot - b.slot || a.kind - b.kind);
// Cada atribuição tem id próprio, novo mesmo ao repetir os valores: uma atribuição cria no máximo um NPC.
// Campo vazio ou fora do formato não vira zero nem valor padrão: sem plano, nada é enviado.
export function naturalPlan(preview: QuickPreview, slot: number, kind: string, value: string, cost: string, source: string, newId: () => string): NaturalPlan | null {
  const whole = (text: string) => /^\d{1,7}$/.test(text.trim()) ? Number(text) : NaN;
  const grant = { id: newId(), slot, kind: /^[0-5]$/.test(kind) ? Number(kind) : NaN, value: whole(value), budgetCost: whole(cost), source: source.trim() };
  if (Number.isNaN(grant.kind) || !(grant.value > 10 && grant.value <= 1000000) || !(grant.budgetCost >= 0 && grant.budgetCost <= 1000000)
    || !grant.source || grant.source.length > 300 || !preview.candidates.some(row => row.slot === slot)) return null;
  return { slot, grants: canonicalNaturals([...withoutNatural(preview, slot, grant.kind).grants, grant]) };
}
export function withoutNatural(preview: QuickPreview, slot: number, kind: number): NaturalPlan {
  return { slot, grants: (preview.initialNaturals ?? []).filter(grant => grant.slot !== slot || grant.kind !== kind) };
}
// A resposta só vale se a concessão pedida estiver lá e nada além da ficha deste candidato tiver mudado.
export function matchesNaturalPlan(before: QuickPreview, after: QuickPreview, plan: NaturalPlan): boolean {
  const same = (a: unknown, b: unknown) => JSON.stringify(a) === JSON.stringify(b);
  const recipe = (preview: QuickPreview) => ({ ...preview, candidates: undefined, initialNaturals: undefined });
  const oldRows = before.candidates, newRows = after.candidates, granted = after.initialNaturals;
  const values = (grants: NaturalGrant[]) => grants.map(grant => [grant.id, grant.slot, grant.kind, grant.value, grant.budgetCost, grant.source]);
  return same(recipe(before), recipe(after)) && same(values(granted ?? []), values(plan.grants)) && oldRows.length === newRows.length
    && oldRows.every((row, i) => row.slot === newRows[i].slot && (row.slot !== plan.slot ? same(row, newRows[i]) : same(row.genetics, newRows[i].genetics)
      && newRows[i].attributes.every(item => {
        const grant = plan.grants.find(entry => entry.slot === row.slot && entry.kind === item.kind);
        return grant ? item.natural === grant.value && item.cost === grant.budgetCost : item.natural >= 1 && item.natural <= 10;
      })));
}

// Local immutable history, never a database rollback. A save attempt establishes a new
// boundary because even a lost response may have committed the requested revision.
export type ReviewSnapshot = { result: QuickPreview; rows: ReviewRow[]; draftId: string; draftRevision: number };
export type ReviewHistory = { past: ReviewSnapshot[]; current: ReviewSnapshot; future: ReviewSnapshot[]; checkpoint: ReviewSnapshot };
export const reviewHistoryLimit = 40;
export function startReviewHistory(current: ReviewSnapshot): ReviewHistory {
  return { past: [], current, future: [], checkpoint: current };
}
function sameSnapshot(a: ReviewSnapshot, b: ReviewSnapshot): boolean {
  return a.draftId === b.draftId && a.draftRevision === b.draftRevision
    && (a.result === b.result || JSON.stringify(a.result) === JSON.stringify(b.result))
    && (a.rows === b.rows || JSON.stringify(a.rows) === JSON.stringify(b.rows));
}
export function recordReview(history: ReviewHistory, next: ReviewSnapshot): ReviewHistory {
  if (sameSnapshot(history.current, next)) return history;
  // No action may import an obsolete campaign context into an existing local session.
  if (next.result.campaignRevision !== history.current.result.campaignRevision) return history;
  return { ...history, past: [...history.past, history.current].slice(-reviewHistoryLimit), current: next, future: [] };
}
// Same population rebuilt on a newer campaign revision. Relic failures are a live diagnosis, not content.
export function samePopulation(a: QuickPreview, b: QuickPreview): boolean {
  const content = (preview: QuickPreview) => JSON.stringify({ ...preview, campaignRevision: 0, relicFailures: undefined });
  return content(a) === content(b);
}
export function undoReview(history: ReviewHistory): ReviewHistory {
  const previous = history.past.at(-1);
  if (!previous) return history;
  return { ...history, past: history.past.slice(0, -1), current: previous, future: [history.current, ...history.future] };
}
export function redoReview(history: ReviewHistory): ReviewHistory {
  const next = history.future[0];
  if (!next) return history;
  return { ...history, past: [...history.past, history.current].slice(-reviewHistoryLimit), current: next, future: history.future.slice(1) };
}
export function restoreReviewCheckpoint(history: ReviewHistory): ReviewHistory {
  return recordReview(history, history.checkpoint);
}
export function duplicateReview(history: ReviewHistory): ReviewHistory {
  return recordReview(history, { ...history.current, draftId: '', draftRevision: 0 });
}

// Portable base recipe, not a canonical CandidateTemplateRevision or a saved draft.
// Slot-specific seeds, pins, identity and review metadata are intentionally excluded.
export type QuickTemplate = { format: 'dualidade.quick-template.v1'; recipeVersion: string; algorithmVersion: number;
  level: number; potential: number; energyStock: number; variability: number; specialization: number; primary: number[]; secondary: number[]; skillPriorities?: string[]; masteryPriorities?: string[]; genetics?: QuickGenetics; limits?: QuickLimits; levelChoices?: LevelChoice[]; originPreset?: OriginPreset; variabilityOverrides?: VariabilityOverrides; extremeChance?: number; optimization?: Optimization };
const quickTemplateRecipe = 'quick-human-martial-partial-v2';
const quickTemplateKeys = ['format', 'recipeVersion', 'algorithmVersion', 'level', 'potential', 'energyStock', 'variability', 'specialization', 'primary', 'secondary'];
const skillPriorityIds = ['athletics', 'acrobatics', 'stealth', 'sleight-of-hand', 'reflexes', 'instinct', 'perception', 'investigation', 'insight', 'medicine', 'knowledge', 'manipulation', 'persuasion', 'deception', 'intimidation', 'performance'];
const optionalPriorityKeys = ['skillPriorities', 'masteryPriorities', 'genetics', 'limits', 'levelChoices', 'originPreset', 'variabilityOverrides', 'extremeChance', 'optimization'];
function validPriorities(value: unknown, allowed: string[]): value is string[] | undefined {
  return value === undefined || (Array.isArray(value) && value.every(id => typeof id === 'string' && allowed.includes(id))
    && new Set(value).size === value.length);
}
const between = (value: unknown, min: number, max: number): value is number => typeof value === 'number' && Number.isFinite(value) && value >= min && value <= max;
// Strict validation: no extra metadata, authorization, per-slot values or ambiguous duplicate choices.
export function normalizeQuickGenetics(input: unknown): QuickGenetics | null | undefined {
  if (input === undefined) return undefined;
  if (input === null || typeof input !== 'object' || Array.isArray(input)) return null;
  const g = input as Record<string, unknown>;
  if (Object.keys(g).some(k => !['potentialChoices', 'stockRange'].includes(k)) || Object.keys(g).length === 0) return null;
  const result: QuickGenetics = {};
  if (g.potentialChoices !== undefined) {
    if (!Array.isArray(g.potentialChoices) || g.potentialChoices.length < 1 || g.potentialChoices.length > 16) return null;
    const choices: { potential: number; weight: number }[] = [];
    for (const c of g.potentialChoices) {
      if (!c || typeof c !== 'object' || Array.isArray(c) || Object.keys(c).length !== 2
        || !between(c.potential, .1, 10) || !between(c.weight, 1, 1000000) || !Number.isInteger(c.weight)) return null;
      choices.push({ potential: c.potential, weight: c.weight });
    }
    if (new Set(choices.map(c => c.potential)).size !== choices.length) return null;
    result.potentialChoices = choices.sort((a,b) => a.potential-b.potential);
  }
  if (g.stockRange !== undefined) {
    const range = normalizeStockRange(g.stockRange);
    if (!range) return null;
    result.stockRange = range;
  }
  return result.potentialChoices || result.stockRange ? result : null;
}

// One line per potential/weight pair; decimal point or comma, semicolon separates the values.
export function parseGeneticsForm(text: string, minimum: string, maximum: string, mode = '', shape: { curve?: string; spread?: string; weight?: string; others?: string } = {}): QuickGenetics | null | undefined {
  const input: QuickGenetics = {};
  if (text.trim()) {
    const choices = text.trim().split(/\r?\n/).map(line => line.trim().split(';').map(v => v.trim()));
    if (choices.some(v => v.length !== 2 || !/^\d+(?:[.,]\d+)?$/.test(v[0]) || !/^\d+$/.test(v[1]))) return null;
    input.potentialChoices = choices.map(v => ({ potential: Number(v[0].replace(',', '.')), weight: Number(v[1]) }));
  }
  const range = parseStockForm({ minimum, maximum, mode, ...shape });
  if (range === null) return null;
  if (range) input.stockRange = range;
  return Object.keys(input).length ? normalizeQuickGenetics(input) : undefined;
}
// Mesmas recusas do servidor: níveis distintos, até o teto da origem, com peso inteiro. Vazio é nível fixo.
export function normalizeLevels(input: unknown, cap = 4): LevelChoice[] | null | undefined {
  if (input === undefined) return undefined;
  if (!Array.isArray(input) || input.length < 1 || input.length > cap) return null;
  const choices: LevelChoice[] = [];
  for (const item of input) {
    if (!item || typeof item !== 'object' || Array.isArray(item) || Object.keys(item).length !== 2
      || !between(item.level, 1, cap) || !Number.isInteger(item.level) || !between(item.weight, 1, 1000000) || !Number.isInteger(item.weight)) return null;
    choices.push({ level: item.level, weight: item.weight });
  }
  return new Set(choices.map(item => item.level)).size === choices.length ? choices.sort((a, b) => a.level - b.level) : null;
}
export function parseLevelsForm(text: string, cap = 4): LevelChoice[] | null | undefined {
  if (!text.trim()) return undefined;
  const lines = text.trim().split(/\r?\n/).map(line => line.trim().split(';').map(value => value.trim()));
  if (lines.some(parts => parts.length !== 2 || parts.some(part => !/^\d{1,7}$/.test(part)))) return null;
  return normalizeLevels(lines.map(([level, weight]) => ({ level: Number(level), weight: Number(weight) })), cap);
}
// A resposta repete os pesos pedidos e traz nível e orçamento em cada candidato, ou em nenhum.
export function respectsLevels(preview: QuickPreview, levels: LevelChoice[] | undefined): boolean {
  return JSON.stringify(preview.levelChoices) === JSON.stringify(levels)
    && preview.candidates.every(row => levels ? levels.some(item => item.level === row.level) && row.budget !== undefined : row.level === undefined && row.budget === undefined);
}
// Mesmas recusas do servidor: limite vazio, repetido, invertido, ou excluir e limitar ao mesmo tempo.
export function normalizeQuickLimits(input: unknown, priorities: string[] = [], masteryPriorities: string[] = []): QuickLimits | null | undefined {
  if (input === undefined) return undefined;
  const record = (value: unknown, keys: string[]): value is Record<string, unknown> => !!value && typeof value === 'object'
    && !Array.isArray(value) && Object.keys(value).every(key => keys.includes(key));
  if (!record(input, ['attributes', 'skills', 'masteries', 'secondary', 'skillGroups', 'training', 'voxRank', 'role'])) return null;
  const { attributes = [], skills = [], masteries = [] } = input;
  if (!Array.isArray(attributes) || !Array.isArray(skills) || !Array.isArray(masteries)) return null;
  const range = (item: Record<string, unknown>, low: number, high: number) => {
    const { minimum, maximum } = item;
    if ([minimum, maximum].some(value => value !== undefined && (!between(value, low, high) || !Number.isInteger(value)))
      || (minimum === undefined && maximum === undefined) || (minimum as number) > (maximum as number)) return null;
    return { ...(minimum === undefined ? {} : { minimum: minimum as number }), ...(maximum === undefined ? {} : { maximum: maximum as number }) };
  };
  const validWeight = (weight: unknown) => weight === undefined || (between(weight, 1, 1000000) && Number.isInteger(weight));
  const weightOnly = (item: Record<string, unknown>) => item.minimum === undefined && item.maximum === undefined && item.weight !== undefined;
  const kinds: AttributeLimit[] = [];
  for (const item of attributes) {
    if (!record(item, ['kind', 'minimum', 'maximum', 'weight']) || !between(item.kind, 0, 5) || !Number.isInteger(item.kind) || !validWeight(item.weight)) return null;
    const bounds = weightOnly(item) ? {} : range(item, 1, 2147483647);
    if (!bounds) return null;
    kinds.push({ kind: item.kind, ...bounds, ...(item.weight === undefined ? {} : { weight: item.weight as number }) });
  }
  const ids: SkillLimit[] = [];
  for (const item of skills) {
    if (!record(item, ['id', 'minimum', 'maximum', 'excluded', 'weight']) || typeof item.id !== 'string' || !skillPriorityIds.includes(item.id)) return null;
    if (item.excluded !== undefined) {
      if (item.excluded !== true || item.minimum !== undefined || item.maximum !== undefined || item.weight !== undefined || priorities.includes(item.id)) return null;
      ids.push({ id: item.id, excluded: true });
      continue;
    }
    // Prioridade já é o peso 4×: dois pesos na mesma perícia não têm leitura única.
    if (!validWeight(item.weight) || (item.weight !== undefined && priorities.includes(item.id))) return null;
    const bounds = weightOnly(item) ? {} : range(item, 0, 10);
    if (!bounds) return null;
    ids.push({ id: item.id, ...bounds, ...(item.weight === undefined ? {} : { weight: item.weight as number }) });
  }
  const groups: MasteryLimit[] = [];
  for (const item of masteries) {
    if (!record(item, ['id', 'weight', 'minimum', 'maximum']) || typeof item.id !== 'string' || item.weight === undefined || !validWeight(item.weight) || masteryPriorities.includes(item.id)) return null;
    const bounds = item.minimum === undefined && item.maximum === undefined ? {} : range(item, 0, 5);
    if (!bounds || !Object.hasOwn(conventionalMasteries, item.id)
      && !(Object.hasOwn(racialMasteries, item.id) && input.role !== undefined && item.weight === 1 && 'minimum' in bounds && bounds.minimum === bounds.maximum)) return null;
    groups.push({ id: item.id, weight: item.weight as number, ...bounds });
  }
  if (new Set(groups.map(item => item.id)).size !== groups.length) return null;
  if (new Set(kinds.map(item => item.kind)).size !== kinds.length || new Set(ids.map(item => item.id)).size !== ids.length) return null;
  const secondary = normalizeSecondary(input.secondary);
  const skillGroups = normalizeGroups(input.skillGroups, skillPriorityIds, ids.filter(item => item.excluded).map(item => item.id)), training = normalizeTraining(input.training, Object.keys(conventionalMasteries));
  const { voxRank, role } = input;
  if (secondary === null || skillGroups === null || training === null || voxRank !== undefined && !(between(voxRank, 1, 5) && Number.isInteger(voxRank))
    || role !== undefined && !(Number.isInteger(role) && roleNames[role as number] !== undefined)) return null;
  if (!kinds.length && !ids.length && !groups.length && !secondary && !skillGroups && !training && voxRank === undefined && role === undefined) return undefined;
  return { ...(kinds.length ? { attributes: kinds.sort((a, b) => a.kind - b.kind) } : {}),
    ...(ids.length ? { skills: ids.sort((a, b) => a.id < b.id ? -1 : 1) } : {}),
    ...(groups.length ? { masteries: groups.sort((a, b) => a.id < b.id ? -1 : 1) } : {}), ...(secondary && { secondary }), ...(skillGroups && { skillGroups }), ...(training && { training }), ...(voxRank !== undefined && { voxRank: voxRank as number }), ...(role !== undefined && { role: role as number }) };
}
// Campo vazio é "sem limite". Qualquer coisa que não seja inteiro escrito por extenso é recusada, sem adivinhar.
export function parseLimitsForm(value: (name: string) => string, priorities: string[] = [], masteryPriorities: string[] = []): QuickLimits | null | undefined {
  let valid = true;
  const read = (name: string) => {
    const text = value(name).trim();
    if (text && !/^\d{1,10}$/.test(text)) valid = false;
    return text ? Number(text) : undefined;
  };
  const bounds = (prefix: string) => {
    const minimum = read(`${prefix}-min`), maximum = read(`${prefix}-max`);
    return { ...(minimum === undefined ? {} : { minimum }), ...(maximum === undefined ? {} : { maximum }) };
  };
  const weight = (name: string) => { const amount = read(name); return amount === undefined ? {} : { weight: amount }; };
  const attributes = Array.from({ length: 6 }, (_, kind) => ({ kind, ...bounds(`limit-attribute-${kind}`), ...weight(`limit-attribute-${kind}-weight`) })).filter(item => Object.keys(item).length > 1);
  const skills = skillPriorityIds.map(id => ({ id, ...bounds(`limit-skill-${id}`), ...weight(`limit-skill-${id}-weight`), ...(value(`limit-skill-${id}-excluded`) ? { excluded: true } : {}) }))
    .filter(item => Object.keys(item).length > 1);
  // Faixa sem peso escrito vale o peso comum, 1. Racial é um campo só: o posto exato.
  const masteries = [...Object.keys(conventionalMasteries).map(id => ({ id, ...bounds(`limit-mastery-${id}`), ...weight(`limit-mastery-${id}-weight`) })),
    ...Object.keys(racialMasteries).map(id => { const exact = read(`limit-mastery-${id}-exact`); return { id, ...(exact === undefined ? {} : { minimum: exact, maximum: exact }) }; })]
    .filter(item => Object.keys(item).length > 1).map(item => ({ weight: 1, ...item }));
  const secondary = parseSecondaryForm(value), voxRank = read('vox-rank'), role = read('role');
  const skillGroups = parseGroupsForm(value, skillPriorityIds, skills.filter(item => 'excluded' in item).map(item => item.id)), training = parseTrainingForm(value, Object.keys(conventionalMasteries));
  return valid && secondary !== null && skillGroups !== null && training !== null ? normalizeQuickLimits({ attributes, skills, masteries, ...(secondary && { secondary }), ...(skillGroups && { skillGroups }), ...(training && { training }), ...(voxRank !== undefined && { voxRank }), ...(role !== undefined && { role }) }, priorities, masteryPriorities) : null;
}
// A especialização já define os seis pesos: junto dela, peso próprio de atributo é recusado.
export const weighsAttributes = (limits: QuickLimits | undefined) => (limits?.attributes ?? []).some(limit => limit.weight !== undefined);
export function limitText(limit: { minimum?: number; maximum?: number; excluded?: true; weight?: number }): string {
  const { minimum, maximum } = limit;
  // Peso 1 ao lado de uma faixa é o comum: não diz nada.
  const weight = limit.weight === 1 && (minimum !== undefined || maximum !== undefined) ? undefined : limit.weight;
  if (weight !== undefined) return minimum === undefined && maximum === undefined ? `peso ${weight}` : `${limitText({ ...limit, weight: undefined })}, peso ${weight}`;
  return limit.excluded ? 'excluída' : minimum === undefined ? `até ${maximum}` : maximum === undefined ? `pelo menos ${minimum}`
    : minimum === maximum ? `exatamente ${minimum}` : `de ${minimum} a ${maximum}`;
}
// A resposta precisa repetir os limites pedidos e cumpri-los em cada candidato.
export function respectsLimits(preview: QuickPreview, limits: QuickLimits | undefined): boolean {
  const inside = (value: number | undefined, limit: AttributeLimit | SkillLimit | MasteryLimit) => value !== undefined
    && value >= (limit.minimum ?? 0) && value <= ('excluded' in limit && limit.excluded ? 0 : limit.maximum ?? Infinity);
  const actual = normalizeQuickLimits(preview.limits, preview.skillPriorities, preview.masteryPriorities);
  return actual !== null && JSON.stringify(actual) === JSON.stringify(limits)
    && preview.candidates.every(row => row.masteries == null || row.masteries.find(item => item.id === 'vox')?.rank === limits?.voxRank)
    && respectsTraining(preview.candidates, limits?.training) && respectsSecondary(preview.candidates, limits?.secondary, preview.skillPriorities, preview.masteryPriorities)
    && preview.candidates.every(row => (limits?.attributes ?? []).every(limit => inside(row.attributes.find(item => item.kind === limit.kind)?.base, limit))
      && (limits?.skills ?? []).every(limit => inside(row.skills.find(item => item.id === limit.id)?.points ?? 0, limit))
      && (row.masteries == null || (limits?.masteries ?? []).every(limit => inside(row.masteries!.find(item => item.id === limit.id)?.rank ?? 0, limit))));
}
export function parseQuickTemplate(text: string): QuickTemplate | null {
  if (text.length > 4096) return null;
  let raw: unknown;
  try { raw = JSON.parse(text); } catch { return null; }
  if (raw === null || typeof raw !== 'object' || Array.isArray(raw)) return null;
  const t = raw as Record<string, unknown>;
  if (Object.keys(t).some(key => !quickTemplateKeys.includes(key) && !optionalPriorityKeys.includes(key)) || !quickTemplateKeys.every(key => Object.hasOwn(t, key))
    || !validPriorities(t.skillPriorities, skillPriorityIds) || !validPriorities(t.masteryPriorities, Object.keys(conventionalMasteries))
    || t.format !== 'dualidade.quick-template.v1' || t.recipeVersion !== quickTemplateRecipe || t.algorithmVersion !== 1
    || (t.originPreset !== undefined && (typeof t.originPreset !== 'string' || !Object.hasOwn(originPresets, t.originPreset)))
    || t.originPreset === 'profane-authored'
    || !between(t.level, 1, originLevelCap(t.originPreset as OriginPreset | undefined)) || !Number.isInteger(t.level) || !between(t.potential, 0.1, 10)
    || !between(t.energyStock, 0, 1000000000) || !between(t.variability, 0, 1)
    || typeof t.specialization !== 'number' || ![0, 25, 50, 75, 100].includes(t.specialization)
    || !Array.isArray(t.primary) || !Array.isArray(t.secondary)) return null;
  const genetics = normalizeQuickGenetics(t.genetics);
  if (genetics === null) return null;
  const limits = normalizeQuickLimits(t.limits, t.skillPriorities, t.masteryPriorities);
  if (limits === null || (t.specialization !== 0 && weighsAttributes(limits))) return null;
  const levelChoices = normalizeLevels(t.levelChoices, originLevelCap(t.originPreset as OriginPreset | undefined));
  if (levelChoices === null) return null;
  const variabilityOverrides = normalizeVariability(t.variabilityOverrides);
  if (variabilityOverrides === null) return null;
  if (t.extremeChance !== undefined && !validExtremeChance(t.extremeChance)) return null;
  const optimization = normalizeOptimization(t.optimization, Object.keys(conventionalMasteries));
  if (optimization === null) return null;
  const priorities: unknown[] = [...t.primary, ...t.secondary];
  const count = t.specialization === 0 ? 0 : 2;
  if (t.primary.length !== count || t.secondary.length !== count || new Set(priorities).size !== priorities.length
    || priorities.some(value => !between(value, 0, 5) || !Number.isInteger(value))) return null;
  return { format: 'dualidade.quick-template.v1', recipeVersion: quickTemplateRecipe, algorithmVersion: 1,
    level: t.level, potential: t.potential, energyStock: t.energyStock, variability: t.variability,
    specialization: t.specialization, primary: [...t.primary] as number[], secondary: [...t.secondary] as number[],
    ...(t.skillPriorities?.length ? { skillPriorities: [...t.skillPriorities].sort() } : {}),
    ...(t.masteryPriorities?.length ? { masteryPriorities: [...t.masteryPriorities].sort() } : {}), ...(genetics ? { genetics } : {}), ...(limits ? { limits } : {}), ...(levelChoices ? { levelChoices } : {}), ...(t.originPreset !== undefined ? { originPreset: t.originPreset as OriginPreset } : {}), ...(variabilityOverrides ? { variabilityOverrides } : {}), ...(t.extremeChance !== undefined ? { extremeChance: t.extremeChance } : {}), ...(optimization ? { optimization } : {}) };
}
export function exportQuickTemplate(preview: QuickPreview): string | null {
  if (preview.relicPlans || preview.profanePlans || preview.avatarPlans || preview.firstEchoPlans || preview.immortalPlans || preview.originPreset === 'profane-authored') return null;
  const text = JSON.stringify({ format: 'dualidade.quick-template.v1', recipeVersion: preview.recipeVersion,
    algorithmVersion: preview.algorithmVersion, level: preview.level, potential: preview.potential, energyStock: preview.energyStock,
    variability: preview.variability, specialization: preview.specialization, primary: preview.primary, secondary: preview.secondary,
    skillPriorities: preview.skillPriorities, masteryPriorities: preview.masteryPriorities, genetics: preview.genetics, limits: preview.limits, levelChoices: preview.levelChoices, originPreset: preview.originPreset, variabilityOverrides: preview.variabilityOverrides, extremeChance: preview.extremeChance, optimization: preview.optimization }, null, 2);
  return parseQuickTemplate(text) ? text : null;
}
export function quickTemplateRequest(template: QuickTemplate, seed: string, quantity: number, revision: number) {
  const valid = parseQuickTemplate(JSON.stringify(template));
  if (!valid || !/^\d{1,20}$/.test(seed) || BigInt(seed) > 18446744073709551615n
    || !Number.isSafeInteger(quantity) || quantity < 1 || quantity > 20 || !Number.isSafeInteger(revision) || revision < 0) return null;
  return { expectedRevision: revision, seed: BigInt(seed).toString(), quantity, level: valid.level, potential: valid.potential,
    energyStock: valid.energyStock, variability: valid.variability, specialization: valid.specialization, primary: valid.primary, secondary: valid.secondary,
    ...(valid.skillPriorities ? { skillPriorities: valid.skillPriorities } : {}),
    ...(valid.masteryPriorities ? { masteryPriorities: valid.masteryPriorities } : {}), ...(valid.genetics ? { genetics: valid.genetics } : {}), ...(valid.limits ? { limits: valid.limits } : {}), ...(valid.levelChoices ? { levelChoices: valid.levelChoices } : {}), ...(valid.originPreset ? { originPreset: valid.originPreset } : {}), ...(valid.variabilityOverrides ? { variabilityOverrides: valid.variabilityOverrides } : {}), ...(valid.extremeChance !== undefined ? { extremeChance: valid.extremeChance } : {}), ...(valid.optimization ? { optimization: valid.optimization } : {}) };
}
export function matchesQuickTemplate(preview: QuickPreview, template: QuickTemplate, seed: string, quantity: number, revision: number): boolean {
  const request = quickTemplateRequest(template, seed, quantity, revision);
  const actual = exportQuickTemplate(preview);
  return request !== null && actual !== null && JSON.stringify(parseQuickTemplate(actual)) === JSON.stringify(parseQuickTemplate(JSON.stringify(template)))
    && preview.seed === request.seed && preview.campaignRevision === revision && preview.candidates.length === quantity
    && preview.candidates.every((row, index) => row.slot === index) && (preview.seedOverrides ?? []).length === 0 && respectsExtreme(preview.candidates, preview.extremeChance);
}

// Assisted preview deliberately relaxes exactly one explicitly selected lock family.
// It is not an infeasibility proof, a minimal repair solver, or a canonical mutation.
export type AssistedPlan = { release: string; slots: number[]; seeds: StageSeed[]; includeSkills: boolean; includeAttributes: boolean; includeMasteries: boolean };
export function assistedReleaseOptions(includeSkills: boolean, includeAttributes: boolean, kinds: number[], skills: string[], masteries: string[], includeMasteries = true): string[] {
  return [...(includeAttributes ? kinds.map(kind => `attribute:${kind}`) : []),
    ...(includeSkills ? skills.map(id => `skill:${id}`) : []), ...(includeMasteries ? masteries.map(id => `mastery:${id}`) : [])];
}
export function assistedStagePlan(preview: QuickPreview, rows: ReviewRow[], seed: string, includeSkills: boolean,
  includeAttributes: boolean, kinds: number[], skills: string[], masteries: string[], release: string, includeMasteries = true): AssistedPlan | null {
  const options = assistedReleaseOptions(includeSkills, includeAttributes, kinds, skills, masteries, includeMasteries);
  if (!options.includes(release) || new Set(options).size !== options.length) return null;
  // Validate the strict plan first; a malformed lock cannot be made valid by removing it.
  if (!stageSeeds(preview, rows, seed, includeSkills, includeAttributes, kinds, skills, masteries, includeMasteries)) return null;
  const seeds = stageSeeds(preview, rows, seed, includeSkills, includeAttributes,
    kinds.filter(kind => `attribute:${kind}` !== release), skills.filter(id => `skill:${id}` !== release),
    masteries.filter(id => `mastery:${id}` !== release), includeMasteries);
  return seeds ? { release, slots: filterReview(rows, 'selected').map(row => row.slot), seeds, includeSkills, includeAttributes, includeMasteries } : null;
}
export type AssistedChange = { slot: number; property: string; before: number; after: number };
export function assistedStageChanges(before: QuickPreview, after: QuickPreview, plan: AssistedPlan): AssistedChange[] | null {
  if (!respectsStageLocks(before, after, plan.slots, plan.includeSkills, plan.seeds, plan.includeAttributes, plan.includeMasteries)) return null;
  const changes: AssistedChange[] = [];
  for (const slot of plan.slots) {
    const old = before.candidates.find(row => row.slot === slot);
    const next = after.candidates.find(row => row.slot === slot);
    if (!old || !next || old.masteries == null || next.masteries == null) return null;
    const values = (row: typeof old) => new Map<string, number>([
      ...row.attributes.map(a => [`attribute:${a.kind}`, a.invested] as const),
      ...row.skills.map(s => [`skill:${s.id}`, s.points] as const),
      ...Object.keys(conventionalMasteries).map(id => [`mastery:${id}`, row.masteries?.find(m => m.id === id)?.rank ?? 0] as const),
      ...Object.entries(row.provisionalResources).map(([id, value]) => [`resource:${id}`, value] as const),
    ]);
    const a = values(old), b = values(next);
    if (a.size !== b.size || [...a.keys()].some(key => !b.has(key))) return null;
    for (const [property, value] of a) {
      const updated = b.get(property)!;
      if (!Number.isFinite(value) || !Number.isFinite(updated)) return null;
      if (value !== updated) changes.push({ slot, property, before: value, after: updated });
    }
  }
  return changes;
}

// Manual transfer is explicit and exact, not a reroll. The whole changed category is pinned for replay.
export type TransferCategory = 'attribute' | 'skill' | 'mastery';
export type TransferPlan = { slot: number; category: TransferCategory; values: { id: string; points: number }[]; seeds: StageSeed[] };
// Vários valores do mesmo NPC de uma vez (D09-008). Categoria ausente não foi tocada.
export type EditPlan = { slot: number; edits: Partial<Record<TransferCategory, { id: string; points: number }[]>>; seeds: StageSeed[] };
const trained = (mastery: QuickMastery | undefined) => mastery ? mastery.rank - mastery.purchasedPoints : 0;
export function transferValues(preview: QuickPreview, slot: number, category: TransferCategory) {
  const row = preview.candidates.find(candidate => candidate.slot === slot);
  if (!row) return [];
  if (category === 'attribute') return row.attributes.map(a => ({ id: String(a.kind), points: a.invested }));
  if (category === 'skill') return row.skills.map(s => ({ id: s.id, points: s.points }));
  return row.masteries == null ? [] : Object.keys(conventionalMasteries).sort().map(id => ({ id, points: row.masteries!.find(m => m.id === id)?.rank ?? 0 }));
}
export const transferCaps: Record<TransferCategory, number> = { attribute: 2147483647, skill: 10, mastery: 5 };
// Quantos pontos os valores da categoria precisam somar. Naturais já pagos saem do orçamento de atributos; treino anterior de maestria entra por fora dele.
export function transferBudget(preview: QuickPreview, slot: number, category: TransferCategory): number {
  const row = preview.candidates.find(candidate => candidate.slot === slot)!, budget = row.budget ?? preview.budget;
  return category === 'attribute' ? (row.genetics?.attributeBudget ?? budget.attributes) - row.attributes.reduce((sum, a) => sum + a.cost, 0)
    : category === 'skill' ? budget.skills : budget.masteries + (row.masteries ?? []).reduce((sum, m) => sum + trained(m), 0);
}
export const trainedRank = (preview: QuickPreview, slot: number, id: string) => trained(preview.candidates.find(candidate => candidate.slot === slot)?.masteries?.find(m => m.id === id));
export function manualTransferPlan(preview: QuickPreview, rows: ReviewRow[], slot: number, category: TransferCategory,
  from: string, to: string, amount: string): TransferPlan | null {
  if (from === to || !/^\d{1,10}$/.test(amount) || Number(amount) <= 0) return null;
  const values = transferValues(preview, slot, category), n = Number(amount);
  if (![from, to].every(id => values.some(v => v.id === id))) return null;
  const plan = manualEditPlan(preview, rows, slot, { [category]: values.map(v => ({ ...v, points: v.points + (v.id === from ? -n : v.id === to ? n : 0) })) });
  return plan && { slot, category, values: plan.edits[category]!, seeds: plan.seeds };
}
export function manualEditPlan(preview: QuickPreview, rows: ReviewRow[], slot: number, asked: EditPlan['edits']): EditPlan | null {
  if (!rows.some(row => row.slot === slot && !row.discarded)) return null;
  const row = preview.candidates.find(candidate => candidate.slot === slot);
  if (!row) return null;
  const edits: EditPlan['edits'] = {};
  const touched = new Set<string>();
  for (const category of ['attribute', 'skill', 'mastery'] as const) {
    const next = asked[category];
    if (!next) continue;
    if (category === 'mastery' && preview.masteryStatus !== 'conventional_only') return null;
    const values = transferValues(preview, slot, category), cap = transferCaps[category];
    if (values.length !== (category === 'attribute' ? 6 : category === 'skill' ? 16 : 10) || JSON.stringify(values.map(v => v.id)) !== JSON.stringify(next.map(v => v.id)) || new Set(values.map(v => v.id)).size !== values.length
      || [...values, ...next].some(v => !Number.isSafeInteger(v.points) || v.points < 0 || v.points > cap)) return null;
    // O treino anterior não é ponto comprado: não sai para outra família.
    if (category === 'mastery' && next.some((v, at) => v.points < values[at].points && v.points < trainedRank(preview, slot, v.id))) return null;
    const expected = transferBudget(preview, slot, category);
    if ([values, next].some(list => list.reduce((sum, v) => sum + v.points, 0) !== expected)) return null;
    const changed = next.filter((v, at) => v.points !== values[at].points);
    if (changed.length === 0) continue;
    edits[category] = next;
    changed.forEach(v => touched.add(`${category}:${v.id}`));
  }
  if (Object.keys(edits).length === 0) return null;
  const previous = (preview.seedOverrides ?? []).find(item => item.slot === slot);
  const { attribute, skill, mastery } = edits;
  const attributesSeed = attribute ? previous?.attributesSeed ?? preview.seed : previous?.attributesSeed;
  const moved = (key: string, pin?: { origin?: PinOrigin }) => touched.has(key) ? { origin: 2 as const } : keptOrigin(pin);
  const attributePins = attribute ? attribute.map(v => ({ kind: Number(v.id), invested: v.points, ...moved(`attribute:${v.id}`, previous?.attributePins?.find(p => String(p.kind) === v.id)) })).sort((a,b) => a.kind-b.kind) : previous?.attributePins;
  const skillPins = skill ? skill.map(v => ({ id: v.id, points: v.points, ...moved(`skill:${v.id}`, previous?.skillPins?.find(p => p.id === v.id)) })).sort((a,b) => a.id < b.id ? -1 : a.id > b.id ? 1 : 0) : previous?.skillPins;
  const masteryPins = mastery ? mastery.map(v => ({ id: v.id, rank: v.points, ...moved(`mastery:${v.id}`, previous?.masteryPins?.find(p => p.id === v.id)) })).sort((a,b) => a.id < b.id ? -1 : a.id > b.id ? 1 : 0) : previous?.masteryPins;
  const edited: StageSeed = { slot, skillsSeed: skill ? previous?.skillsSeed ?? preview.seed : previous?.skillsSeed ?? null, masteriesSeed: mastery ? previous?.masteriesSeed ?? preview.seed : previous?.masteriesSeed ?? null, ...(attributesSeed != null ? { attributesSeed } : {}),
    ...(attributePins?.length ? { attributePins } : {}), ...(skillPins?.length ? { skillPins } : {}), ...(masteryPins?.length ? { masteryPins } : {}) };
  const override = holdOthers(preview.optimization, row, edited, preview.seed, Object.keys(conventionalMasteries), { attributes: !!attribute, skills: !!skill, masteries: !!mastery });
  return { slot, edits, seeds: [...(preview.seedOverrides ?? []).filter(item => item.slot !== slot), override].sort((a,b) => a.slot-b.slot) };
}
export const matchesManualTransfer = (before: QuickPreview, after: QuickPreview, plan: TransferPlan): boolean => matchesManualEdit(before, after, { slot: plan.slot, edits: { [plan.category]: plan.values }, seeds: plan.seeds });
export function matchesManualEdit(before: QuickPreview, after: QuickPreview, plan: EditPlan): boolean {
  const same = (a: unknown,b: unknown) => JSON.stringify(a) === JSON.stringify(b);
  const { candidates: oldRows, seedOverrides: oldSeeds, ...oldRecipe } = before;
  const { candidates: newRows, seedOverrides: newSeeds, ...newRecipe } = after;
  if (!same(oldRecipe,newRecipe) || !same(plan.seeds,newSeeds) || oldRows.length !== newRows.length
    || oldSeeds?.some(item => item.slot !== plan.slot && !plan.seeds.some(seed => same(item,seed)))) return false;
  return oldRows.every((row,i) => {
    const next = newRows[i];
    if (!next || next.slot !== row.slot || !same([row.genetics, row.level, row.budget], [next.genetics, next.level, next.budget])) return false;
    if (row.slot !== plan.slot) return same(row,next);
    const { attribute, skill, mastery } = plan.edits;
    if (Object.entries(plan.edits).some(([category, values]) => !same(transferValues(after,row.slot,category as TransferCategory),values))) return false;
    if (attribute) {
      if (!same(row.attributes.map(a => [a.kind,a.natural,a.cost]),next.attributes.map(a => [a.kind,a.natural,a.cost]))
        || next.attributes.some(a => a.base !== a.natural+a.invested)) return false;
    } else if (!same(row.attributes,next.attributes)) return false;
    if (!skill && !same(row.skills,next.skills)) return false;
    if (!mastery) return same(row.masteries,next.masteries);
    return next.masteries != null && new Set(next.masteries.map(m => m.id)).size === next.masteries.length
      && next.masteries.every(m => (Object.hasOwn(conventionalMasteries,m.id) || m.id === 'vox' && same(m,row.masteries?.find(old => old.id === 'vox'))) && trained(m) === trained(row.masteries?.find(old => old.id === m.id)) && m.experience === 0)
      && (!!attribute || same(row.provisionalResources,next.provisionalResources));
  });
}
