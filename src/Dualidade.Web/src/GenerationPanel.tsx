import { useEffect, useRef, useState, type FormEvent } from 'react';
import { skillLabels as skillNames } from './checks';
import type { Market } from './economy';
import { emptyPurchase, matchesPurchase, parsePurchase, type PurchasePlan, type PurchaseRecipe } from './purchase';
import { PurchasePanel, PurchasePlanView } from './PurchasePanel';
import { emptyAptitude, matchesAptitudes, parseAptitudeWeights, type AptitudeChoice } from './aptitude';
import { AptitudePanel, AptitudePlanView } from './AptitudePanel';
import type { CyberModel } from './cybernetics';
import { CyberPlanView, CyberRecipePanel, CyberTally } from './CyberRecipePanel';
import { emptyCyber, matchesCyber, parseCyber, type CyberOutcome, type CyberRecipe } from './cyberRecipe';
import { api, ApiError } from './api';
import type { Model, Definition, Assets } from './assets';
import { GenerationAlternatives, type AlternativeProposal } from './GenerationAlternatives.tsx';
import { matchesExplanation, type Explanation } from './candidateFacts';
import { GenerationExplanation } from './GenerationExplanation';
import { GenerationComparison } from './GenerationComparison';
import { InitialInjuryFields } from './InitialInjuryFields';
import { PreparedComparison } from './PreparedComparison';
import { readingText, relicReading } from './techniqueReading';
import { StarterCheckPanel } from './StarterCheckPanel';
import { MetricOptions } from './MetricOptions';
import { alternativePlan, compareAlternatives } from './generationAlternatives';
import { CompositePanel } from './CompositePanel';
import { EquipmentSetPanel } from './EquipmentSetPanel';
import { activeLocks, armorKinds, canAddCopy, chanceText, drawnRarities, equipmentPositions, exactNumber, integrityText, matchesAdvice, matchesChances, lockKey, matchesIntegrity, matchesLocks, matchesOccasional, modelName, occasionalText, parseIntegrity, parseProfile, parseWeights, pieceIntegrity, profileText, rarityName, samePiece, type EquipmentLock, type EquipmentAdvice, type EquipmentChance, type EquipmentItem, type EquipmentRecipe, type OccasionalPiece, type RarityWeight } from './equipmentSets';
import { PowerReadingPanel } from './PowerReadingPanel';
import { ScenarioPanel } from './ScenarioPanel';
import { SimilarPanel } from './SimilarPanel';
import { ManualEditor } from './ManualEditor';
import { StarterPowerPanel } from './SheetPowerPanel';
import { SheetExplanationPanel } from './SheetExplanationPanel';
import { InitialDeficits } from './InitialDeficits';
import { StockFields } from './StockFields';
import { VariabilityFields } from './VariabilityFields';
import { presetInitial, statePresetOf, statePresets, type StatePreset } from './statePresets';
import { TalentPreferencePanel } from './TalentPreferencePanel';
import { TalentSetPanel } from './TalentSetPanel';
import { groupSlots, groupText, trainingText } from './groupsAndTraining';
import { depthText, formOf, generatorTalents, basisNames, catalogText, matchesTalentPlan, pairText, parsePreferences, strandedPreferences, talentModes, unrecognized, type Authorization, type TalentForm, type TalentPlan, type TalentPreference } from './talentPreferences';
import { CharacterRecipePanel } from './CharacterRecipePanel';
import { ArchetypePanel } from './ArchetypePanel';
import { archetypeOf } from './archetypes';
import { racialFamilies } from './racialAbilities';
import { bodyText, emptyNarrative, matchesNarrative, parseNarrative, type NarrativeBody, type NarrativeRecipe } from './narrative';
import { NarrativePanel } from './NarrativePanel';
import { defaultInjuryWeights, injuryAtLeastOne, injuryEffectiveText, injuryKinds, injuryShares, matchesUnavailable, injuryText as priorInjuryText, legendaryText, matchesInjury, matchesLegendary, parseInjuryWeights, parsePercent, parsePriceLimit, rareCount, type InjuryOutcome, type InjuryRecipe, type LegendaryOutcome, type LegendaryRecipe } from './rareEvents';
import { effectRow, optimizationText, outcomeText, parseOptimizationForm, respectsOptimization } from './optimization';
import { OptimizationFields } from './OptimizationFields';
import { atLeastOne, extremeCount, extremeText, parseExtremeChance, respectsExtreme } from './extreme';
import { parseSecondaryForm, secondaryOutcomeText, secondaryText } from './secondaryTraining';
import { canReroll, parseVariabilityForm, variabilityNames, variabilityText, type VariabilityCategory } from './variability';
import { readRecipeForm } from './characterRecipe';
import type { Character, Talent } from './mesa';
import { TemplateKitUse } from './TemplateKit';
import { TemplateLibraryPanel, TemplateSaveForm } from './TemplateLibraryPanel';
import { fillRecipeForm, recipeOf, toQuickTemplate, type LibraryTemplate, type TemplateKit, type TemplatePage, type TemplateRecipe } from './templateLibrary';
import { GenerationStatisticsPanel } from './GenerationStatisticsPanel';
import { GenerationOddsTable } from './GenerationOddsTable';
import { SampleOddsPanel } from './SampleOddsPanel';
import { GenerationLimitCheck } from './GenerationLimitCheck';
import { GenerationNaturalGrants, NaturalGrantList } from './GenerationNaturalGrants';
import { matchesLimitCheck, matchesOdds, pinCheckFor, pinConflictText, type LimitCheck, type LimitRef, type PinCheck, type QuickOdds } from './generationStatistics';

import { injuryText, initialReview, applyReview, filterReview, compareMetric, topByMetric, selectOnly, type MetricOrder, metrics, selectedExport, editIdentity, editInitial, emptyInitial, toDraftRows, fromDraftRows, sameDraftRows, sameInitial, type DraftRow, type InitialForm, type InitialState, stageSeeds, respectsStageLocks,
  startReviewHistory, recordReview, samePopulation, undoReview, redoReview, restoreReviewCheckpoint, duplicateReview, conventionalMasteries,
  parseQuickTemplate, exportQuickTemplate, quickTemplateRequest, matchesQuickTemplate, parseGeneticsForm, parseLimitsForm, respectsLimits, parseLevelsForm, respectsLevels, candidateLevel, levelLabel, weighsAttributes, limitText, masteryName, originNature, planLevelCap, racialText, roleNames, originPresets, canConfirmOrigin, originLevelCap, supportsInitialVox, supportsInitialRelic, validHighRelicChoices, highRelicSelection, validProfaneChoices, profaneSelection, validAvatarChoices, avatarSelection, matchesAvatarPreparation, supportsFirstEcho, validFirstEchoChoices, firstEchoSelection, matchesFirstEchoPreparation, validImmortalChoices, immortalSelection, matchesImmortalPreparation, type InitialImmortal, type PreparedImmortality, type InitialFirstEchoChoice, type PreparedFirstEcho, type InitialAvatar, type AvatarAcquisition, type InitialProfane, type InitialProfanePlan, type InitialRelic, type InitialRelicPlan, type OriginPreset,
  assistedReleaseOptions, assistedStagePlan, assistedStageChanges, type AssistedChange,
  matchesNaturalPlan, type NaturalGrant, type NaturalPlan, type LevelChoice, transferValues, valueOrigin, manualTransferPlan, matchesManualTransfer, matchesManualEdit, type EditPlan, type TransferCategory,
  type QuickPreview, type QuickLimits, type StageSeed, type IndividualGenetics, type ReviewFilter, type ReviewAction, type QuickMetric, type ReviewRow } from './generationReview';

const attributes = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const resourceLabels: Record<string, string> = { hpMaximum: 'HP máximo', currentHp: 'HP atual', reserve: 'Reserva', currentEnergy: 'Energy atual',
  protected: 'Energy protegida', limit: 'Vazão', control: 'Controle (fração)', passivePool: 'Pool passivo' };
const templateLabels = { attributes, skills: skillNames };
const limitName = (ref: LimitRef) => ref.skill === undefined ? attributes[ref.attribute ?? -1] ?? '?' : skillNames[ref.skill] ?? ref.skill;
function assistedPropertyLabel(property: string) {
  const [category, id] = property.split(':');
  return category === 'attribute' ? `Investimento ${attributes[Number(id)]}` : category === 'skill' ? `Perícia ${skillNames[id] ?? id}`
    : category === 'mastery' ? `Maestria ${conventionalMasteries[id] ?? id}` : resourceLabels[id] ?? property;
}
function comparisonLabel(property: string) {
  const [category, id] = property.split(':');
  return category === 'level' ? 'Nível' : category === 'potential' ? 'Potencial' : category === 'stock' ? 'Estoque verdadeiro de Energy'
    : category === 'natural' ? `${attributes[Number(id)]} natural` : category === 'cost' ? `Custo do natural de ${attributes[Number(id)]}`
    : category === 'base' ? `${attributes[Number(id)]} base` : category === 'modifier' ? `MOD de ${attributes[Number(id)]}`
    : property === 'resource:reserve' ? 'Energy acessível (reserva)' : property === 'resource:control' ? 'Controle' : assistedPropertyLabel(property);
}
const pendingLabels: Record<string, string> = { immortal_materialization: 'Imortalidade histórica ainda não confirmada', first_echo_materialization: 'Primeiro Eco histórico ainda não confirmado', avatar_materialization: 'Aquisição real de Avatar ainda não registrada', profane_materialization: 'Registro conjunto de Inata e Relíquia', relic_materialization: 'Vínculo de Relíquia ainda não registrado', racial_materialization: 'Materialização racial', masteries: 'Maestrias', talents: 'Talentos', equipment: 'Equipamentos', capabilities: 'Capacidades',
  final_resources: 'Recursos definitivos', power_index: 'Índice de Poder', replay: 'Rascunho reproduzível', confirmation: 'Confirmação' };
type QuickDraft = { draftId: string; draftRevision: number; currentCampaignRevision: number; requiresRevalidation: boolean;
  staleReason?: string | null; preview: QuickPreview; review: DraftRow[] };
type EquipmentChoice = EquipmentItem;
type EquipmentPlan = { items: { modelId: string; version: string; name: string; placement: number; quantity: number; integrity: number; maximumIntegrity?: number | null; weightKg: number }[];
  weightKg: number; comfortableKg: number; transportKg: number; totalPrice: number | null; handsUsed: number; chances?: EquipmentChance[]; legendary?: LegendaryOutcome; advice?: EquipmentAdvice[]; occasional?: OccasionalPiece[] };
type VoxPin = { id: string; version: string };
const voxFunctions = ['dano', 'área', 'controle', 'proteção', 'cura', 'mobilidade', 'investigação', 'utilidade narrativa'];
type VoxPayment = { status: 'payable' | 'blocked' | 'unknown'; cost: number | null; limit: number | null; balance: number | null; diagnostic: string | null };
type VoxPolicy = 'fit' | 'uniform' | 'prefer-payable' | 'only-payable';
type VoxPlan = { learningSlots: number; learned: { pin: VoxPin; name: string; grade: number; learningIntelligence: number; hasActionAdapter: boolean; hasReactionAdapter: boolean; payment?: VoxPayment }[]; assisted?: { maximumNew: number; eligible: number; intelligenceExcluded: VoxPin[]; policy?: VoxPolicy; fits?: { pin: VoxPin; functions: number[]; structured: boolean; value: number }[] | null; initiallyPayable?: number; paymentBlocked?: number; paymentUnknown?: number } };
type InitialAcceptanceCapacity = { name: string; source: string; fixedReferenceCost: number | null; variableReference: boolean };
type InitialInnate = { slot: number; name: string; concept: string; description: string; limitations: string };
type StarterRequest = { expectedDraftRevision: number; expectedCampaignRevision: number; review: DraftRow[]; equipment?: EquipmentChoice[]; assistedEquipment?: boolean; assistedRarityWeights?: RarityWeight[]; equipmentLocks?: EquipmentLock[]; legendaryEquipment?: LegendaryRecipe; priorInjury?: InjuryRecipe; narrative?: NarrativeRecipe; talentDepth?: number; voxPercent?: number; cybernetics?: CyberRecipe; purchase?: PurchaseRecipe; aptitudeWeights?: number[]; talentPreferences?: TalentPreference[]; initialVox?: VoxPin[]; assistedVoxLimit?: number; assistedVoxPolicy?: VoxPolicy; initialAcceptanceCapacities?: InitialAcceptanceCapacity[]; initialInnates?: InitialInnate[]; initialRelics?: InitialRelic[]; initialProfanes?: InitialProfane[]; initialAvatars?: InitialAvatar[]; avatarCommand?: string; initialFirstEchoes?: InitialFirstEchoChoice[]; initialImmortals?: InitialImmortal[]; immortalCommand?: string };
type StarterPreview = { draftId: string; draftRevision: number; campaignRevision: number; seal: string;
  candidates: { slot: number; name: string; privateDescription: string; talents: { id: string; name: string; effect: string; version: string }[];
    spent: { attributes: number; skills: number; masteries: number; talents: number }; hp: number; energy: number; genetics?: IndividualGenetics; level?: number; priorInjury?: InjuryOutcome; priorInjuryUnavailable?: number; priorInjuryEffective?: number; body?: NarrativeBody; cybernetics?: CyberOutcome; purchase?: PurchasePlan; aptitudes?: AptitudeChoice[]; talentPlan?: TalentPlan; initialNaturals?: NaturalGrant[]; equipment?: EquipmentPlan; vox?: VoxPlan; initialAcceptanceCapacities?: InitialAcceptanceCapacity[]; initialInnate?: InitialInnate; initialRelic?: InitialRelicPlan; initialProfane?: InitialProfanePlan; avatarAcquisition?: AvatarAcquisition; initialFirstEcho?: PreparedFirstEcho; immortality?: PreparedImmortality; initialState?: InitialState; initialDeficits?: Pick<InitialState, 'hp' | 'energy'> }[] };
type ConfirmationReadiness = { draftId: string; draftRevision: number; campaignRevision: number; canConfirm: boolean;
  pending: string[]; selected: { slot: number; talentPointsRequired: number; blockers: string[] }[]; blockers: string[];
  currentTalentDefinitions: number; talentDefinitionsWithGenerationEvidence: number };
const readinessLabels: Record<string, string> = {
  generation_candidate_already_confirmed: 'Candidato já confirmado neste rascunho; desmarque-o para continuar.',
  generation_relic_unavailable: 'Relíquia indisponível.',
  generation_relic_identity_unverified: 'Identidade da Relíquia não verificada.',
  generation_quick_draft_content_changed: 'A Relíquia diverge do plano salvo.',
  partial_preview: 'A prévia ainda é parcial.', authoritative_replay_unavailable: 'Reconstrução integral autorizada ainda indisponível.',
  unsafe_boundary: 'A campanha não está em uma janela segura de confirmação.', catalog_invalid: 'Catálogo inválido; revisão necessária.',
  talent_generation_evidence_unavailable: 'Sem evidência completa de geração automática de talentos nesta consulta.',
  selection_empty: 'Nenhum candidato ativo selecionado.', name_required_or_invalid: 'Nome obrigatório, sem espaços nas extremidades, até 100 caracteres.',
  description_mapping_unavailable: 'Descrição manual ainda sem conversão canônica garantida.', talent_budget_unallocated: 'Orçamento de talentos não alocado.',
};
type DraftSummary = { draftId: string; draftRevision: number; campaignRevision: number; requiresRevalidation: boolean;
  level: number; seed: string; quantity: number; selected: number; favorites: number; discarded: number; staleReason?: string | null; levelDrawn?: boolean };
type DraftPage = { currentCampaignRevision: number; items: DraftSummary[]; next: string | null };
const levelWeights = (choices: LevelChoice[]) => choices.map(item => `N${item.level} peso ${item.weight}`).join(', ');
const fromDraft = (draft: QuickDraft): ReviewRow[] => fromDraftRows(draft.review);
export function GenerationPanel({ campaign, revision, models = [], definitions = [], relics = [], archive, characters = [], talents = [], cyberModels = [], markets = [], masteries, authorizations }: { masteries?: { id: string; name: string }[] | null; markets?: Market[]; cyberModels?: CyberModel[]; archive?: Assets['private']; campaign: string; revision: number; characters?: Character[]; talents?: Talent[]; authorizations?: Authorization[] | null; models?: Model[]; definitions?: Definition[]; relics?: Assets['relics'] }) {
  const [result, setResult] = useState<QuickPreview | null>(null);
  const [error, setError] = useState('');
  const [pending, setPending] = useState(false);
  const inFlight = useRef(false);
  const [formOdds, setFormOdds] = useState<(QuickOdds & { request: { limits?: QuickLimits } }) | null>(null);
  const [limitCheck, setLimitCheck] = useState<LimitCheck | null>(null);
  const [specialization, setSpecialization] = useState(0);
  const [originPreset, setOriginPreset] = useState<OriginPreset | undefined>(undefined);
  const [quantity, setQuantity] = useState('3');
  const [level, setLevel] = useState('1');
  const [avatarMode, setAvatarMode] = useState<'none' | 'martial' | 'supernatural' | 'echo-martial' | 'echo-supernatural' | 'immortal'>('none');
  const authoredAvatar = (avatarMode === 'martial' || avatarMode === 'supernatural') && supportsInitialRelic(originPreset)
  const authoredEcho = supportsFirstEcho(originPreset) && (avatarMode === 'echo-martial' && supportsInitialRelic(originPreset) || avatarMode === 'echo-supernatural');
  const echoRelic = authoredEcho && avatarMode === 'echo-supernatural' && supportsInitialRelic(originPreset);
  const authoredImmortal = avatarMode === 'immortal' && supportsInitialRelic(originPreset);
  const authoredProfane = originPreset === 'profane-authored';
  const highRelic = !authoredAvatar && !authoredEcho && !authoredImmortal && supportsInitialRelic(originPreset) && Number(level) > 4;
  const relicOptions = relics.filter(r => !r.bondId && !r.bearerId && !['destruído', 'indisponível'].includes(r.integrityBand) && r.techniqueId);
  const choiceCount = Math.min(20, Math.max(0, Math.floor(Number(quantity) || 0)));
  const [loadedDraft, setLoadedDraft] = useState<QuickDraft | null>(null);
  const [draftBusy, setDraftBusy] = useState(false);
  const [loadingDraft, setLoadingDraft] = useState(false);
  const [epoch, setEpoch] = useState(0);
  const [loadId, setLoadId] = useState('');
  const [draftPage, setDraftPage] = useState<DraftPage | null>(null);
  const [templateText, setTemplateText] = useState('');
  const [templateSeed, setTemplateSeed] = useState('1');
  const [templateQuantity, setTemplateQuantity] = useState('3');
  const importedTemplate = parseQuickTemplate(templateText);
  const [library, setLibrary] = useState<TemplatePage | null>(null);
  // Conjuntos citados pelo último template usado. Trocar a receita por outra fonte solta a referência.
  const [kit, setKit] = useState<{ name: string; kit: TemplateKit } | null>(null);
  const recipeForm = useRef<HTMLFormElement>(null);
  const panel = useRef<HTMLElement>(null);
  const [prefill, setPrefill] = useState<{ recipe: TemplateRecipe; note: string } | null>(null);
  // Roda depois que origem, nível e especialização já desenharam os campos que dependem deles.
  useEffect(() => { if (prefill && recipeForm.current) fillRecipeForm(recipeForm.current, prefill.recipe); }, [prefill]);
  function openInForm(item: LibraryTemplate) {
    if (item.recipe) fillForm(item.recipe, `“${item.name}, versão ${item.revision}”. Ajuste, gere a prévia e salve como versão nova ou template novo. O template continua como está.`, item);
  }
  function fillForm(recipe: TemplateRecipe, note: string, item?: LibraryTemplate) {
    setKit(item?.kit ? { name: item.name!, kit: item.kit } : null);
    setOriginPreset(recipe.originPreset); setAvatarMode('none'); setLevel(String(recipe.level)); setSpecialization(recipe.specialization);
    setFormOdds(null); setLimitCheck(null); setError(''); setPrefill({ recipe, note });
  }
  // Arquétipo e template inicial só trocam preferências: origem, nível e condição excepcional da tela ficam como estão.
  function fillPreferences(recipe: TemplateRecipe, note: string) {
    setSpecialization(recipe.specialization); setFormOdds(null); setLimitCheck(null); setError(''); setPrefill({ recipe, note });
  }
  const readForm = () => recipeForm.current && readRecipeForm(new FormData(recipeForm.current), Number(level), specialization, originPreset);
  async function generateFromTemplate(template = importedTemplate, seed = templateSeed, quantity = Number(templateQuantity), item?: LibraryTemplate) {
    if (inFlight.current || draftBusy || !template) return;
    const request = quickTemplateRequest(template, seed, quantity, revision);
    if (!request) { setError('Seed ou quantidade do template inválida.'); return; }
    inFlight.current = true; setPending(true); setError('');
    try {
      const next = await api<QuickPreview>(`/api/campaigns/${campaign}/generation/quick-preview`, request);
      if (!matchesQuickTemplate(next, template, seed, quantity, revision))
        throw new Error('Resposta incompatível com o template. A prévia anterior foi preservada.');
      setKit(item?.kit ? { name: item.name!, kit: item.kit } : null); setLoadedDraft(null); setResult(next); setEpoch(old => old + 1);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível gerar pelo template.'); }
    finally { inFlight.current = false; setPending(false); }
  }
  async function listDrafts(after?: string) {
    if (inFlight.current || draftBusy) return;
    inFlight.current = true; setLoadingDraft(true); setError('');
    try {
      const page = await api<DraftPage>(`/api/campaigns/${campaign}/generation/quick-drafts${after ? `?after=${encodeURIComponent(after)}` : ''}`);
      if (page.currentCampaignRevision !== revision) throw new Error('A campanha mudou. Atualize a lista.');
      setDraftPage(page);
    } catch (e) { setDraftPage(null); setError(e instanceof Error ? e.message : 'Não foi possível listar rascunhos.'); }
    finally { inFlight.current = false; setLoadingDraft(false); }
  }
  async function revalidateDraft(item: DraftSummary) {
    if (inFlight.current || draftBusy) return;
    inFlight.current = true; setLoadingDraft(true); setError('');
    try {
      const draft = await api<QuickDraft>(`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(item.draftId)}/revalidate`, {
        expectedDraftRevision: item.draftRevision, expectedCampaignRevision: revision,
      });
      if (draft.draftId !== item.draftId || draft.requiresRevalidation || draft.currentCampaignRevision !== revision || draft.preview.campaignRevision !== revision)
        throw new Error('Resposta incompatível. Atualize a lista e reabra o rascunho.');
      setDraftPage(null); setLoadedDraft(draft); setResult(draft.preview); setEpoch(old => old + 1);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível revalidar.'); }
    finally { inFlight.current = false; setLoadingDraft(false); }
  }
  async function copyRevision(item: DraftSummary, sourceRevision: number) {
    if (inFlight.current || draftBusy || !Number.isSafeInteger(sourceRevision) || sourceRevision < 1 || sourceRevision > item.draftRevision) return;
    inFlight.current = true; setLoadingDraft(true); setError('');
    try {
      const draft = await api<QuickDraft>(`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(item.draftId)}/revisions/${sourceRevision}/copy-preview?expectedCampaignRevision=${revision}`);
      if (draft.draftId !== item.draftId || draft.draftRevision !== sourceRevision || draft.requiresRevalidation
        || draft.currentCampaignRevision !== revision || draft.preview.campaignRevision !== revision)
        throw new Error('A resposta não corresponde à revisão solicitada.');
      // Keep the review metadata, but deliberately detach the source identity before saving.
      setLoadedDraft({ ...draft, draftId: '', draftRevision: 0 }); setResult(draft.preview); setEpoch(old => old + 1);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível abrir a revisão como cópia.'); }
    finally { inFlight.current = false; setLoadingDraft(false); }
  }
  async function reopenDraft(id: string) {
    if (inFlight.current || draftBusy) return;
    inFlight.current = true; setLoadingDraft(true); setError('');
    try {
      const draft = await api<QuickDraft>(`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(id.trim())}`);
      // Historical snapshots remain readable. Stale snapshots are mounted read-only below;
      // they cannot be copied, revalidated, saved, regenerated or confirmed.
      setLoadedDraft(draft); setResult(draft.preview); setEpoch(old => old + 1);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível abrir o rascunho.'); }
    finally { inFlight.current = false; setLoadingDraft(false); }
  }
  async function preview(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (inFlight.current || draftBusy) return;
    const data = new FormData(event.currentTarget);
    const primary = specialization ? [Number(data.get('primary1')), Number(data.get('primary2'))] : [];
    const secondary = specialization ? [Number(data.get('secondary1')), Number(data.get('secondary2'))] : [];
    if (specialization && new Set([...primary, ...secondary]).size !== 4) {
      setError('Escolha quatro atributos distintos para as prioridades. A revisão anterior, se existir, foi preservada.'); return;
    }
    const genetics = parseGeneticsForm(String(data.get('potentialChoices') ?? ''), String(data.get('stockMinimum') ?? ''), String(data.get('stockMaximum') ?? ''), String(data.get('stockMode') ?? ''),
      { curve: String(data.get('stockCurve') ?? ''), spread: String(data.get('stockSpread') ?? ''), weight: String(data.get('stockWeight') ?? ''), others: String(data.get('stockOthers') ?? '') });
    if (genetics === null) {
      setError('Genética inválida: use potencial;peso por linha e, no estoque, mínimo e máximo inteiros com o valor mais comum entre eles. A prévia anterior foi preservada.'); return;
    }
    const choices: InitialRelic[] | undefined = highRelic || authoredProfane || authoredAvatar && avatarMode === 'supernatural' || echoRelic ? Array.from({ length: choiceCount }, (_, slot) => ({
      slot, relicId: String(data.get(`relic-${slot}`) ?? ''), personalizedForm: String(data.get(`form-${slot}`) ?? ''),
      consent: data.has(`consent-${slot}`), source: String(data.get(`source-${slot}`) ?? ''),
    })) : undefined;
    if (choices && (!validHighRelicChoices(choices, Number(quantity)) || choices.some(choice => !relicOptions.some(r => r.id === choice.relicId)))) {
      setError('Escolha uma Relíquia disponível distinta por candidato, com forma e consentimento atestado com fonte.'); return;
    }
    const profanes: InitialProfane[] | undefined = authoredProfane ? choices!.map(relic => ({
      slot: relic.slot, transformationSource: String(data.get(`transformation-${relic.slot}`) ?? ''),
      innate: { slot: relic.slot, name: String(data.get(`innate-name-${relic.slot}`) ?? '').trim(),
        concept: String(data.get(`innate-concept-${relic.slot}`) ?? ''), description: String(data.get(`innate-description-${relic.slot}`) ?? ''),
        limitations: String(data.get(`innate-limitations-${relic.slot}`) ?? '') }, relic,
    })) : undefined;
    if (profanes && !validProfaneChoices(profanes, Number(quantity))) {
      setError('Declare a transformação e a Inata própria de cada Profano, além da Relíquia consentida.'); return;
    }
    const avatars: InitialAvatar[] | undefined = authoredAvatar ? Array.from({ length: choiceCount }, (_, slot) => ({
      acquisition: { slot, moment: String(data.get(`avatar-moment-${slot}`) ?? ''), source: String(data.get(`avatar-source-${slot}`) ?? '') },
      relic: choices?.[slot] ?? null,
    })) : undefined;
    if (avatars && (!validAvatarChoices(avatars, Number(quantity)) || Number(level) > planLevelCap(avatarMode, originPreset))) {
      setError(`Declare momento e fonte da aquisição de cada Avatar. O nível vai até ${planLevelCap(avatarMode, originPreset)}.`); return;
    }
    const echoes: InitialFirstEchoChoice[] | undefined = authoredEcho ? Array.from({ length: choiceCount }, (_, slot) => ({
      acquisition: { slot, moment: String(data.get(`echo-moment-${slot}`) ?? ''), source: String(data.get(`echo-source-${slot}`) ?? '') },
      relic: choices?.[slot] ?? null,
    })) : undefined;
    if (echoes && (!validFirstEchoChoices(echoes, Number(quantity), originPreset) || Number(level) < 1 || Number(level) > planLevelCap(avatarMode, originPreset))) {
      setError(`Declare momento e fonte do Primeiro Eco histórico de cada candidato. O nível vai até ${planLevelCap(avatarMode, originPreset)}.`); return;
    }
    const immortals: InitialImmortal[] | undefined = authoredImmortal ? Array.from({ length: choiceCount }, (_, slot) => ({
      slot, moment: String(data.get(`immortal-moment-${slot}`) ?? ''), source: String(data.get(`immortal-source-${slot}`) ?? ''),
      ageAtAcquisition: String(data.get(`immortal-age-${slot}`) ?? '').trim() === '' ? NaN : Number(data.get(`immortal-age-${slot}`)),
      memoriesSacrificed: data.has(`immortal-memories-${slot}`),
    })) : undefined;
    if (immortals && (!validImmortalChoices(immortals, Number(quantity), originPreset) || Number(level) < 1 || Number(level) > 6)) {
      setError('Declare momento, fonte, idade de aquisição e sacrifício memorial de cada Imortal. Neste adaptador, N1–N6.'); return;
    }
    if (parseSecondaryForm(name => String(data.get(name) ?? '')) === null) {
      setError('Confira a competência secundária: chance acima de 0 e até 100%, com pontos de perícia de 1 a 10, posto de maestria de 1 a 5, ou os dois.'); return;
    }
    const limits = parseLimitsForm(name => String(data.get(name) ?? ''), data.getAll('skillPriority').map(String), data.getAll('masteryPriority').map(String));
    if (limits === null) {
      setError('Confira os limites: inteiros, mínimo até o máximo, perícia de 0 a 10. Uma perícia excluída não pode ser prioritária nem ter limite; peso vai de 1 a 1.000.000 e não se soma à prioridade, nas perícias e nas maestrias.'); return;
    }
    if (specialization && weighsAttributes(limits)) {
      setError('A especialização já define o peso dos seis atributos. Use a especialização ou os pesos por atributo.'); return;
    }
    const levelChoices = parseLevelsForm(String(data.get('levelChoices') ?? ''), originLevelCap(originPreset));
    if (levelChoices === null) {
      setError(`Confira o sorteio de nível: uma linha por nível, de 1 a ${originLevelCap(originPreset)}, sem repetir, com peso inteiro de 1 a 1.000.000.`); return;
    }
    if (levelChoices && (highRelic || profanes || avatars || echoes || immortals)) {
      setError('O nível não pode ser sorteado junto de Relíquia, Profano, Avatar, Primeiro Eco ou Imortalidade planejados. Use o nível fixo.'); return;
    }
    const variabilityOverrides = parseVariabilityForm(name => String(data.get(name) ?? ''));
    if (variabilityOverrides === null) {
      setError('Confira a variabilidade por categoria: cada valor vai de 0 a 1, ou fica em branco para usar a geral.'); return;
    }
    const extremeChance = parseExtremeChance(String(data.get('extremeChance') ?? ''));
    if (extremeChance === null) {
      setError('Confira a chance de especialização extrema: acima de 0 e até 100, com até quatro casas, ou em branco para não autorizar.'); return;
    }
    if (extremeChance !== undefined && (highRelic || profanes || avatars || echoes || immortals)) {
      setError('A especialização extrema não pode ser sorteada junto de Relíquia, Profano, Avatar, Primeiro Eco ou Imortalidade planejados. Deixe a chance em branco.'); return;
    }
    const optimization = parseOptimizationForm(name => String(data.get(name) ?? ''), Object.keys(conventionalMasteries));
    if (optimization === null) {
      setError('Confira a escolha inteligente: qualidade e coerência de 0 a 100, focos de 0 a 10 e pelo menos um foco acima de zero.'); return;
    }
    if (optimization && immortals) {
      setError('A escolha inteligente não trabalha junto da Imortalidade planejada, que tem mínimos próprios de atributo. Deixe a qualidade em branco.'); return;
    }
    const request = {
      expectedRevision: revision, seed: String(data.get('seed')), quantity: Number(data.get('quantity')),
      level: Number(data.get('level')), potential: Number(data.get('potential')), energyStock: Number(data.get('energyStock')),
      variability: Number(data.get('variability')), variabilityOverrides, extremeChance, optimization, specialization, primary, secondary,
      skillPriorities: data.getAll('skillPriority').map(String), masteryPriorities: data.getAll('masteryPriority').map(String), genetics, limits, levelChoices, originPreset, initialRelics: highRelic ? choices : undefined, initialProfanes: profanes, initialAvatars: avatars, initialFirstEchoes: echoes, initialImmortals: immortals,
    };
    // Conferir não gera nada: a prévia aberta continua como está.
    const intent = (event.nativeEvent as SubmitEvent).submitter?.getAttribute('value');
    if (intent === 'limits') {
      if (!limits) { setError('Preencha pelo menos um limite em “Limites por atributo e perícia” para conferir.'); return; }
      inFlight.current = true; setPending(true); setError(''); setLimitCheck(null);
      try {
        const check = await api<LimitCheck>(`/api/campaigns/${campaign}/generation/quick-limits-check`, request);
        if (!matchesLimitCheck(check, limits, genetics?.potentialChoices?.map(choice => choice.potential) ?? [request.potential], revision, levelChoices)) throw new Error('Resposta incompatível com os limites pedidos.');
        setLimitCheck(check);
      } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível conferir os limites.'); }
      finally { inFlight.current = false; setPending(false); }
      return;
    }
    if (intent === 'odds') {
      inFlight.current = true; setPending(true); setError(''); setFormOdds(null);
      try {
        const odds = await api<QuickOdds>(`/api/campaigns/${campaign}/generation/quick-odds`, request);
        if (!matchesOdds(odds, genetics, revision, levelChoices, extremeChance)) throw new Error('Resposta incompatível com o sorteio pedido.');
        setFormOdds({ ...odds, request });
      } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível conferir as probabilidades.'); }
      finally { inFlight.current = false; setPending(false); }
      return;
    }
    inFlight.current = true;
    setPending(true); setError(''); setResult(null); setLoadedDraft(null);
    try {
      const next = await api<QuickPreview>(`/api/campaigns/${campaign}/generation/quick-preview`, request);
      if (next.campaignRevision !== revision) throw new Error('A campanha mudou. Atualize a prévia.');
      if (JSON.stringify(next.relicPlans?.map(plan => plan.choice)) !== JSON.stringify(highRelic ? choices : undefined)) throw new Error('Planos de Relíquia incompatíveis com a solicitação.');
      if (JSON.stringify(next.profanePlans?.map(plan => plan.choice)) !== JSON.stringify(profanes)) throw new Error('Planos de Profano incompatíveis com a solicitação.');
      if (JSON.stringify(next.immortalPlans?.map(plan => plan.choice)) !== JSON.stringify(immortals)) throw new Error('Planos de Imortalidade incompatíveis com a solicitação.');
      if (JSON.stringify(next.firstEchoPlans?.map(plan => plan.choice)) !== JSON.stringify(echoes) || echoes && next.candidates.some(row => row.provisionalResources.control < 0.8)) throw new Error('Planos de Primeiro Eco incompatíveis com a solicitação.');
      if (JSON.stringify(next.avatarPlans?.map(plan => plan.choice)) !== JSON.stringify(avatars)) throw new Error('Planos de Avatar incompatíveis com a solicitação.');
      if (next.extremeChance !== extremeChance || !respectsExtreme(next.candidates, extremeChance)) throw new Error('A especialização extrema devolvida não corresponde ao pedido. Nada foi aproveitado.');
      if (JSON.stringify(next.optimization) !== JSON.stringify(optimization) || !respectsOptimization(next.candidates, optimization)) throw new Error('A escolha inteligente devolvida não corresponde ao pedido. Nada foi aproveitado.');
      if (!respectsLevels(next, levelChoices)) throw new Error('Níveis incompatíveis com o sorteio pedido. Nada foi aproveitado.');
      if (!respectsLimits(next, limits)) throw new Error('Resposta fora dos limites pedidos. Nada foi aproveitado.');
      setLoadedDraft(null); setResult(next); setEpoch(old => old + 1);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível gerar a prévia.'); }
    finally { inFlight.current = false; setPending(false); }
  }
  async function installStarterCatalog() {
    if (inFlight.current || pending || loadingDraft || draftBusy) return;
    if (!window.confirm('Instalar os 24 talentos experimentais revisados nesta campanha? Nenhuma ficha será criada. A revisão da campanha mudará: salve qualquer trabalho antes de continuar.')) return;
    inFlight.current = true; setPending(true); setError('');
    try {
      await api(`/api/campaigns/${campaign}/generation/starter-catalog`, { commandId: crypto.randomUUID(), expectedRevision: revision });
      setError('Catálogo instalado. Aguarde a atualização da campanha ou recarregue a página.');
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível instalar o catálogo.'); }
    finally { inFlight.current = false; setPending(false); }
  }
  // A tela é longa: os atalhos levam ao trecho e o foco vai junto, para quem usa teclado ou leitor de tela.
  const jump = (target: string) => {
    const place = panel.current?.querySelector<HTMLElement>(`[data-jump="${target}"]`);
    if (!place) return;
    place.tabIndex = -1; place.focus({ preventScroll: true }); place.scrollIntoView({ block: 'start' });
  };
  return <section ref={panel} className="panel generation-panel" aria-label="Gerador de NPCs">
    <p className="eyebrow">EXCLUSIVO DO MESTRE · PRÉVIA PARCIAL</p>
    <h2>Gerador de NPCs</h2>
    <p>Preencha a receita e gere a prévia, revise os candidatos e, no fim, prepare e confirme as fichas integrais. Só você vê, e nada entra na campanha antes da confirmação.</p>
    <p>Ficha integral: humanos e híbridos até o nível 4, ou de 5 a 6 com vínculo com uma Relíquia existente; demônios puros e deusas puras até o nível 6, com a Inata descrita por você.</p>
    <nav className="actions" aria-label="Atalhos do gerador">
      <button type="button" onClick={() => jump('recipe')}>Ir para a receita</button>
      <button type="button" onClick={() => jump('drafts')}>Ir para os rascunhos</button>
      <button type="button" onClick={() => jump('library')}>Ir para a biblioteca</button>
      {result && result.level <= 10 && canConfirmOrigin(result.originPreset) && <button type="button" onClick={() => jump('sheets')}>Ir para as fichas integrais</button>}
      {result && <button type="button" onClick={() => jump('candidates')}>Ir para os candidatos</button>}
    </nav>
    <section aria-label="Catálogo experimental de talentos">
      <h3>Catálogo experimental N1–N6</h3>
      <p>São os 24 talentos revisados que o gerador pode distribuir. Instale uma vez por campanha; o que já existe não é trocado. Depois, gere ou revalide um rascunho.</p>
      <button type="button" disabled={pending || loadingDraft || draftBusy} onClick={() => void installStarterCatalog()}>Instalar catálogo experimental N1–N6</button>
    </section>
    <section data-jump="drafts" aria-label="Rascunhos privados salvos">
      <h3>Rascunhos privados salvos</h3>
      <button type="button" disabled={pending || loadingDraft || draftBusy} onClick={() => void listDrafts()}>Listar rascunhos salvos</button>
      {draftPage && <>
        <p className="muted">Última revisão de cada rascunho. Atualize a lista após salvar. Abrir substitui a revisão local não salva.</p>
        {draftPage.items.length === 0 && <p>Nenhum rascunho disponível nesta página.</p>}
        {draftPage.items.map(item => <article key={item.draftId} aria-label={`Rascunho ${item.draftId}`}>
          <h4>Nível {item.levelDrawn ? 'sorteado' : item.level} · {item.quantity} candidatos · revisão {item.draftRevision}</h4>
          <p>Seed {item.seed} · {item.selected} selecionados · {item.favorites} favoritos · {item.discarded} descartados</p>
          <p className="muted">{item.draftId}</p>
          {item.staleReason === 'mastery_budget_version_changed'
            ? <p role="alert">Versão histórica do orçamento de maestrias: leitura permitida, mas sem cópia, revalidação ou confirmação. Inicie uma nova prévia.</p>
            : item.requiresRevalidation && <p>Histórico: requer revalidação explícita antes de editar.</p>}
          <button type="button" disabled={pending || loadingDraft || draftBusy}
            onClick={() => void reopenDraft(item.draftId)}>Abrir rascunho listado</button>
          {item.staleReason !== 'mastery_budget_version_changed' && <details>
            <summary>Recuperar revisão como cópia</summary>
            <p className="muted">O servidor verifica a receita histórica no contexto atual. Se for idêntica, abre uma nova prévia local com os metadados daquela revisão. Salvar cria outro rascunho; não altera o original. Abrir substitui a revisão local não salva.</p>
            <form aria-label={`Copiar revisão de ${item.draftId}`} onSubmit={e => {
              e.preventDefault(); void copyRevision(item, Number(new FormData(e.currentTarget).get('sourceRevision')));
            }}>
              <label>Revisão de origem<input name="sourceRevision" type="number" min="1" max={item.draftRevision} defaultValue={Math.max(1, item.draftRevision - 1)} required disabled={pending || loadingDraft || draftBusy} /></label>
              <button type="submit" disabled={pending || loadingDraft || draftBusy}>Abrir revisão como cópia</button>
            </form>
          </details>}
          {item.requiresRevalidation && item.staleReason !== 'mastery_budget_version_changed' && <>
            <p className="muted">Revalidar grava uma nova revisão somente se a prévia reconstruída for idêntica, ressalvado o diagnóstico de Relíquias inválidas em lotes com planos obrigatórios. Em caso de sucesso, substitui a revisão local não salva.</p>
            <button type="button" disabled={pending || loadingDraft || draftBusy} onClick={() => void revalidateDraft(item)}>Revalidar e abrir rascunho</button>
          </>}
        </article>)}
        {draftPage.next && <button type="button" disabled={pending || loadingDraft || draftBusy}
          onClick={() => void listDrafts(draftPage.next!)}>Próxima página de rascunhos</button>}
      </>}
    </section>
    <form onSubmit={e => { e.preventDefault(); void reopenDraft(loadId); }} aria-label="Reabrir rascunho privado" aria-busy={loadingDraft}>
      <label>ID do rascunho salvo<input value={loadId} onChange={e => setLoadId(e.target.value)} required maxLength={36} disabled={pending || loadingDraft || draftBusy} /></label>
      <button type="submit" disabled={pending || loadingDraft || draftBusy}>Reabrir rascunho</button>
    </form>
    <div data-jump="library"><TemplateLibraryPanel campaign={campaign} revision={revision} disabled={pending || loadingDraft || draftBusy} page={library} labels={templateLabels}
      read={readForm} onStarter={fillPreferences} onPage={setLibrary} onForm={openInForm} onGenerate={(item, seed, count) => void generateFromTemplate(toQuickTemplate(item.recipe!), seed, Number(count), item)} /></div>
    <CompositePanel campaign={campaign} revision={revision} disabled={pending || loadingDraft || draftBusy} page={library} labels={templateLabels} onDraft={id => void reopenDraft(id)} />
    <CharacterRecipePanel characters={characters} disabled={pending || loadingDraft || draftBusy} labels={templateLabels}
      read={readForm}
      onForm={(recipe, name) => fillForm(recipe, `a ficha de “${name}”. Ajuste, gere a prévia e salve na biblioteca se quiser. A ficha continua como está.`)} />
    <details>
      <summary>Templates portáteis de receita</summary>
      <p className="muted">Cole o JSON de um template exportado. A receita-base é reutilizada com seed e quantidade escolhidas agora; travas, identidades e candidatos não são copiados. Uma geração bem-sucedida substitui a revisão local anterior.</p>
      <fieldset disabled={pending || loadingDraft || draftBusy}>
        <legend>Gerar a partir de template</legend>
        <label>JSON do template<textarea rows={5} maxLength={4096} value={templateText} onChange={e => setTemplateText(e.target.value)} /></label>
        {templateText && !importedTemplate && <p role="status">Template inválido ou versão incompatível.</p>}
        {importedTemplate && <p>{importedTemplate.originPreset ? originPresets[importedTemplate.originPreset] : 'Humano · Marcial'} · Nível {importedTemplate.levelChoices ? `sorteado (${levelWeights(importedTemplate.levelChoices)})` : importedTemplate.level} · Potencial {importedTemplate.genetics?.potentialChoices ? 'sorteado' : importedTemplate.potential} · Estoque {importedTemplate.genetics?.stockRange ? 'sorteado' : importedTemplate.energyStock} · Especialização {importedTemplate.specialization}% · Variabilidade {variabilityText(importedTemplate)}</p>}
        <label>Seed do template<input inputMode="numeric" maxLength={20} value={templateSeed} onChange={e => setTemplateSeed(e.target.value)} /></label>
        <label>Quantidade do template<input type="number" min="1" max="20" value={templateQuantity} onChange={e => setTemplateQuantity(e.target.value)} /></label>
        <button type="button" disabled={!importedTemplate || !quickTemplateRequest(importedTemplate, templateSeed, Number(templateQuantity), revision)} onClick={() => void generateFromTemplate()}>Gerar nova prévia pelo template</button>
      </fieldset>
    </details>
    {prefill && <p role="status">Formulário preenchido com {prefill.note}</p>}
    <ArchetypePanel campaign={campaign} revision={revision} disabled={pending || loadingDraft || draftBusy} labels={templateLabels}
      read={readForm}
      onForm={fillPreferences} />
    <form ref={recipeForm} data-jump="recipe" onSubmit={e => void preview(e)} onChange={() => { setFormOdds(null); setLimitCheck(null); }} aria-label="Gerar prévia de NPCs" aria-busy={pending}>
      <fieldset disabled={pending || loadingDraft || draftBusy}>
        <legend>Receita da prévia</legend>
        <p className="muted">Limites oficiais: até 20 candidatos por prévia; estimativa por amostra com 400, ou 100 quando há escolha inteligente.</p>
        <label>Quantidade<input name="quantity" type="number" min="1" max="20" value={quantity} onChange={e => setQuantity(e.target.value)} required /></label>
        <label>Origem e estágio<select value={originPreset ?? ''} onChange={e => { setOriginPreset((e.target.value || undefined) as OriginPreset | undefined); setAvatarMode('none'); }}>
          <option value="">Humano · Marcial</option>
          {Object.entries(originPresets).map(([id, name]) => <option key={id} value={id}>{name}</option>)}
        </select></label>
        <p className="muted">{authoredImmortal ? 'Imortalidade convencional histórica: Sobrenatural, teto 6, Inata narrativa obrigatória na confirmação.' : authoredEcho ? 'Primeiro Eco histórico: controle permanente, sem simular combate.' : authoredAvatar ? 'Avatar: aquisição explicitamente declarada pelo mestre, sem Aspecto automático.' : authoredProfane ? 'N1–N6: transformação autoral, Inata própria e Relíquia existente obrigatórias. Forma racial indeterminada.' : originPreset === 'pure-demon' || originPreset === 'pure-goddess' ? 'N1–N6: confirmação com Inata narrativa obrigatória.' : canConfirmOrigin(originPreset) ? 'Confirmação integral possível após catálogo autorizado.' : 'Somente prévia: materialização racial e arsenal ainda pendentes.'} A escolha vale para todo o lote. Híbridos aparentam humanos; nenhuma Ascensão temporária é ativada. Aceitação e Assimilação começam com seleção vazia. Assimilação é permanente, sem contador de Ascensão.</p>
        {supportsFirstEcho(originPreset) && <label>Condição excepcional<select value={avatarMode} onChange={e => setAvatarMode(e.target.value as typeof avatarMode)}>
          <option value="none">Nenhuma</option>{supportsInitialRelic(originPreset) && <><option value="martial">Avatar Marcial (autoral)</option><option value="supernatural">Avatar Sobrenatural (autoral)</option><option value="echo-martial">Primeiro Eco Marcial (histórico)</option><option value="immortal">Imortal convencional (histórico)</option></>}
          <option value="echo-supernatural">Primeiro Eco Sobrenatural (histórico)</option>
        </select></label>}
        {authoredAvatar && <fieldset><legend>Aquisição autoral de Avatar N1–N{planLevelCap(avatarMode, originPreset)}</legend>
          <p>Momento e fonte explícitos por candidato. Teto {planLevelCap(avatarMode, originPreset)}{avatarMode === 'supernatural' && '; do N7 ao N10 é preciso ter o catálogo inteiro de talentos importado'}. Não concede Aspecto ou poderes.</p>
          {Array.from({ length: choiceCount }, (_, slot) => <fieldset key={slot}><legend>Aquisição do candidato {slot + 1}</legend>
            <label>Momento da aquisição do candidato {slot + 1}<input name={`avatar-moment-${slot}`} maxLength={1000} required /></label>
            <label>Fonte da aquisição do candidato {slot + 1}<input name={`avatar-source-${slot}`} maxLength={1000} required /></label>
          </fieldset>)}
        </fieldset>}
        {authoredEcho && <fieldset><legend>Primeiro Eco histórico N1–N{planLevelCap(avatarMode, originPreset)}</legend>
          <p>Momento e fonte explícitos por candidato. Controle permanente de pelo menos 80%; sem Carmim, dano primordial ou reembolso.{avatarMode === 'echo-supernatural' && ' Do N7 ao N10 é preciso ter o catálogo inteiro de talentos importado.'}</p>
          {Array.from({ length: choiceCount }, (_, slot) => <fieldset key={slot}><legend>Histórico do candidato {slot + 1}</legend>
            <label>Momento do Primeiro Eco do candidato {slot + 1}<input name={`echo-moment-${slot}`} maxLength={1000} required /></label>
            <label>Fonte do Primeiro Eco do candidato {slot + 1}<input name={`echo-source-${slot}`} maxLength={1000} required /></label>
          </fieldset>)}
        </fieldset>}
        {authoredImmortal && <fieldset><legend>Imortalidade convencional N1–N6</legend>
          <p>Declaração privada de aquisição já ocorrida, sem executar pacto, perda de memórias ou regeneração. A idade fica congelada na aquisição, sem alterar automaticamente o perfil público.</p>
          {Array.from({ length: choiceCount }, (_, slot) => <fieldset key={slot}><legend>Imortalidade do candidato {slot + 1}</legend>
            <label>Momento da Imortalidade do candidato {slot + 1}<input name={`immortal-moment-${slot}`} maxLength={1000} required /></label>
            <label>Fonte da Imortalidade do candidato {slot + 1}<input name={`immortal-source-${slot}`} maxLength={1000} required /></label>
            <label>Idade de aquisição do candidato {slot + 1}<input name={`immortal-age-${slot}`} type="number" min="0" step="any" required /></label>
            <label><input name={`immortal-memories-${slot}`} type="checkbox" required />Atesto o sacrifício memorial do candidato {slot + 1}</label>
          </fieldset>)}
        </fieldset>}
        <label>Nível<input name="level" type="number" min="1" max={planLevelCap(avatarMode, originPreset)} value={level} onChange={e => setLevel(e.target.value)} required /></label>
        {(highRelic || authoredProfane || authoredAvatar && avatarMode === 'supernatural' || echoRelic) && <fieldset key={authoredProfane ? 'profane' : authoredAvatar ? 'avatar' : authoredEcho ? 'echo' : 'relic'}><legend>{authoredProfane ? 'Planos autorais de Profanos N1–N6' : authoredAvatar ? 'Relíquias obrigatórias de Avatares' : authoredEcho ? 'Relíquias obrigatórias do Primeiro Eco' : 'Relíquias obrigatórias N5–N6'}</legend>
          <p>Uma Relíquia existente distinta por candidato. A prévia não reserva nem vincula o ativo. O servidor verifica a identidade e disponibilidade.</p>
          {Array.from({ length: choiceCount }, (_, slot) => <fieldset key={slot}><legend>{authoredProfane ? 'Plano de Profano' : 'Plano de Relíquia'} do candidato {slot + 1}</legend>
            {authoredProfane && <>
              <label>Fonte da transformação do candidato {slot + 1}<input name={`transformation-${slot}`} maxLength={1000} required /></label>
              <label>Nome da Inata do candidato {slot + 1}<input name={`innate-name-${slot}`} maxLength={100} required /></label>
              <label>Conceito da Inata do candidato {slot + 1}<textarea name={`innate-concept-${slot}`} maxLength={10000} required /></label>
              <label>Descrição da Inata do candidato {slot + 1}<textarea name={`innate-description-${slot}`} maxLength={20000} /></label>
              <label>Limitações da Inata do candidato {slot + 1}<textarea name={`innate-limitations-${slot}`} maxLength={10000} /></label>
            </>}
            <label>Relíquia existente do candidato {slot + 1}<select name={`relic-${slot}`} defaultValue="" required><option value="">Escolha uma Relíquia</option>{relicOptions.map(r => <option key={r.id} value={r.id}>{r.name}</option>)}</select></label>
            <label>Forma personalizada do candidato {slot + 1}<input name={`form-${slot}`} maxLength={1000} required /></label>
            <label>Fonte do consentimento do candidato {slot + 1}<input name={`source-${slot}`} maxLength={1000} required /></label>
            <label><input type="checkbox" name={`consent-${slot}`} required />Atesto o consentimento da Relíquia do candidato {slot + 1}</label>
          </fieldset>)}
        </fieldset>}
        <details><summary>Nível sorteado (opcional)</summary>
          <p className="muted">Se preenchido, cada candidato recebe um destes níveis no lugar do Nível acima, com o orçamento dele. Regenerar atributos, perícias ou maestrias não muda o nível.</p>
          <label>Níveis e pesos (nível;peso por linha)<textarea name="levelChoices" maxLength={64} /></label>
          <p className="muted">De 1 a {originLevelCap(originPreset || undefined)}, um por linha, cada um com um peso inteiro. Os pesos são relativos, não percentuais, e nenhum vem sugerido: a proporção é decisão sua. Não vale junto de Relíquia, Profano, Avatar, Primeiro Eco, Imortalidade ou atributo extraordinário.</p>
        </details>
        <label>Potencial fixo<input name="potential" type="number" min="0.1" max="10" step="any" defaultValue="1" required /></label>
        <StockFields />
        <details><summary>Genética probabilística (opcional)</summary>
          <p className="muted">Se preenchido, o sorteio substitui o Potencial fixo. Potencial e estoque são independentes; regenerar atributos, perícias ou maestrias não muda a genética.</p>
          <label>Potenciais e pesos (potencial;peso por linha)<textarea name="potentialChoices" maxLength={512} placeholder={'0,5;1\n1;8\n2;1'} /></label>
          <p className="muted">Exemplo: 0,5;1 / 1;8 / 2;1 em linhas distintas. Pesos relativos, não percentuais. Nenhuma distribuição universal presumida.</p>
        </details>
        <label>Papel do NPC<select name="role" defaultValue="0">{roleNames.map((name, value) => <option key={name} value={value}>{name}</option>)}<option value="">Sem papel (como nas receitas antigas)</option></select></label>
        <p className="muted">O papel orienta as capacidades e maestrias raciais, os benefícios de Expert e Mestre, a escolha de talentos e a de Vox. Usar um arquétipo já escolhe o papel dele. Não concede nada nem muda orçamento.</p>
        <VariabilityFields />
        <OptimizationFields attributes={attributes} models={models} definitions={definitions} campaign={campaign} />
        <label>Seed decimal<input name="seed" inputMode="numeric" pattern="[0-9]{1,20}" maxLength={20} defaultValue="1" required /></label>
        <details>
          <summary>Opções avançadas de atributos</summary>
          <label>Especialização<select value={specialization} onChange={e => setSpecialization(Number(e.target.value))}>
            <option value={0}>Equilibrado</option>
            {[25, 50, 75, 100].map(value => <option key={value} value={value}>{value}%</option>)}
          </select></label>
          {specialization > 0 && <>
            {(['primary1', 'primary2', 'secondary1', 'secondary2'] as const).map((name, index) =>
              <label key={name}>{index < 2 ? 'Primário' : 'Secundário'} {index % 2 + 1}
                <select name={name} defaultValue={index}>{attributes.map((attr, value) => <option key={attr} value={value}>{attr}</option>)}</select>
              </label>)}
            <p className="muted">Os dois atributos restantes formam a terceira prioridade. A intensidade define pesos, não valores fixos.</p>
          </>}
          <label>Chance de especialização extrema, em % por candidato<input name="extremeChance" inputMode="decimal" maxLength={8} placeholder="0,5" /></label>
          <p className="muted">Em branco, nunca acontece. Quando sai, um único atributo recebe de 90% a 98% dos pontos livres, e os pesos da receita influenciam qual. Mínimos, máximos e travas valem mais: se não couber, o candidato segue comum e a ficha diz por quê. O valor experimental aprovado é 0,5.</p>
        </details>
        <details>
          <summary>Prioridades de perícias e maestrias</summary>
          <p className="muted">Preferências suaves de geração: peso 4× para as escolhas, sem garantir ranks ou dispensar limites. Sem escolhas, a receita permanece equilibrada.</p>
          <fieldset><legend>Perícias prioritárias</legend>
            {Object.entries(skillNames).map(([id, name]) => <label key={id}><input type="checkbox" name="skillPriority" value={id} />Priorizar perícia {name}</label>)}
          </fieldset>
          <fieldset><legend>Maestrias prioritárias</legend>
            {Object.entries(conventionalMasteries).map(([id, name]) => <label key={id}><input type="checkbox" name="masteryPriority" value={id} />Priorizar maestria {name}</label>)}
          </fieldset>
          <fieldset><legend>Competência secundária, ocasional</legend>
            <p className="muted">Em branco, nunca acontece. Quando sai, o NPC sabe também algo fora das prioridades, gastando os mesmos pontos. Excluída não entra; mínimos, máximos e travas valem mais.</p>
            <label>Chance por candidato, em %<input name="secondaryChance" inputMode="decimal" maxLength={8} /></label>
            <label>Pontos na perícia, de 1 a 10<input name="secondarySkill" inputMode="numeric" maxLength={2} /></label>
            <label>Posto na maestria, de 1 a 5<input name="secondaryMastery" inputMode="numeric" maxLength={1} /></label>
          </fieldset>
          <fieldset><legend>Grupos de perícias (opcional)</legend>
            <p className="muted">Você dá o nome e escolhe as perícias. O peso, de 2 a 100, multiplica a chance de cada uma receber pontos. O grupo só orienta o gerador: não vira bônus nem aparece na ficha.</p>
            {groupSlots.map(slot => <details key={slot}><summary>Grupo {slot}</summary>
              <label>Nome do grupo {slot}<input name={`skill-group-${slot}-name`} maxLength={40} /></label>
              <label>Peso do grupo {slot}<input name={`skill-group-${slot}-weight`} inputMode="numeric" maxLength={3} /></label>
              {Object.entries(skillNames).map(([id, name]) => <label key={id}><input type="checkbox" name={`skill-group-${slot}-${id}`} aria-label={`${name} no grupo ${slot}`} />{name}</label>)}</details>)}
          </fieldset>
          <fieldset><legend>Treino anterior de maestria (opcional)</legend>
            <p id="training-help" className="muted">Em branco, ninguém tem. Escreva posto:peso, separados por espaço. Exemplo: 0:7 2:3 dá 70% sem treino e 30% com posto 2. Não gasta pontos de maestria, e a ficha separa o que é treino do que foi comprado.</p>
            {Object.entries(conventionalMasteries).map(([id, name]) => <label key={id}>Treino em {name}<input name={`training-${id}`} maxLength={64} aria-describedby="training-help" /></label>)}
          </fieldset>
          <fieldset><legend>Maestria de Vox (opcional)</legend>
            <p className="muted">Em branco, o gerador nunca compra Vox. O posto sai do mesmo orçamento das outras maestrias e vale para todos deste lote. Se a raça ou o estágio não derem acesso a Vox, nada é gerado. Não ensina nenhum Vox: isso continua na escolha dos conhecimentos iniciais.</p>
            <label>Posto de Vox, de 1 a 5<input name="vox-rank" inputMode="numeric" maxLength={1} /></label>
          </fieldset>
        </details>
        <details>
          <summary>Limites por atributo e perícia (opcional)</summary>
          <p className="muted">Valem para todos os candidatos desta geração. Campo vazio é sem limite; mínimo igual ao máximo fixa o valor. Se não couberem no orçamento, nada é gerado.</p>
          <fieldset className="generation-limits"><legend>Atributos (natural mais investido)</legend>
            <p className="muted">Peso orienta a divisão dos pontos entre os atributos, sem garantir valores: vazio é 1. Não se combina com a especialização, que já define os seis pesos.</p>
            {attributes.map((name, kind) => <div key={name}><span>{name}</span>
              {(['min', 'max'] as const).map(side => <input key={side} name={`limit-attribute-${kind}-${side}`} inputMode="numeric" pattern="[0-9]{1,10}" placeholder={side === 'min' ? 'mín.' : 'máx.'}
                aria-label={`${side === 'min' ? 'Mínimo' : 'Máximo'} de ${name}`} />)}
              <input name={`limit-attribute-${kind}-weight`} inputMode="numeric" pattern="[0-9]{1,7}" placeholder="peso" aria-label={`Peso de ${name}`} /></div>)}
          </fieldset>
          <fieldset className="generation-limits generation-limits-skills"><legend>Perícias (ranks comprados, 0 a 10)</legend>
            <p className="muted">Peso orienta o sorteio dos pontos, sem garantir ranks: vazio é 1, e marcar como prioritária equivale a 4. Use um ou outro.</p>
            {Object.entries(skillNames).map(([id, name]) => <div key={id}><span>{name}</span>
              {(['min', 'max'] as const).map(side => <input key={side} name={`limit-skill-${id}-${side}`} inputMode="numeric" pattern="[0-9]{1,2}" placeholder={side === 'min' ? 'mín.' : 'máx.'}
                aria-label={`${side === 'min' ? 'Mínimo' : 'Máximo'} de ${name}`} />)}
              <input name={`limit-skill-${id}-weight`} inputMode="numeric" pattern="[0-9]{1,7}" placeholder="peso" aria-label={`Peso de ${name}`} />
              <label><input type="checkbox" name={`limit-skill-${id}-excluded`} aria-label={`Excluir perícia ${name}`} />Excluir</label></div>)}
          </fieldset>
          <fieldset className="generation-limits generation-limits-masteries"><legend>Maestrias (posto final, 0 a 5)</legend>
            <p className="muted">Mínimo e máximo valem para o posto final: iguais, o posto é exatamente aquele, ou nada é gerado. Peso orienta a divisão dos pontos, sem garantir posto: vazio é 1. Maestria marcada como prioritária não aceita limite nem peso aqui.</p>
            {Object.entries(conventionalMasteries).map(([id, name]) => <div key={id}><span>{name}</span>
              {(['min', 'max'] as const).map(side => <input key={side} name={`limit-mastery-${id}-${side}`} inputMode="numeric" pattern="[0-5]" placeholder={side === 'min' ? 'mín.' : 'máx.'}
                aria-label={`${side === 'min' ? 'Mínimo' : 'Máximo'} de ${name}`} />)}
              <input name={`limit-mastery-${id}-weight`} inputMode="numeric" pattern="[0-9]{1,7}" placeholder="peso" aria-label={`Peso de ${name}`} /></div>)}
          </fieldset>
          {originNature(originPreset) !== null && <fieldset className="generation-limits generation-limits-masteries"><legend>Maestrias raciais (posto exato)</legend>
            <p className="muted">Vazio deixa a especialização racial decidir pelo papel do NPC. Um posto escrito vale para todos, sai do mesmo orçamento e supõe que a capacidade foi aprendida. Precisa de um papel escolhido.</p>
            {racialFamilies.filter(item => item.nature === originNature(originPreset)).map(item => <div key={item.mastery}><span>{item.name}</span>
              <input name={`limit-mastery-${item.mastery}-exact`} inputMode="numeric" pattern="[0-5]" placeholder="posto" aria-label={`Posto exato de ${item.name}`} /></div>)}
          </fieldset>}
        </details>
        <p className="muted">Os limites e valores iniciais são operacionais desta tela, não novas regras da lore. Iniciar outra geração descarta a revisão local anterior, mesmo se a solicitação falhar.</p>
        <button className="primary" disabled={pending}>{pending ? 'Gerando…' : 'Gerar prévia parcial'}</button>
        <button type="submit" name="intent" value="odds" disabled={pending}>Conferir probabilidades sem gerar</button>
        <button type="submit" name="intent" value="limits" disabled={pending}>Conferir limites sem gerar</button>
      </fieldset>
    </form>
    {limitCheck?.campaignRevision === revision && <section className="panel" aria-label="Conferência dos limites"><h3>Conferência dos limites</h3>
      <GenerationLimitCheck check={limitCheck} name={limitName} /></section>}
    {formOdds?.campaignRevision === revision && <section className="panel" aria-label="Probabilidades antes de gerar"><h3>Probabilidades da receita</h3><GenerationOddsTable odds={formOdds} skillNames={skillNames} sample={<SampleOddsPanel campaign={campaign} revision={revision} request={formOdds.request} skillNames={skillNames} />} /></section>}
    {pending && <p role="status">Gerando prévia parcial. Aguarde a resposta do motor.</p>}
    {error && <p className="error" role="alert">{error}</p>}
    {result && <>
      <p role="status">{result.candidates.length} candidatos parciais gerados. Seed {result.seed}.</p>
      {result.originPreset && <p>Origem: {originPresets[result.originPreset]}</p>}
      <p>Nível {levelLabel(result)}{result.levelChoices && ` (${levelWeights(result.levelChoices)})`} · Potencial {result.genetics?.potentialChoices ? 'sorteado' : result.potential} · Estoque {result.genetics?.stockRange ? 'sorteado' : result.energyStock} · Variabilidade {variabilityText(result)}</p>
      {result.optimization && <p>Escolha inteligente: {optimizationText(result.optimization, attributes, conventionalMasteries)}. Os pontos são os mesmos do sorteio, só trocados de lugar.</p>}
      {result.extremeChance !== undefined && <p>Especialização extrema autorizada: {result.extremeChance.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}% por candidato. Saiu em {extremeCount(result.candidates).drawn} de {result.candidates.length} e foi cumprida em {extremeCount(result.candidates).met}. Chance de sair ao menos uma vez neste lote: {atLeastOne(result.extremeChance, result.candidates.length)}.</p>}
      <p className="muted">{result.recipeVersion} · Algoritmo {result.algorithmVersion} · Orçamento de maestria {result.masteryBudgetVersion ?? 'histórico/desconhecido'} · Revisão {result.campaignRevision}</p>
      {loadedDraft?.staleReason === 'mastery_budget_version_changed' && <p role="alert">Este rascunho usa uma versão antiga do orçamento de maestrias. O conteúdo permanece disponível somente para leitura. Não é possível revalidar, copiar, salvar, regenerar ou confirmar; inicie uma nova prévia. Nomes, favoritos e pins históricos não serão transferidos automaticamente.</p>}
      {loadedDraft?.requiresRevalidation && loadedDraft.staleReason !== 'mastery_budget_version_changed' && <p role="status">Rascunho histórico em modo somente leitura até revalidação explícita.</p>}
      <p>Especialização: {result.specialization}%{result.specialization > 0 && ` · Primários: ${result.primary.map(kind => attributes[kind]).join(', ')} · Secundários: ${result.secondary.map(kind => attributes[kind]).join(', ')}`}</p>
      {(result.skillPriorities?.length ?? 0) > 0 && <p>Perícias prioritárias: {result.skillPriorities?.map(id => skillNames[id] ?? id).join(', ')}</p>}
      {(result.masteryPriorities?.length ?? 0) > 0 && <p>Maestrias prioritárias: {result.masteryPriorities?.map(id => conventionalMasteries[id] ?? id).join(', ')}</p>}
      {result.limits?.role !== undefined && <p>Papel: {roleNames[result.limits.role]}</p>}
      {result.limits && Object.keys(result.limits).some(key => key !== 'role') && <p>Limites pedidos: {[...(result.limits.attributes ?? []).map(limit => `${attributes[limit.kind]} ${limitText(limit)}`),
        ...(result.limits.skills ?? []).map(limit => `${skillNames[limit.id] ?? limit.id} ${limitText(limit)}`),
        ...(result.limits.masteries ?? []).map(limit => `${masteryName(limit.id)} ${limitText(limit)}`),
        ...(result.limits.secondary ? [secondaryText(result.limits.secondary)] : []), ...(result.limits.skillGroups ?? []).map(item => groupText(item, skillNames)), ...(result.limits.training ?? []).map(item => trainingText(item, conventionalMasteries)), ...(result.limits.voxRank ? [`maestria de Vox no posto ${result.limits.voxRank}`] : [])].join(' · ')}</p>}
      {archetypeOf(result) && <p>Preferências do arquétipo {archetypeOf(result)}</p>}
      <p>Orçamentos preenchidos: {result.levelChoices ? 'conforme o nível de cada candidato, mostrado na ficha dele.' : <>{result.genetics ? 'atributos conforme orçamento individual' : `${result.budget.attributes} atributos`} e {result.budget.skills} perícias{result.masteryStatus === 'conventional_only' && ` e ${result.budget.masteries} maestrias`}. Talentos pendentes: {result.budget.talents}.</>}</p>
      {result.masteryStatus === 'policy_conflict' ? <p role="status">Maestrias pendentes: a política de custos da campanha diverge da política unitária do gerador.</p> : <p className="muted">Maestrias limitadas às famílias convencionais do catálogo-base; Vox e grupos personalizados não são sorteados neste recorte.</p>}
      <p>Etapas pendentes: {result.pending.map(item => item === 'racial_materialization' && result.originPreset?.endsWith('-unawareness') ? 'Forma racial sob arbitragem narrativa' : pendingLabels[item] ?? item).join(', ')}.</p>
      <GenerationReview masteries={masteries ?? []} cyberModels={cyberModels} markets={markets} kit={kit} onSimilar={(recipe, slot) => fillForm(recipe, `o candidato ${slot + 1}, para gerar parecidos. Escolha outra seed para não repetir o sorteio. O NPC continua na prévia.`)} key={epoch} result={result} campaign={campaign} revision={revision} models={models} definitions={definitions} relics={relics} archive={archive} talents={talents} authorizations={authorizations} loadedDraft={loadedDraft} onBusy={setDraftBusy} library={library} onLibrary={setLibrary} blocked={loadingDraft || pending || !!loadedDraft?.requiresRevalidation} />
    </>}
  </section>;
}

function GenerationReview({ result: initialResult, campaign, revision, models, definitions, relics, archive, talents, authorizations, loadedDraft, onBusy, library, onLibrary, onSimilar, blocked, kit, cyberModels, markets, masteries }: { masteries: { id: string; name: string }[]; markets: Market[]; cyberModels: CyberModel[]; archive?: Assets['private']; kit: { name: string; kit: TemplateKit } | null; result: QuickPreview; campaign: string; revision: number; models: Model[]; definitions: Definition[]; relics: Assets['relics']; talents: Talent[]; authorizations?: Authorization[] | null;
  loadedDraft: QuickDraft | null; onBusy: (busy: boolean) => void; library: TemplatePage | null; onLibrary: (page: TemplatePage) => void; blocked: boolean; onSimilar: (recipe: TemplateRecipe, slot: number) => void }) {
  const [history, setHistory] = useState(() => startReviewHistory({ result: initialResult,
    rows: loadedDraft ? fromDraft(loadedDraft) : initialReview(initialResult),
    draftId: loadedDraft?.draftId ?? '', draftRevision: loadedDraft?.draftRevision ?? 0 }));
  const { result, rows, draftId, draftRevision } = history.current;
  const [odds, setOdds] = useState<{ result: QuickPreview; value: QuickOdds; request: { limits?: QuickLimits } } | null>(null);
  // A mesa continua andando enquanto o mestre revisa. Nada local se perde; só o que depende do servidor espera a conferência.
  const outdated = !blocked && result.campaignRevision !== revision;
  const outdatedMessage = 'A mesa mudou desde esta prévia. Use “Conferir na mesa atual” antes desta ação; seu trabalho está guardado.';
  const [rerollSeed, setRerollSeed] = useState('2');
  const [includeSkills, setIncludeSkills] = useState(false);
  const [includeMasteries, setIncludeMasteries] = useState(true);
  const [includeAttributes, setIncludeAttributes] = useState(false);
  const [lockedKinds, setLockedKinds] = useState<number[]>([]);
  const [lockedSkills, setLockedSkills] = useState<string[]>([]);
  const [lockedMasteries, setLockedMasteries] = useState<string[]>([]);
  const [saveMessage, setSaveMessage] = useState('');
  const [saveError, setSaveError] = useState('');
  const [saving, setSaving] = useState(false);
  const savingRef = useRef(false);
  const [readiness, setReadiness] = useState<{ snapshot: typeof history.current; report: ConfirmationReadiness } | null>(null);
  const [starter, setStarter] = useState<{ snapshot: typeof history.current; report: StarterPreview; selection: StarterRequest; commandId: string } | null>(null);
  const [release, setRelease] = useState('');
  const immortal = result.immortalPlans !== undefined;
  const pureOrigin = result.originPreset === 'pure-demon' || result.originPreset === 'pure-goddess' || immortal;
  const [innates, setInnates] = useState<{ preview: QuickPreview; choices: Record<number, InitialInnate> } | null>(null);
  const innateFor = (slot: number): InitialInnate => (innates?.preview === result ? innates.choices[slot] : undefined)
    ?? { slot, name: '', concept: '', description: '', limitations: '' };
  function editInnate(slot: number, field: 'name' | 'concept' | 'description' | 'limitations', text: string) {
    const updated = { ...innateFor(slot), [field]: text };
    setInnates(old => ({ preview: result, choices: { ...(old?.preview === result ? old.choices : {}), [slot]: updated } }));
    setStarter(null);
  }
  const [relicChoices, setRelicChoices] = useState<{ preview: QuickPreview; choices: Record<number, InitialRelic> } | null>(null);
  const relicFor = (slot: number): InitialRelic => (relicChoices?.preview === result ? relicChoices.choices[slot] : undefined)
    ?? { slot, relicId: '', personalizedForm: '', consent: false, source: '' };
  const availableRelics = relics.filter(r => !r.bondId && !r.bearerId && !['destruído', 'indisponível'].includes(r.integrityBand) && r.techniqueId);
  const avatar = result.avatarPlans !== undefined;
  const echo = result.firstEchoPlans !== undefined;
  const supportsRelic = !avatar && !echo && !immortal && supportsInitialRelic(result.originPreset) && (!!result.levelChoices || result.level <= 4);
  const highRelic = result.relicPlans !== undefined;
  const profane = result.profanePlans !== undefined;
  const structuralLocked = (highRelic || profane || avatar || echo || immortal) && !!draftId;
  const [reaffirmation, setReaffirmation] = useState<{ preview: QuickPreview; slots: number[] } | null>(null);
  const reaffirmed = reaffirmation?.preview === result ? reaffirmation.slots : [];
  const highChoices = highRelicSelection(result, rows, reaffirmed);
  const recipeRelics = result.relicPlans?.map(plan => plan.choice);
  const recipeProfanes = result.profanePlans?.map(plan => plan.choice);
  const profaneChoices = profaneSelection(result, rows, reaffirmed);
  const recipeAvatars = result.avatarPlans?.map(plan => plan.choice);
  const avatarChoices = avatarSelection(result, rows, reaffirmed);
  const recipeEchoes = result.firstEchoPlans?.map(plan => plan.choice);
  const echoChoices = firstEchoSelection(result, rows, reaffirmed);
  const recipeImmortals = result.immortalPlans?.map(plan => plan.choice);
  const immortalChoices = immortalSelection(result, rows, reaffirmed);
  function editRelic(slot: number, change: Partial<InitialRelic>) {
    const updated = { ...relicFor(slot), ...change };
    setRelicChoices(old => ({ preview: result, choices: { ...(old?.preview === result ? old.choices : {}), [slot]: updated } }));
    setStarter(null);
  }
  const naturalSlots = (result.initialNaturals ?? []).map(grant => grant.slot);
  const plannedRelics = highRelic ? highChoices ?? [] : supportsRelic ? rows.filter(row => row.selected && !row.discarded).map(row => relicFor(row.slot)).filter(choice => choice.relicId) : [];
  const invalidRelics = immortal && immortalChoices === null || echo && echoChoices === null || avatar && avatarChoices === null || profane && profaneChoices === null || highRelic && highChoices === null || plannedRelics.some(choice => !choice.consent || !choice.personalizedForm.trim() || !choice.source.trim())
    || new Set(plannedRelics.map(choice => choice.relicId)).size !== plannedRelics.length;
  const [acceptanceChoices, setAcceptanceChoices] = useState<InitialAcceptanceCapacity[]>([]);
  const [capacityName, setCapacityName] = useState('');
  const [capacitySource, setCapacitySource] = useState('');
  const [capacityCost, setCapacityCost] = useState('');
  const [variableCapacity, setVariableCapacity] = useState(false);
  const supportsAcceptance = !immortal && (result.originPreset?.endsWith('-acceptance-empty') || result.originPreset?.endsWith('-assimilation-empty'));
  const numericCapacityCost = Number(capacityCost);
  const canAddCapacity = supportsAcceptance && acceptanceChoices.length < 2 && capacityName.trim().length > 0
    && capacitySource.trim().length > 0 && !acceptanceChoices.some(choice => choice.name.toLowerCase() === capacityName.trim().toLowerCase())
    && (variableCapacity || capacityCost.trim() !== '' && Number.isFinite(numericCapacityCost) && numericCapacityCost >= 0 && numericCapacityCost <= 500);
  function addCapacity() {
    if (!canAddCapacity || savingRef.current || blocked) return;
    setAcceptanceChoices(old => [...old, { name: capacityName.trim(), source: capacitySource.trim(),
      fixedReferenceCost: variableCapacity ? null : numericCapacityCost, variableReference: variableCapacity }]);
    setCapacityName(''); setCapacitySource(''); setCapacityCost(''); setVariableCapacity(false); setStarter(null);
  }
  const [initialVox, setInitialVox] = useState<VoxPin[]>([]);
  const [voxChoice, setVoxChoice] = useState('');
  const [assistedVox, setAssistedVox] = useState(false);
  const [voxLimit, setVoxLimit] = useState(2);
  const [voxPolicyChoice, setVoxPolicy] = useState<VoxPolicy | null>(null);
  const rolePicked = result.limits?.role !== undefined, voxPolicy: VoxPolicy = voxPolicyChoice ?? (rolePicked && (result.optimization?.quality ?? 0) > 0 ? 'fit' : 'uniform');
  const availableVox = definitions.filter(d => d.category === 0 && d.visibility === 2 && d.verified && d.voxGrade != null
    && d.origin?.entityKind === 0 && !d.origin.techniqueId && !d.origin.relicId && !d.origin.sourceId && !d.inheritsId && d.access?.masteryId === 'vox');
  // Uma revisão por Vox: a última registrada.
  const latestVox = [...new Map(availableVox.map(item => [item.id, item])).values()];
  const chosenVox = availableVox.find(d => JSON.stringify([d.id, d.version]) === voxChoice);
  const [equipment, setEquipment] = useState<EquipmentChoice[]>([]);
  const [assistedEquipment, setAssistedEquipment] = useState(false);
  const [locks, setLocks] = useState<EquipmentLock[]>([]);
  const [refused, setRefused] = useState<{ snapshot: object; selection: StarterRequest } | null>(null);
  const [weighRarity, setWeighRarity] = useState(false);
  const [rarityText, setRarityText] = useState<Record<number, string>>({});
  const [equipmentModel, setEquipmentModel] = useState('');
  const [equipmentPlacement, setEquipmentPlacement] = useState(0);
  const [equipmentQuantity, setEquipmentQuantity] = useState(1);
  const [equipmentIntegrity, setEquipmentIntegrity] = useState('');
  const [equipmentPercent, setEquipmentPercent] = useState('');
  const [pieceProfile, setPieceProfile] = useState({ kind: '', defense: '', block: '' });
  const [voxChance, setVoxChance] = useState('');
  const availableModels = models.filter(m => m.verified && m.weightKg !== null && m.weightKg >= 0 && m.maximumIntegrity > 0);
  const rarities = assistedEquipment ? drawnRarities(equipment, availableModels) : [];
  const rarityWeights = weighRarity && rarities.length ? parseWeights(rarityText, rarities) : null;
  const [legendaryChance, setLegendaryChance] = useState('');
  const [legendaryPrice, setLegendaryPrice] = useState('');
  const legendaryPercent = assistedEquipment ? parsePercent(legendaryChance) : undefined, legendaryLimit = parsePriceLimit(legendaryPrice);
  const legendaryInvalid = legendaryPercent === null || legendaryPercent !== undefined && legendaryLimit === null;
  const legendary: LegendaryRecipe | undefined = legendaryPercent && legendaryLimit !== null ? { percent: legendaryPercent, ...(legendaryLimit !== undefined && { maximumPrice: legendaryLimit }) } : undefined;
  const [injuryChance, setInjuryChance] = useState('');
  const [injuryWeights, setInjuryWeights] = useState(defaultInjuryWeights.map(String));
  const injuryPercent = parsePercent(injuryChance), parsedInjuryWeights = parseInjuryWeights(injuryWeights);
  const injuryInvalid = injuryPercent === null || injuryPercent !== undefined && parsedInjuryWeights === null;
  const priorInjury: InjuryRecipe | undefined = injuryPercent && parsedInjuryWeights ? { percent: injuryPercent, weights: parsedInjuryWeights } : undefined;
  const [narrativeText, setNarrativeText] = useState(emptyNarrative);
  const { recipe: narrative, problem: narrativeProblem } = parseNarrative(narrativeText);
  const [cyberForm, setCyberForm] = useState(emptyCyber);
  const { recipe: cybernetics, problem: cyberProblem } = parseCyber(cyberForm);
  const [purchaseForm, setPurchaseForm] = useState(emptyPurchase);
  const { recipe: purchase, problem: purchaseProblem } = parsePurchase(purchaseForm, markets.map(m => m.id));
  const [aptitudeForm, setAptitudeForm] = useState(emptyAptitude);
  const { weights: aptitudeWeights, problem: aptitudeProblem } = parseAptitudeWeights(aptitudeForm);
  const [talentForm, setTalentForm] = useState<TalentForm>({});
  const [talentDepth, setTalentDepth] = useState(0);
  const { offered: available, withheld } = generatorTalents(talents, authorizations);
  const talentPreferences = parsePreferences(talentForm, available);
  const strandedTalents = strandedPreferences(talentForm, available, talents);
  const missingWeights = weighRarity && rarities.length > 0 && !rarityWeights;
  const equipmentRecipe: EquipmentRecipe | null = equipment.length && !missingWeights && !legendaryInvalid
    ? { assisted: assistedEquipment, items: equipment.map(item => ({ ...item })), ...(rarityWeights && { rarityWeights }), ...(legendary && { legendary }) } : null;
  const heldPieces = assistedEquipment ? activeLocks(locks, rows.filter(row => row.selected && !row.discarded).map(row => row.slot), equipment) : [];
  const readingOf = (relicId: string) => readingText(relicReading(relicId, archive?.relics ?? [], archive?.ownership ?? [], archive?.techniqueReadings ?? []));
  function takeEquipment(recipe: EquipmentRecipe) {
    setAssistedEquipment(recipe.assisted); setEquipment(recipe.items.map(item => ({ ...item }))); setWeighRarity(!!recipe.rarityWeights);
    setRarityText(Object.fromEntries((recipe.rarityWeights ?? []).map(row => [row.rarity, String(row.weight)])));
    setLegendaryChance(String(recipe.legendary?.percent ?? '').replace('.', ',')); setLegendaryPrice(String(recipe.legendary?.maximumPrice ?? '').replace('.', ',')); setStarter(null);
  }
  const chosenModel = availableModels.find(m => JSON.stringify([m.id, m.version]) === equipmentModel);
  const stackable = chosenModel?.kind === 3 || chosenModel?.kind === 4;
  const positions = chosenModel?.kind === 0 ? [0, 1, 2] : chosenModel?.kind === 1 ? [0, 3] : chosenModel?.kind === 2 ? [0, 4] : [0];
  const occasional = { value: parseExtremeChance(equipmentPlacement === 0 ? equipmentPercent : '') }, voxPercent = { value: parseExtremeChance(voxChance) };
  const initialIntegrity = parseIntegrity(equipmentIntegrity, chosenModel?.maximumIntegrity ?? 0);
  const defenseProfile = parseProfile(equipmentPlacement, pieceProfile.kind, pieceProfile.defense, pieceProfile.block);
  const canAddEquipment = chosenModel && initialIntegrity && positions.includes(equipmentPlacement) && Number.isInteger(equipmentQuantity)
    && equipmentQuantity >= 1 && equipmentQuantity <= (stackable ? 100 : 1) && equipment.length < 12
    && defenseProfile && canAddCopy(equipment, { modelId: chosenModel.id, version: chosenModel.version, placement: equipmentPlacement, ...initialIntegrity, ...(occasional.value && { percent: occasional.value }) }, stackable)
    && !equipment.some(item => !assistedEquipment && item.placement !== 0 && item.placement === equipmentPlacement);
  function addEquipment() {
    if (!canAddEquipment || !chosenModel || savingRef.current || blocked) return;
    setEquipment(old => [...old, { modelId: chosenModel.id, version: chosenModel.version, placement: equipmentPlacement, quantity: equipmentQuantity, ...initialIntegrity, ...(equipmentPlacement === 0 && occasional.value && { percent: occasional.value }), ...defenseProfile }]);
    setPieceProfile({ kind: '', defense: '', block: '' });
    setEquipmentIntegrity(''); setEquipmentPercent(''); setStarter(null);
  }
  function reviewForServer(): DraftRow[] | null {
    try { return toDraftRows(rows); }
    catch (e) { setSaveError(e instanceof Error ? e.message : 'Confira a revisão.'); return null; }
  }
  async function prepareStarter() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (missingWeights) { setSaveError('Digite o peso de cada raridade indicada, de 0 a 1.000.000. Nenhum peso é suposto.'); return; }
    if (strandedTalents.length > 0) { setSaveError(`Retire a preferência de ${new Intl.ListFormat('pt-BR').format(strandedTalents.map(item => item.name))} antes de preparar: o talento não está mais autorizado no catálogo. Nada foi enviado.`); return; }
    if (legendaryInvalid) { setSaveError('Confira a chance de peça lendária: acima de 0 e até 100, com até quatro casas, ou em branco para não autorizar. O teto de preço é opcional e não pode ser negativo.'); return; }
    if (injuryInvalid) { setSaveError('Confira a lesão antiga: chance acima de 0 e até 100, e um peso inteiro de 0 a 1.000.000 para cada uma das dez condições, com ao menos um acima de zero.'); return; }
    if (narrativeProblem) { setSaveError(`${narrativeProblem} Nada foi enviado.`); return; }
    if (purchaseProblem) { setSaveError(`${purchaseProblem} Nada foi enviado.`); return; }
    if (aptitudeProblem) { setSaveError(`${aptitudeProblem} Nada foi enviado.`); return; }
    if (cyberProblem) { setSaveError(`${cyberProblem} Nada foi enviado.`); return; }
    if (initialVox.length && voxPercent.value === null) { setSaveError('A chance de saber Vox vai de mais de 0 a 100%.'); return; }
    if (talentPreferences === null) { setSaveError('Digite quantas vezes, de 2 a 1.000, em cada talento preferido ou desfavorecido. Nenhum número é suposto.'); return; }
    if (savingRef.current || blocked || invalidRelics || !draftId || draftRevision < 1 || result.level < 1 || result.level > 10 || !canConfirmOrigin(result.originPreset)) return;
    const review = reviewForServer(); if (!review) return;
    const snapshot = history.current;
    const commandId = crypto.randomUUID();
    const kept = heldPieces;
    const initialOf = (slot: number) => review.find(row => row.slot === slot)?.initialState;
    const selection: StarterRequest = { expectedDraftRevision: draftRevision, expectedCampaignRevision: result.campaignRevision,
      review,
      ...(equipment.length ? { equipment: equipment.map(item => ({ ...item })), ...(assistedEquipment ? { assistedEquipment: true, ...(rarityWeights && { assistedRarityWeights: rarityWeights }), ...(legendary && { legendaryEquipment: legendary }), ...(kept.length > 0 && { equipmentLocks: kept }) } : {}) } : {}),
      ...(talentPreferences && { talentPreferences }), ...(talentDepth !== 0 && { talentDepth }), ...(priorInjury && { priorInjury }), ...(narrative && { narrative }), ...(cybernetics && { cybernetics }), ...(purchase && { purchase }), ...(aptitudeWeights && { aptitudeWeights }),
      ...(!avatar && !echo && !immortal && supportsInitialVox(result.originPreset) && initialVox.length ? { initialVox: initialVox.map(pin => ({ ...pin })), ...(assistedVox ? { assistedVoxLimit: voxLimit, assistedVoxPolicy: voxPolicy } : {}), ...(voxPercent.value && { voxPercent: voxPercent.value }) } : {}),
      ...(supportsAcceptance && acceptanceChoices.length ? { initialAcceptanceCapacities: acceptanceChoices.map(choice => ({ ...choice })) } : {}),
      ...(immortalChoices ? { initialImmortals: immortalChoices, immortalCommand: commandId } : {}),
      ...(echoChoices ? { initialFirstEchoes: echoChoices } : {}),
      ...(avatarChoices ? { initialAvatars: avatarChoices, avatarCommand: commandId } : {}),
      ...(profaneChoices ? { initialProfanes: profaneChoices } : {}),
      ...(plannedRelics.length ? { initialRelics: plannedRelics.map(choice => ({ ...choice })) } : {}),
      ...(pureOrigin ? { initialInnates: rows.filter(row => row.selected && !row.discarded).map(row => {
        const choice = innateFor(row.slot); return { ...choice, name: choice.name.trim() };
      }) } : {}) };
    setStarter(null); setRefused(null); savingRef.current = true; setSaving(true); onBusy(true); setSaveError('');
    try {
      const report = await api<StarterPreview>(`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(draftId)}/starter-preview`, selection);
      if (report.draftId !== draftId || report.draftRevision !== draftRevision || report.campaignRevision !== result.campaignRevision
        || !/^[A-F0-9]{64}$/.test(report.seal) || JSON.stringify(report.candidates.map(row => row.slot)) !== JSON.stringify(rows.filter(row => row.selected && !row.discarded).map(row => row.slot).sort((a,b) => a-b)))
        throw new Error('Prévia integral incompatível. Reabra o rascunho.');
      if (report.candidates.some(row => !sameInitial(row.initialState, initialOf(row.slot))))
        throw new Error('Estado inicial incompatível com a revisão. Reabra o rascunho.');
      if (JSON.stringify(report.candidates.flatMap(row => row.initialNaturals ?? [])) !== JSON.stringify((result.initialNaturals ?? []).filter(grant => rows.some(row => row.slot === grant.slot && row.selected && !row.discarded))))
        throw new Error('Atributos extraordinários incompatíveis com a revisão. Reabra o rascunho.');
      if (equipmentRecipe && report.candidates.some(row => !matchesChances(row.equipment?.chances, equipmentRecipe, !!row.equipment?.advice)
        || !matchesAdvice(row.equipment?.advice, equipmentRecipe, (result.optimization?.quality ?? 0) > 0)))
        throw new Error('As chances de equipamento não correspondem ao que foi pedido. Nada foi criado.');
      if (report.candidates.some(row => !matchesLegendary(row.equipment, equipment.length ? legendary : undefined, equipment, item => availableModels.find(m => m.id === item.modelId && m.version === item.version)?.rarity)))
        throw new Error('A peça lendária devolvida não corresponde ao que foi autorizado. Nada foi criado.');
      if (!matchesLocks(report.candidates, kept)) throw new Error('Uma peça travada mudou. Nada foi criado.');
      if (report.candidates.some(row => !matchesInjury(row.priorInjury, priorInjury) || !matchesUnavailable(row, priorInjury)))
        throw new Error('A lesão antiga devolvida não corresponde ao que foi autorizado. Nada foi criado.');
      if (report.candidates.some(row => !matchesCyber(row.cybernetics, cybernetics))) throw new Error('A cibernética devolvida não corresponde ao que foi pedido. Nada foi criado.');
      if (report.candidates.some(row => !matchesAptitudes(row.aptitudes, aptitudeWeights))) throw new Error('As aptidões devolvidas não correspondem ao que foi pedido. Nada foi criado.');
      if (report.candidates.some(row => !matchesPurchase(row.purchase, purchase))) throw new Error('A compra devolvida não corresponde ao que foi pedido. Nada foi criado.');
      if (!matchesNarrative(report.candidates, report.candidates.map(row => review.find(item => item.slot === row.slot)?.name), narrative))
        throw new Error('Os nomes ou as características não correspondem ao que foi pedido. Nada foi criado.');
      if (report.candidates.some(row => !matchesOccasional(row.equipment?.occasional, row.equipment?.items ?? [], equipment) || !voxPercent.value && !assistedVox && !!selection.initialVox && !row.vox))
        throw new Error('O que deveria sair só às vezes não corresponde ao pedido. Nada foi criado.');
      if (report.candidates.some(row => !matchesIntegrity(row.equipment?.items ?? [], equipment)))
        throw new Error('A integridade do equipamento não corresponde ao que foi pedido. Nada foi criado.');
      if (report.candidates.some(row => !matchesTalentPlan(row.talentPlan, talentPreferences, row.talents, row.spent.talents, (result.optimization?.quality ?? 0) > 0, talentDepth || undefined, result.optimization?.synergy !== undefined)))
        throw new Error('Os talentos não correspondem às preferências pedidas. Nada foi criado.');
      if (profane && JSON.stringify(report.candidates.map(row => row.initialProfane?.choice)) !== JSON.stringify(profaneChoices))
        throw new Error('Planos integrais de Profanos incompatíveis com a seleção.');
      if (avatar && (!avatarChoices || !matchesAvatarPreparation(result.avatarPlans!, avatarChoices, commandId, report.candidates)))
        throw new Error('Aquisição integral de Avatar incompatível com a seleção.');
      if (echo && (!echoChoices || !matchesFirstEchoPreparation(result.firstEchoPlans!, echoChoices, report.candidates, selection.initialInnates)))
        throw new Error('Primeiro Eco integral incompatível com a seleção.');
      if (immortal && (!immortalChoices || !matchesImmortalPreparation(immortalChoices, commandId, report.candidates, selection.initialInnates)))
        throw new Error('Imortalidade integral incompatível com a seleção.');
      setStarter({ snapshot, report, selection, commandId });
    } catch (e) {
      setSaveError(e instanceof Error ? e.message : 'Não foi possível preparar a ficha integral.');
      if (e instanceof ApiError && e.status === 409 && selected.length > 1) setRefused({ snapshot, selection });
    }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  async function confirmStarter() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked || !starter || starter.snapshot !== history.current) return;
    if (!window.confirm(`Criar ${starter.report.candidates.length} NPCs privados na campanha? Esta gravação não pode ser desfeita pelo histórico local.`)) return;
    savingRef.current = true; setSaving(true); onBusy(true); setSaveError('');
    try {
      const ack = await api<{ commandId: string; characters: { characterId: string }[] }>(`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(draftId)}/starter-confirm`,
        { commandId: starter.commandId, seal: starter.report.seal, selection: starter.selection });
      if (ack.commandId !== starter.commandId || ack.characters.length !== starter.report.candidates.length) throw new Error('Confirmação incerta. Confira a campanha antes de repetir.');
      setStarter(null); setSaveMessage(`${ack.characters.length} NPCs privados criados na campanha.`);
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Confirmação incerta. Confira a campanha.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  const [assisted, setAssisted] = useState<{ snapshot: typeof history.current; configuration: string; next: QuickPreview; changes: AssistedChange[] } | null>(null);
  const activeAttributes = includeAttributes && canReroll(result, 'attributes'), activeSkills = includeSkills && canReroll(result, 'skills'), activeMasteries = includeMasteries && canReroll(result, 'masteries');
  const still = (Object.keys(variabilityNames) as VariabilityCategory[]).filter(category => !canReroll(result, category)).map(category => variabilityNames[category]);
  const releaseOptions = assistedReleaseOptions(activeSkills, activeAttributes, lockedKinds, lockedSkills, lockedMasteries, activeMasteries);
  const configuration = JSON.stringify([rerollSeed, activeSkills, activeAttributes, activeMasteries, lockedKinds, lockedSkills, lockedMasteries, release]);
  const proposal = assisted?.snapshot === history.current && assisted.configuration === configuration ? assisted : null;
  // A receita desta prévia, para as consultas que o servidor responde refazendo a conta.
  const recipe = () => ({
    expectedRevision: result.campaignRevision, seed: result.seed, quantity: result.candidates.length, level: result.level,
    potential: result.potential, energyStock: result.energyStock, variability: result.variability, variabilityOverrides: result.variabilityOverrides, extremeChance: result.extremeChance, optimization: result.optimization, genetics: result.genetics, originPreset: result.originPreset,
    specialization: result.specialization, primary: result.primary, secondary: result.secondary, skillPriorities: result.skillPriorities, masteryPriorities: result.masteryPriorities, limits: result.limits, levelChoices: result.levelChoices, initialRelics: recipeRelics, initialProfanes: recipeProfanes, initialAvatars: recipeAvatars, initialFirstEchoes: recipeEchoes, initialImmortals: recipeImmortals, initialNaturals: result.initialNaturals,
  });
  const [explanation, setExplanation] = useState<{ result: QuickPreview; value: Explanation } | null>(null);
  async function explainValues() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked) return;
    savingRef.current = true; setSaving(true); onBusy(true); setSaveError('');
    try {
      const value = await api<Explanation>(`/api/campaigns/${campaign}/generation/quick-explanation`, { ...recipe(), seedOverrides: result.seedOverrides });
      if (!matchesExplanation(value, result)) throw new Error('A resposta não corresponde a esta prévia, então nada foi explicado.');
      setExplanation({ result, value });
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível explicar os valores.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  async function compareOdds() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked) return;
    savingRef.current = true; setSaving(true); onBusy(true); setSaveError('');
    try {
      const request = recipe(), value = await api<QuickOdds>(`/api/campaigns/${campaign}/generation/quick-odds`, request);
      if (!matchesOdds(value, result.genetics, result.campaignRevision, result.levelChoices, result.extremeChance)) throw new Error('Resposta incompatível com o sorteio pedido.');
      setOdds({ result, value, request });
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível comparar as probabilidades.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  // A mesma receita, mudando só as seeds e travas individuais.
  const recipeWith = (seedOverrides: StageSeed[]) => ({
    expectedRevision: result.campaignRevision, seed: result.seed, quantity: result.candidates.length, level: result.level,
    potential: result.potential, energyStock: result.energyStock, variability: result.variability, variabilityOverrides: result.variabilityOverrides, extremeChance: result.extremeChance, optimization: result.optimization, genetics: result.genetics, originPreset: result.originPreset,
    specialization: result.specialization, primary: result.primary, secondary: result.secondary, skillPriorities: result.skillPriorities, masteryPriorities: result.masteryPriorities, limits: result.limits, levelChoices: result.levelChoices, seedOverrides, initialRelics: recipeRelics, initialProfanes: recipeProfanes, initialAvatars: recipeAvatars, initialFirstEchoes: recipeEchoes, initialImmortals: recipeImmortals, initialNaturals: result.initialNaturals,
  });
  async function applyNatural(plan: NaturalPlan) {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked || structuralLocked) return;
    const snapshot = history.current;
    savingRef.current = true; setSaving(true); onBusy(true); setReadiness(null); setSaveError(''); setSaveMessage('');
    try {
      const next = await api<QuickPreview>(`/api/campaigns/${campaign}/generation/quick-preview`,
        { ...recipeWith(result.seedOverrides ?? []), initialNaturals: plan.grants });
      if (!matchesNaturalPlan(result, next, plan)) throw new Error('Resposta incompatível com a concessão. Prévia original preservada.');
      setHistory(previous => previous.current === snapshot ? recordReview(previous, { ...previous.current, result: next, draftId: '', draftRevision: 0 }) : previous);
      setSaveMessage(`Atributos extraordinários do candidato ${plan.slot + 1} atualizados em nova prévia local. Rascunho anterior preservado.`);
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível aplicar a concessão.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  const previewWith = (seedOverrides: StageSeed[]) => api<QuickPreview>(`/api/campaigns/${campaign}/generation/quick-preview`, recipeWith(seedOverrides));
  async function previewAssisted() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked || structuralLocked) return;
    const plan = assistedStagePlan(result, rows, rerollSeed, activeSkills, activeAttributes, lockedKinds, lockedSkills, lockedMasteries, release, activeMasteries);
    setAssisted(null);
    if (!plan) { setSaveError('Escolha uma trava ativa, candidatos selecionados e uma seed válida.'); return; }
    const snapshot = history.current;
    savingRef.current = true; setSaving(true); onBusy(true); setSaveError(''); setSaveMessage('');
    try {
      const next = await previewWith(plan.seeds);
      const changes = assistedStageChanges(result, next, plan);
      if (!changes) throw new Error('Alternativa incompatível com as travas restantes. Prévia original preservada.');
      setAssisted({ snapshot, configuration, next, changes });
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível avaliar a alternativa.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  function acceptAssisted() {
    if (savingRef.current || blocked || structuralLocked || !proposal) return;
    setHistory(previous => previous.current === proposal.snapshot ? recordReview(previous, { ...previous.current,
      result: proposal.next, draftId: '', draftRevision: 0 }) : previous);
    setLockedKinds(previous => previous.filter(kind => `attribute:${kind}` !== release));
    setLockedSkills(previous => previous.filter(id => `skill:${id}` !== release));
    setLockedMasteries(previous => previous.filter(id => `mastery:${id}` !== release));
    setRelease(''); setAssisted(null); setReadiness(null); setSaveError('');
    setSaveMessage('Alternativa assistida aceita em nova prévia local. Rascunho anterior preservado.');
  }
  async function inspectConfirmation() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked || !draftId || draftRevision < 1) return;
    const review = reviewForServer(); if (!review) return;
    const snapshot = history.current;
    setReadiness(null); savingRef.current = true; setSaving(true); onBusy(true); setSaveError('');
    try {
      const report = await api<ConfirmationReadiness>(`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(draftId)}/confirmation-readiness`, {
        expectedDraftRevision: draftRevision, expectedCampaignRevision: result.campaignRevision,
        review,
      });
      if (report.draftId !== draftId || report.draftRevision !== draftRevision || report.campaignRevision !== result.campaignRevision
        || report.canConfirm !== false || JSON.stringify(report.selected.map(row => row.slot)) !== JSON.stringify(rows.filter(row => row.selected && !row.discarded).map(row => row.slot).sort((a, b) => a - b)))
        throw new Error('Diagnóstico incompatível. Reabra o rascunho.');
      setReadiness({ snapshot, report });
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível verificar a confirmação.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  async function refreshRevision() {
    if (savingRef.current || !outdated) return;
    const snapshot = history.current; const target = revision;
    savingRef.current = true; setSaving(true); onBusy(true); setSaveError(''); setSaveMessage(''); setReadiness(null); setStarter(null); setAssisted(null);
    try {
      let next: QuickPreview; let saved = draftRevision;
      if (draftId && draftRevision > 0) {
        const draft = await api<QuickDraft>(`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(draftId)}/revalidate`,
          { expectedDraftRevision: draftRevision, expectedCampaignRevision: target });
        if (draft.draftId !== draftId || draft.requiresRevalidation) throw new Error('Resposta incompatível. Seu trabalho local foi preservado.');
        next = draft.preview; saved = draft.draftRevision;
      } else next = await api<QuickPreview>(`/api/campaigns/${campaign}/generation/quick-preview`, {
        expectedRevision: target, seed: result.seed, quantity: result.candidates.length, level: result.level,
        potential: result.potential, energyStock: result.energyStock, variability: result.variability, variabilityOverrides: result.variabilityOverrides, extremeChance: result.extremeChance, optimization: result.optimization, genetics: result.genetics, originPreset: result.originPreset,
        specialization: result.specialization, primary: result.primary, secondary: result.secondary, skillPriorities: result.skillPriorities, masteryPriorities: result.masteryPriorities, limits: result.limits, levelChoices: result.levelChoices, seedOverrides: result.seedOverrides, initialRelics: recipeRelics, initialProfanes: recipeProfanes, initialAvatars: recipeAvatars, initialFirstEchoes: recipeEchoes, initialImmortals: recipeImmortals, initialNaturals: result.initialNaturals,
      });
      if (next.campaignRevision !== target || !samePopulation(next, result))
        throw new Error('As regras ou o catálogo mudaram e gerariam candidatos diferentes. Seu trabalho continua aqui para consulta; gere uma nova prévia para seguir.');
      setHistory(startReviewHistory({ ...snapshot, result: next, draftRevision: saved }));
      // Inatas e vínculos digitados continuam valendo para a mesma população; a reafirmação histórica é pedida de novo.
      setInnates(old => old?.preview === result ? { ...old, preview: next } : old);
      setRelicChoices(old => old?.preview === result ? { ...old, preview: next } : old);
      setSaveMessage('Prévia conferida na mesa atual. Nomes, seleções e escolhas foram mantidos.');
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível conferir agora. Seu trabalho local foi preservado.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  async function saveDraft() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked) return;
    const review = reviewForServer(); if (!review) return;
    setReadiness(null);
    const id = draftId || crypto.randomUUID();
    // A failed HTTP response may hide a committed save. Never undo across this boundary.
    setHistory(startReviewHistory({ ...history.current, draftId: id }));
    savingRef.current = true; setSaving(true); onBusy(true); setSaveError(''); setSaveMessage('');
    try {
      const saved = await api<QuickDraft>(`/api/campaigns/${campaign}/generation/quick-drafts`, {
        draftId: id, expectedDraftRevision: draftRevision, recipeVersion: result.recipeVersion, algorithmVersion: result.algorithmVersion,
        masteryBudgetVersion: result.masteryBudgetVersion, recipe: { expectedRevision: result.campaignRevision, seed: result.seed, quantity: result.candidates.length, level: result.level,
          potential: result.potential, energyStock: result.energyStock, variability: result.variability, variabilityOverrides: result.variabilityOverrides, extremeChance: result.extremeChance, optimization: result.optimization, genetics: result.genetics, originPreset: result.originPreset,
          specialization: result.specialization, primary: result.primary, secondary: result.secondary, skillPriorities: result.skillPriorities, masteryPriorities: result.masteryPriorities, limits: result.limits, levelChoices: result.levelChoices, seedOverrides: result.seedOverrides, initialRelics: recipeRelics, initialProfanes: recipeProfanes, initialAvatars: recipeAvatars, initialFirstEchoes: recipeEchoes, initialImmortals: recipeImmortals, initialNaturals: result.initialNaturals },
        review,
      });
      if (saved.draftId !== id || saved.requiresRevalidation || saved.currentCampaignRevision !== result.campaignRevision
        || saved.draftRevision < 1 || (saved.draftRevision !== draftRevision + 1 && saved.draftRevision !== draftRevision)
        || JSON.stringify(saved.preview) !== JSON.stringify(result)
        || !sameDraftRows(saved.review, review))
        throw new Error('Resposta de rascunho incompatível; reabra pelo ID antes de continuar.');
      setHistory(startReviewHistory({ result: saved.preview, rows: fromDraft(saved), draftId: id, draftRevision: saved.draftRevision }));
      setSaveMessage(`Rascunho salvo · revisão ${saved.draftRevision}.`);
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível salvar.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  const [alternativeSlot, setAlternativeSlot] = useState('');
  const [alternativeCount, setAlternativeCount] = useState(2);
  const [alternatives, setAlternatives] = useState<{ snapshot: typeof history.current; configuration: string; proposal: AlternativeProposal } | null>(null);
  const alternativeConfiguration = JSON.stringify([alternativeSlot, alternativeCount, rerollSeed, activeSkills, activeAttributes, activeMasteries, lockedKinds, lockedSkills, lockedMasteries]);
  const alternativeProposal = alternatives?.snapshot === history.current && alternatives.configuration === alternativeConfiguration ? alternatives.proposal : null;
  async function previewAlternatives() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked || structuralLocked || alternativeSlot === '') return;
    const plan = alternativePlan(result, rows, Number(alternativeSlot), rerollSeed, alternativeCount,
      { includeSkills: activeSkills, includeAttributes: activeAttributes, includeMasteries: activeMasteries, lockedKinds, lockedSkills, lockedMasteries });
    setAlternatives(null);
    if (!plan) { setSaveError('Escolha um candidato ativo, ao menos uma categoria e uma seed decimal de 64 bits válida.'); return; }
    const snapshot = history.current;
    savingRef.current = true; setSaving(true); onBusy(true); setSaveError(''); setSaveMessage('');
    try {
      const previews: QuickPreview[] = [];
      for (const option of plan.options) previews.push(await previewWith(option.seeds));
      const comparison = compareAlternatives(result, previews, plan);
      if (!comparison) throw new Error('Alternativa incompatível com o candidato ou as travas. Prévia original preservada.');
      setAlternatives({ snapshot, configuration: alternativeConfiguration, proposal: { slot: plan.slot, comparison,
        options: plan.options.map((option, i) => ({ seed: option.seed, preview: previews[i] })) } });
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível comparar as alternativas.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  function chooseAlternative(index: number) {
    const option = alternativeProposal?.options[index];
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked || structuralLocked || !alternatives || !option) return;
    setHistory(previous => previous.current === alternatives.snapshot ? recordReview(previous, { ...previous.current, result: option.preview, draftId: '', draftRevision: 0 }) : previous);
    setAlternatives(null); setReadiness(null); setSaveError('');
    setSaveMessage(`Alternativa ${index + 1} aplicada ao candidato ${alternativeProposal.slot + 1} em nova prévia local. Rascunho anterior preservado.`);
  }
  async function regenerate() {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked || structuralLocked) return;
    setReadiness(null);
    const seeds = stageSeeds(result, rows, rerollSeed, activeSkills, activeAttributes, lockedKinds, lockedSkills, lockedMasteries, activeMasteries);
    if (!seeds) { setSaveError('Selecione candidatos ativos e uma seed decimal de 64 bits válida.'); return; }
    const slots = filterReview(rows, 'selected').map(row => row.slot);
    savingRef.current = true; setSaving(true); onBusy(true); setSaveError(''); setSaveMessage('');
    try {
      const next = await previewWith(seeds);
      if (!respectsStageLocks(result, next, slots, activeSkills, seeds, activeAttributes, activeMasteries)) throw new Error('Resposta violou as travas. Prévia anterior preservada.');
      setHistory(previous => recordReview(previous, { ...previous.current, result: next, draftId: '', draftRevision: 0 }));
      setSaveMessage('Regeneração concluída em nova prévia local. Rascunho anterior preservado; salve como novo se desejar.');
    } catch (e) { setSaveError(e instanceof Error ? e.message : 'Não foi possível regenerar.'); }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  const [editSlot, setEditSlot] = useState('');
  const [transferSlot, setTransferSlot] = useState('');
  const [transferCategory, setTransferCategory] = useState<TransferCategory>('skill');
  const [transferFrom, setTransferFrom] = useState('');
  const [transferTo, setTransferTo] = useState('');
  const [transferAmount, setTransferAmount] = useState('1');
  const transferOptions = transferSlot === '' ? [] : transferValues(result, Number(transferSlot), transferCategory);
  const transferPlan = transferSlot === '' ? null : manualTransferPlan(result, rows, Number(transferSlot), transferCategory, transferFrom, transferTo, transferAmount);
  // Diagnóstico da última transferência recusada. Só vale enquanto a mesma transferência estiver no formulário.
  const [transferCheck, setTransferCheck] = useState<{ snapshot: typeof history.current; plan: string; row: PinCheck; seed: StageSeed } | null>(null);
  const transferConflict = transferCheck?.snapshot === history.current && transferCheck.plan === JSON.stringify(transferPlan) ? transferCheck : null;
  const applyTransfer = () => transferPlan ? applyValues(transferPlan, next => matchesManualTransfer(result, next, transferPlan), 'Transferência manual aplicada em nova prévia local. Rascunho anterior preservado.') : Promise.resolve();
  const applyEdit = (plan: EditPlan) => applyValues(plan, next => matchesManualEdit(result, next, plan), 'Valores aplicados em nova prévia local. Rascunho anterior preservado.');
  async function applyValues(transferPlan: { slot: number; seeds: StageSeed[] }, matches: (next: QuickPreview) => boolean, done: string) {
    if (outdated) { setSaveError(outdatedMessage); return; }
    if (savingRef.current || blocked || structuralLocked) return;
    const snapshot = history.current;
    savingRef.current = true; setSaving(true); onBusy(true); setReadiness(null); setSaveError(''); setSaveMessage(''); setTransferCheck(null);
    try {
      const next = await previewWith(transferPlan.seeds);
      if (!matches(next)) throw new Error('Resposta incompatível com a edição. Prévia original preservada.');
      setHistory(previous => previous.current === snapshot ? recordReview(previous, { ...previous.current, result: next, draftId: '', draftRevision: 0 }) : previous);
      setSaveMessage(done);
    } catch (e) {
      setSaveError(e instanceof Error ? e.message : 'Não foi possível aplicar a edição.');
      const seed = transferPlan.seeds.find(item => item.slot === transferPlan.slot);
      if (e instanceof ApiError && e.code === 'generation_quick_limits_infeasible' && result.limits && seed) {
        // Só leitura. Se o diagnóstico falhar, fica a recusa original, sem palpite.
        const check = await api<LimitCheck>(`/api/campaigns/${campaign}/generation/quick-limits-check`, recipeWith([seed])).catch(() => null);
        const row = check && pinCheckFor(check, result.limits, transferPlan.slot, result.campaignRevision);
        if (row) setTransferCheck({ snapshot, plan: JSON.stringify(transferPlan), row, seed });
      }
    }
    finally { savingRef.current = false; setSaving(false); onBusy(false); }
  }
  const [filter, setFilter] = useState<ReviewFilter>('active');
  const [metric, setMetric] = useState<QuickMetric>('hp');
  const visible = filterReview(rows, filter);
  const activeVisible = visible.filter(row => !row.discarded).map(row => row.slot);
  const selected = filterReview(rows, 'selected');
  const active = filterReview(rows, 'active');
  const comparison = compareMetric(result, selected, metric);
  const [topCount, setTopCount] = useState('3');
  const [topOrder, setTopOrder] = useState<MetricOrder>('highest');
  const top = /^\d{1,3}$/.test(topCount) ? topByMetric(result, rows, metric, Number(topCount), topOrder) : null;
  function selectTop() {
    if (savingRef.current || blocked || !top) return;
    setReadiness(null); setSaveError('');
    setHistory(previous => recordReview(previous, { ...previous.current, rows: selectOnly(previous.current.rows, top.slots) }));
    const names = (slots: number[]) => slots.map(slot => slot + 1).join(', ');
    setSaveMessage(`Seleção trocada por ${topOrder === 'highest' ? 'maior' : 'menor'} ${label}: candidatos ${names(top.slots)}.${
      top.slots.length < Number(topCount) ? ` Pedidos ${Number(topCount)}, selecionados ${top.slots.length}: não há mais ativos com essa medida.` : ''}${
      top.tied.length ? ` Empatados com o último e fora pela ordem dos candidatos: ${names(top.tied)}.` : ''}${
      top.missing.length ? ` Sem essa medida, não concorreram: ${names(top.missing)}.` : ''} Nada foi aprovado ou descartado.`);
  }
  const label = metrics.find(item => item.id === metric)?.label ?? metric;
  const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 3 });
  function change(action: ReviewAction, slots: number[]) {
    if (savingRef.current || blocked) return;
    setReadiness(null);
    setHistory(previous => recordReview(previous, { ...previous.current, rows: applyReview(previous.current.rows, action, slots) }));
  }
  function changeIdentity(slot: number, field: 'name' | 'description', value: string) {
    if (savingRef.current || blocked) return;
    setReadiness(null);
    setHistory(previous => {
      const identity = previous.current.rows.find(row => row.slot === slot)?.identity ?? { name: '', description: '' };
      return recordReview(previous, { ...previous.current, rows: editIdentity(previous.current.rows, slot, { ...identity, [field]: value }) });
    });
  }
  function changeInitial(slot: number, value: Partial<InitialForm>) {
    if (savingRef.current || blocked) return;
    setReadiness(null);
    setHistory(previous => recordReview(previous, { ...previous.current, rows: editInitial(previous.current.rows, slot, value) }));
  }
  function navigateHistory(action: typeof undoReview, message: string) {
    if (savingRef.current || blocked) return;
    setReadiness(null); setHistory(action); setSaveMessage(message); setSaveError('');
  }
  function download(format: 'csv' | 'json') {
    const data = selectedExport(result, rows);
    if (!data) return;
    const url = URL.createObjectURL(new Blob([format === 'csv' ? '\uFEFF' + data.csv : data.json],
      { type: format === 'csv' ? 'text/csv;charset=utf-8' : 'application/json' }));
    const link = document.createElement('a');
    link.href = url; link.download = `dualidade-previa-parcial.${format}`;
    document.body.appendChild(link); link.click(); link.remove();
    window.setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
  return <section aria-label="Revisão da prévia">
    <h3>Revisão local dos candidatos</h3>
    <p className="muted">Favoritos, seleção e descarte são locais até salvar. Gerar nova prévia ou sair da aba descarta alterações não salvas. Selecionar não confirma fichas.</p>
    {outdated && <div role="status" className="panel"><p>A mesa mudou desde esta prévia. Você pode continuar editando; salvar, regenerar e confirmar pedem uma conferência rápida.</p>
      <button type="button" disabled={saving} onClick={() => void refreshRevision()}>Conferir na mesa atual</button></div>}
    <fieldset disabled={saving || blocked} style={{ border: 0, padding: 0, margin: 0 }}>
    <section aria-label="Template da receita-base">
      <h4>Template da receita-base</h4>
      <p className="muted">Exporta apenas os parâmetros reutilizáveis. Não inclui seed do lote, quantidade, travas, atributos extraordinários, candidatos ou dados da campanha. Rascunhos com planos obrigatórios de Relíquia, Profano, Avatar, Primeiro Eco ou Imortalidade não são exportáveis como template.</p>
      <button type="button" disabled={exportQuickTemplate(result) === null} onClick={() => {
        const template = exportQuickTemplate(result);
        if (template === null) return;
        const url = URL.createObjectURL(new Blob([template], { type: 'application/json' }));
        const link = document.createElement('a'); link.href = url; link.download = 'dualidade-template-receita.json';
        document.body.appendChild(link); link.click(); link.remove(); window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      }}>Exportar template da receita</button>
    </section>
    <TemplateSaveForm campaign={campaign} revision={revision} disabled={saving || blocked || outdated} recipe={recipeOf(result)} page={library} labels={templateLabels} onPage={onLibrary} />
    <section aria-label="Histórico local da revisão">
      <h4>Histórico local</h4>
      <p className="muted">Até 40 alterações locais. Salvar (inclusive uma tentativa com erro), reabrir ou gerar outra população inicia um novo histórico. Não desfaz gravações no banco.</p>
      <div className="actions">
        <button type="button" disabled={!history.past.length} onClick={() => navigateHistory(undoReview, 'Alteração local desfeita.')}>Desfazer alteração local</button>
        <button type="button" disabled={!history.future.length} onClick={() => navigateHistory(redoReview, 'Alteração local refeita.')}>Refazer alteração local</button>
        <button type="button" disabled={history.current === history.checkpoint} onClick={() => navigateHistory(restoreReviewCheckpoint, 'Ponto de partida local restaurado.')}>Restaurar ponto de partida</button>
        <button type="button" disabled={highRelic || profane || avatar || echo || immortal || naturalSlots.length > 0 || !draftId || draftRevision < 1} onClick={() => navigateHistory(duplicateReview, 'Cópia local separada do rascunho original.')}>Duplicar como novo rascunho</button>
      </div>
    </section>
    <button type="button" disabled={saving || blocked} onClick={() => void saveDraft()}>{saving ? 'Salvando…' : 'Salvar rascunho privado'}</button>
    {draftId && <label>ID para reabrir<input readOnly value={draftId} /></label>}
    {draftRevision > 0 && <p>Revisão salva: {draftRevision}. Guarde o ID para reabrir esta revisão mais recente.</p>}
    {(result.candidates.some(row => (candidateLevel(result, row) ?? 0) > 2) || profane || avatar || echo || immortal || !canConfirmOrigin(result.originPreset)) && <section aria-label="Preparação da confirmação">
      <h4>Preparação da confirmação</h4>
      <p className="muted">Verifica a revisão salva no servidor. Não cria personagens nem libera conteúdo pendente.</p>
      <button type="button" disabled={!draftId || draftRevision < 1 || saving || blocked} onClick={() => void inspectConfirmation()}>Verificar pendências de confirmação</button>
      {readiness?.snapshot === history.current && <div role="status">
        <p><strong>Confirmação bloqueada.</strong> {readiness.report.selected.length} candidatos selecionados na revisão salva.</p>
        <p>{readiness.report.talentDefinitionsWithGenerationEvidence} de {readiness.report.currentTalentDefinitions} talentos atuais com evidência completa de geração nesta consulta.</p>
        <ul>{readiness.report.blockers.map(code => <li key={code}>{readinessLabels[code] ?? code}</li>)}</ul>
        <p>Etapas pendentes: {readiness.report.pending.map(code => pendingLabels[code] ?? code).join(', ')}.</p>
        {readiness.report.selected.map(row => <div key={row.slot}>
          <strong>Candidato {row.slot + 1} · {row.talentPointsRequired} pontos de talento pendentes</strong>
          <ul>{row.blockers.map(code => <li key={code}>{readinessLabels[code] ?? code}</li>)}</ul>
        </div>)}
      </div>}
    </section>}
    {result.level <= 10 && canConfirmOrigin(result.originPreset) && <section data-jump="sheets" aria-label={result.levelChoices ? 'Confirmação integral com nível sorteado' : `Confirmação integral N${result.level}`}>
      <h4>Confirmação integral {result.levelChoices ? 'com nível sorteado' : `N${result.level}`}</h4>
      {result.originPreset?.endsWith('-acceptance-empty') && <p>Aceitação: forma humana inicial, 10 rodadas de Ascensão disponíveis. {immortal ? 'Capacidades não vazias indisponíveis neste adaptador.' : 'As escolhas narrativas podem ser registradas abaixo.'}</p>}
      {result.originPreset?.endsWith('-assimilation-empty') && <p>Assimilação permanente: sem limite de rodadas de Ascensão e sem histórico fabricado. {immortal ? 'Capacidades não vazias indisponíveis neste adaptador.' : 'As escolhas narrativas podem ser registradas abaixo.'}</p>}
      {immortal && <p>Imortalidade histórica: reafirmação obrigatória, Inata própria, teto 6. Vox inicial e capacidades não vazias indisponíveis neste adaptador. Nenhum evento de combate é executado.</p>}
      {echo && <p>Primeiro Eco histórico: reafirmação obrigatória. Aprendizado inicial de Vox indisponível neste adaptador. Nenhum evento de combate é executado.</p>}
      {avatar && <p>Avatar: aquisição explícita e reafirmação obrigatória. Aprendizado inicial de Vox indisponível neste adaptador. Nenhum Aspecto é concedido.</p>}
      <p className="muted">{immortal ? 'Selecione, nomeie e salve os candidatos. Inata narrativa privada e reafirmação histórica por slot são obrigatórias. A prévia integral usa talentos revisados; Relíquia inicial e Vox estão indisponíveis neste adaptador.' : 'Selecione, nomeie e salve os candidatos. A prévia integral preenche o orçamento com talentos revisados e pré-requisitos válidos, com equipamento convencional e aprendizado de Vox opcionais. Origens puras N1–N6 exigem uma Inata narrativa por candidato, sem executor. Desconhecimento preserva a forma indeterminada e a Ascensão narrativa, sem aprendizado inicial de Vox neste fluxo. Vínculos iniciais de Relíquias existentes são opcionais para humanos e híbridos N1–N4 e obrigatórios N5–N6, sem sorteio ou novas almas. O vínculo não define a forma racial. Descrição vai para notas privadas do mestre.'}</p>
      {pureOrigin && <fieldset disabled={saving || blocked}><legend>Inatas narrativas obrigatórias</legend>
        <p>Uma por alma, declarada pelo mestre. Não cria manifestação executável, custo, efeito, maestria ou autorização automática. Registro privado; não integra o rascunho parcial.</p>
        {selected.map(row => <div key={row.slot} aria-label={`Inata do candidato ${row.slot + 1}`}>
          <h5>{row.identity?.name || `Candidato ${row.slot + 1}`}</h5>
          <label>Nome da Inata<input maxLength={100} value={innateFor(row.slot).name} onChange={e => editInnate(row.slot, 'name', e.target.value)} /></label>
          <label>Conceito da Inata<textarea maxLength={10000} value={innateFor(row.slot).concept} onChange={e => editInnate(row.slot, 'concept', e.target.value)} /></label>
          <label>Descrição narrativa<textarea maxLength={20000} value={innateFor(row.slot).description} onChange={e => editInnate(row.slot, 'description', e.target.value)} /></label>
          <label>Limitações narrativas<textarea maxLength={10000} value={innateFor(row.slot).limitations} onChange={e => editInnate(row.slot, 'limitations', e.target.value)} /></label>
        </div>)}
      </fieldset>}
      {supportsAcceptance && <details><summary>Capacidades de Aceitação (opcional)</summary>
        <p className="muted">Até duas escolhas narrativas por NPC, comuns à seleção. Custo de referência fixo de 0 a 500 ou variável. Não concede aprendizado, acesso a executor ou uso automático. O plano é local e será selado na confirmação.</p>
        <fieldset disabled={saving || blocked}><legend>Registro narrativo inicial</legend>
          <label>Nome da capacidade<input value={capacityName} maxLength={100} onChange={e => setCapacityName(e.target.value)} /></label>
          <label>Fonte da capacidade<input value={capacitySource} maxLength={1000} onChange={e => setCapacitySource(e.target.value)} /></label>
          <label><input type="checkbox" checked={variableCapacity} onChange={e => setVariableCapacity(e.target.checked)} /> Referência variável</label>
          {!variableCapacity && <label>Custo fixo de referência<input type="number" min="0" max="500" step="any" value={capacityCost} onChange={e => setCapacityCost(e.target.value)} /></label>}
          <button type="button" disabled={!canAddCapacity} onClick={addCapacity}>Adicionar capacidade narrativa</button>
        </fieldset>
        {acceptanceChoices.map((choice, index) => <p key={choice.name}>{choice.name} · {choice.variableReference ? 'Referência variável' : `Custo de referência ${choice.fixedReferenceCost}`} · {choice.source}
          <button type="button" disabled={saving || blocked} onClick={() => { setAcceptanceChoices(old => old.filter((_, i) => i !== index)); setStarter(null); }}>Remover capacidade {index + 1}</button>
        </p>)}
      </details>}
      {(highRelic || profane || avatar || echo || immortal) && <fieldset disabled={saving || blocked}><legend>{immortal ? 'Reafirmar Imortalidade histórica' : echo ? 'Reafirmar Primeiro Eco histórico' : avatar ? 'Reafirmar aquisições autorais de Avatar' : profane ? 'Reafirmar planos autorais de Profanos' : 'Reafirmar planos N5–N6'}</legend>
        <p>Reafirme as escolhas salvas para os candidatos selecionados. Não altere o plano neste rascunho. Desmarque os candidatos já confirmados ou inválidos e salve a seleção restante.</p>
        {selected.map(row => { const authored = result.profanePlans?.find(item => item.choice.slot === row.slot);
          const acquisition = result.avatarPlans?.find(item => item.choice.acquisition.slot === row.slot);
          const history = result.firstEchoPlans?.find(item => item.choice.acquisition.slot === row.slot);
          const immortalHistory = result.immortalPlans?.find(item => item.choice.slot === row.slot);
          const plan = history?.relicPlan ?? acquisition?.relicPlan ?? authored?.relicPlan ?? result.relicPlans?.find(item => item.choice.slot === row.slot);
          const failure = result.relicFailures?.find(item => item.slot === row.slot);
          return <div key={row.slot} aria-label={`Plano salvo do candidato ${row.slot + 1}`}>
            {authored && <div><p>Transformação: {authored.choice.transformationSource}</p><p>Inata: {authored.choice.innate.name} · {authored.choice.innate.concept}</p><p>{authored.choice.innate.description}</p><p>{authored.choice.innate.limitations}</p></div>}
            {immortalHistory && <p>Imortalidade: {immortalHistory.choice.moment} · {immortalHistory.choice.source} · Idade congelada: {immortalHistory.choice.ageAtAcquisition} · Sacrifício memorial atestado</p>}
            {history && <p>Primeiro Eco: {history.choice.acquisition.moment} · {history.choice.acquisition.source}</p>}
            {acquisition && <p>Aquisição: {acquisition.choice.acquisition.moment} · {acquisition.choice.acquisition.source}</p>}
            {plan && <p>{plan.name} · {plan.choice.personalizedForm} · {plan.choice.source}</p>}
            {failure && <p role="status">Relíquia inválida nesta revisão: {readinessLabels[failure.error] ?? failure.error}</p>}
            <label><input type="checkbox" disabled={(!plan && !acquisition && !history && !immortalHistory) || !!failure} checked={reaffirmed.includes(row.slot)} onChange={e => {
              const checked = e.target.checked;
              setReaffirmation(old => ({ preview: result, slots: [...(old?.preview === result ? old.slots : []).filter(slot => slot !== row.slot), ...(checked ? [row.slot] : [])] })); setStarter(null);
            }} />Reafirmo o plano {immortal ? 'de Imortalidade' : echo ? 'de Primeiro Eco' : avatar ? 'de Avatar' : profane ? 'de Profano' : 'de Relíquia'} do candidato {row.slot + 1}</label>
          </div>;
        })}
      </fieldset>}
      {supportsRelic && <details><summary>Vínculo inicial de Relíquia (opcional)</summary>
        <p className="muted">Somente Relíquia existente, sem vínculo ativo e com identidade verificável. Escolha individual com consentimento atestado pelo mestre. O candidato passa a Sobrenatural (cap 6), mantendo nível, orçamentos, natureza e estágio racial; esta prévia parcial continua limitada a N1–N4. Não concede revelação, maestria nem Liberação.</p>
        {selected.map(row => {
          const choice = relicFor(row.slot);
          return <fieldset key={row.slot} disabled={saving || blocked}><legend>Relíquia do candidato {row.slot + 1}</legend>
            <label>Relíquia existente<select value={choice.relicId} onChange={e => editRelic(row.slot, { relicId: e.target.value, personalizedForm: '', consent: false, source: '' })}>
              <option value="">Sem Relíquia</option>{availableRelics.map(r => <option key={r.id} value={r.id}>{r.name}</option>)}
            </select></label>
            {choice.relicId && <><label>Forma personalizada<input maxLength={1000} value={choice.personalizedForm} onChange={e => editRelic(row.slot, { personalizedForm: e.target.value })} /></label>
              <label>Fonte do consentimento<input maxLength={1000} value={choice.source} onChange={e => editRelic(row.slot, { source: e.target.value })} /></label>
              <label><input type="checkbox" checked={choice.consent} onChange={e => editRelic(row.slot, { consent: e.target.checked })} /> Atesto o consentimento da Relíquia para este portador</label></>}
          </fieldset>;
        })}
        {invalidRelics && <p role="status">Cada Relíquia precisa de um único portador, forma e consentimento com fonte.</p>}
      </details>}
      {kit && <TemplateKitUse campaign={campaign} revision={revision} disabled={saving || blocked || outdated} name={kit.name} kit={kit.kit} onEquipment={takeEquipment} onTalents={recipe => { setTalentForm(formOf(recipe)); setStarter(null); }} />}
      <TalentPreferencePanel depth={talentDepth} onDepth={next => { setTalentDepth(next); setStarter(null); }} talents={available} withheld={withheld} stranded={strandedTalents} form={talentForm} disabled={saving || blocked} missing={talentPreferences === null && strandedTalents.length === 0} onChange={next => { setTalentForm(next); setStarter(null); }}
        library={<TalentSetPanel campaign={campaign} revision={revision} disabled={saving || blocked || outdated} catalog={talents} recipe={talentPreferences ? { preferences: talentPreferences } : null}
          onUse={recipe => { setTalentForm(formOf(recipe)); setStarter(null); }} />} />
      <details><summary>Equipamento inicial (opcional)</summary>
        <p className="muted">Escolha modelos verificados da campanha. No modo manual, todos recebem o mesmo conjunto. No assistido, o servidor propõe alternativas individuais dentre os modelos indicados, podendo deixar posições vazias. Mochila permanece fixa. Não é compra, transferência de estoque ou concessão de Relíquias. O plano é local e exige confirmação explícita.</p>
        {availableModels.length === 0 ? <p>Sem modelos verificados com peso e integridade registrados. Cadastre-os em Inventário e catálogos.</p> : <fieldset disabled={saving || blocked}>
          <legend>Conjunto convencional para a seleção</legend>
          <label><input type="checkbox" checked={assistedEquipment} onChange={e => { setAssistedEquipment(e.target.checked); setEquipment([]); setLocks([]); setWeighRarity(false); setStarter(null); }} /> Propor equipamento individual (alternativas indicadas pelo mestre)</label>
          <p className="muted">Alternar o modo limpa as escolhas anteriores.</p>
          <label>Modelo inicial<select value={equipmentModel} onChange={e => { setEquipmentModel(e.target.value); setEquipmentPlacement(0); setEquipmentQuantity(1); setEquipmentIntegrity(''); setPieceProfile({ kind: '', defense: '', block: '' }); }}>
            <option value="">Escolha um modelo</option>
            {availableModels.map(m => <option key={JSON.stringify([m.id, m.version])} value={JSON.stringify([m.id, m.version])}>{m.name} ({m.version}) · {m.weightKg} kg</option>)}
          </select></label>
          <label>Posição inicial<select value={equipmentPlacement} onChange={e => { setEquipmentPlacement(Number(e.target.value)); setPieceProfile({ kind: '', defense: '', block: '' }); }}>
            {positions.map(pos => <option key={pos} value={pos}>{equipmentPositions[pos]}</option>)}
          </select></label>
          <label>Quantidade por NPC<input type="number" min="1" max={stackable ? 100 : 1} value={equipmentQuantity} onChange={e => setEquipmentQuantity(Number(e.target.value))} /></label>
          {chosenModel && <><label>Integridade inicial (opcional, máxima {exactNumber(chosenModel.maximumIntegrity)})<input inputMode="decimal" maxLength={30} value={equipmentIntegrity} onChange={e => setEquipmentIntegrity(e.target.value)} /></label>
            {!initialIntegrity && <p role="status">Digite um valor maior que zero e até a máxima do modelo, com no máximo 15 algarismos.</p>}
            <p className="muted">Em branco, a peça começa inteira. O valor vale para todas as unidades desta linha e para todos os NPCs que a receberem.</p></>}
          {chosenModel && equipmentPlacement === 0 && <><label>Só às vezes, em % por NPC (opcional)<input inputMode="decimal" maxLength={8} value={equipmentPercent} onChange={e => setEquipmentPercent(e.target.value)} /></label>
            {occasional.value === null && <p role="status">Digite uma chance acima de 0 e até 100%.</p>}
            <p className="muted">Em branco, todos levam. Com a chance, cada NPC é sorteado, e quem passaria da carga confortável fica sem a peça.</p></>}
          {chosenModel && equipmentPlacement >= 3 && <fieldset><legend>Números no combate (opcional)</legend>
            {equipmentPlacement === 4 && <label>Tipo da armadura no combate<select value={pieceProfile.kind} onChange={e => setPieceProfile(old => ({ ...old, kind: e.target.value }))}><option value="">Não informar</option>{armorKinds.slice(1).map((name, index) => <option key={name} value={index + 1}>{name}</option>)}</select></label>}
            <label>Bônus de defesa no combate<input inputMode="numeric" maxLength={4} value={pieceProfile.defense} onChange={e => setPieceProfile(old => ({ ...old, defense: e.target.value }))} /></label>
            <label>Bônus de bloqueio no combate<input inputMode="numeric" maxLength={4} value={pieceProfile.block} onChange={e => setPieceProfile(old => ({ ...old, block: e.target.value }))} /></label>
            {!defenseProfile && <p role="status">Preencha {equipmentPlacement === 4 ? 'o tipo e os dois bônus' : 'os dois bônus'} com números de 0 a 1.000, ou deixe tudo em branco.</p>}
            <p className="muted">São os números que você vai pôr no perfil de combate, porque é ele que o combate lê. Com eles, a escolha inteligente compara as peças da mesma raridade e as contas de defesa da ficha incluem a peça. Não preenchem o perfil por você.</p></fieldset>}
          <button type="button" disabled={!canAddEquipment || occasional.value === null} onClick={addEquipment}>Adicionar equipamento inicial</button>
        </fieldset>}
        {equipment.map((item, index) => <p key={JSON.stringify([index, item.modelId, item.version, item.placement])}>
          {availableModels.find(m => m.id === item.modelId && m.version === item.version)?.name ?? item.modelId} · {equipmentPositions[item.placement]} · {item.quantity} un.{integrityText(item)}{occasionalText(item)}{profileText(item)}
          <button type="button" disabled={saving || blocked} onClick={() => { setEquipment(old => old.filter((_, i) => i !== index)); setStarter(null); }}>Remover equipamento {index + 1}</button>
        </p>)}
        {rarities.length > 0 && <fieldset disabled={saving || blocked}><legend>Raridade no sorteio</legend>
          <label className="checkbox"><input type="checkbox" checked={weighRarity} onChange={e => { setWeighRarity(e.target.checked); setStarter(null); }} /> Digitar pesos por raridade</label>
          {weighRarity ? <>
            {rarities.map(rarity => <label key={rarity}>Peso de {rarityName(rarity)}<input inputMode="numeric" maxLength={7} value={rarityText[rarity] ?? ''}
              onChange={e => { setRarityText(old => ({ ...old, [rarity]: e.target.value })); setStarter(null); }} /></label>)}
            <p className="muted">Peso é influência no sorteio, não garantia nem cota. Vale para cada modelo indicado daquela raridade, multiplicado por 1 mais a maestria que ele usa. A posição vazia vale 1; na mão principal, 1 mais Artes Marciais. Zero tira a raridade do sorteio. Nível, Potencial e riqueza não entram. As chances reais aparecem em cada ficha preparada.</p>
            {missingWeights && <p role="status">Digite um número inteiro de 0 a 1.000.000 para cada raridade. Nenhum peso é suposto.</p>}
          </> : <p className="muted">Sem pesos digitados vale a redução experimental padrão: quanto maior a raridade, menor a chance.</p>}
        </fieldset>}
        {heldPieces.length > 0 && <fieldset disabled={saving || blocked}><legend>Posições travadas</legend>
          <ul aria-label="Posições travadas">{heldPieces.map(lock => <li key={lockKey(lock)}>Candidato {lock.slot + 1}, {equipmentPositions[lock.placement]}: {lock.modelId ? modelName(lock, models) : 'vazia'}{' '}
            <button type="button" onClick={() => { setLocks(old => old.filter(item => lockKey(item) !== lockKey(lock))); setStarter(null); }}>Destravar {equipmentPositions[lock.placement].toLowerCase()} do candidato {lock.slot + 1}</button></li>)}</ul>
          <p className="muted">Ficam como estão nas próximas preparações, mesmo que você regenere atributos, perícias ou maestrias, ou mude os pesos. Se a peça deixar de caber no candidato, a preparação é recusada e nada é trocado.</p></fieldset>}
        {assistedEquipment && equipment.length > 0 && <fieldset disabled={saving || blocked}><legend>Peça lendária rara</legend>
          <label>Chance de peça lendária, em % por NPC<input inputMode="decimal" maxLength={8} placeholder="0,2" value={legendaryChance} onChange={e => { setLegendaryChance(e.target.value); setStarter(null); }} /></label>
          <label>Teto de preço, só para o conjunto com a lendária (opcional)<input inputMode="decimal" maxLength={12} value={legendaryPrice} onChange={e => { setLegendaryPrice(e.target.value); setStarter(null); }} /></label>
          <p className="muted">Em branco, vale o sorteio de cima. Com a chance digitada, é um sorteio por NPC, não por posição: quando sai, ele recebe uma das lendárias que você indicou; quando não sai, nenhuma. O valor experimental aprovado é 0,2. Relíquia nunca entra. Nada é cobrado: o teto só vale quando a lendária sai, e tira dela os conjuntos que passam dele ou não têm preço. Se nenhum couber, o NPC segue com o sorteio comum, que não tem teto.</p>
        </fieldset>}
        <EquipmentSetPanel campaign={campaign} revision={revision} disabled={saving || blocked || outdated} models={models} recipe={equipmentRecipe} onUse={takeEquipment} />
      </details>
      {!avatar && !echo && !immortal && supportsInitialVox(result.originPreset) && <details>
        <summary>Conhecimento inicial de Vox (opcional)</summary>
        <p>Aprendizado explícito pelo mestre: conjunto fixo ou propostas individuais dentre os Vox indicados. O servidor verifica INT, slots, raça e revisão. Não concede maestria, ativação nem disponibilidade de Energy. A escolha fica local à confirmação e não é salva no rascunho.</p>
        <fieldset disabled={saving || blocked}>
          <label><input type="checkbox" checked={assistedVox} onChange={e => { setAssistedVox(e.target.checked); setStarter(null); }} /> Propor Vox individuais</label>
          {assistedVox && <label>Máximo de novos Vox por NPC<select value={voxLimit} onChange={e => { setVoxLimit(Number(e.target.value)); setStarter(null); }}>
            {Array.from({ length: 28 }, (_, index) => index + 1).map(n => <option key={n} value={n}>{n}</option>)}
          </select></label>}
          {assistedVox && <label>Política de seleção de Vox<select value={voxPolicy} onChange={e => { setVoxPolicy(e.target.value as VoxPolicy); setStarter(null); }}>
            {rolePicked && <option value="fit">Pela função que cumprem para o papel do NPC</option>}<option value="uniform">Uniforme entre os elegíveis</option><option value="prefer-payable">Priorizar pagamento inicial comprovado</option><option value="only-payable">Somente pagamento inicial comprovado</option>
          </select></label>}
          {assistedVox && voxPolicy === 'fit' && <p className="muted">Avalia o que cada Vox faz (dano, área, controle, proteção, cura, mobilidade, investigação ou utilidade), o papel do NPC, INT e pagamento, e evita repetir função.</p>}
          {assistedVox && <p className="muted">Sorteio sem reposição até o limite e os slots disponíveis. As opções de pagamento usam custo, saldo e vazão iniciais de cada NPC para um único Vox isolado. Desconhecido não significa impossível. Não é autorização de uso automático nem prova de conjuração em combate.</p>}
          <label>Só às vezes, em % por NPC que sabe Vox (opcional)<input inputMode="decimal" maxLength={8} value={voxChance} onChange={e => { setVoxChance(e.target.value); setStarter(null); }} /></label>
          <p className="muted">Em branco, todos recebem o conhecimento acima. Com a chance, cada NPC é sorteado uma vez. INT, slots e raça são conferidos em todos, mesmo em quem não saiu.</p>
          <label>Vox inicial<select value={voxChoice} onChange={e => setVoxChoice(e.target.value)}>
            <option value="">Selecione uma definição publicada</option>
            {availableVox.map(d => <option key={JSON.stringify([d.id, d.version])} value={JSON.stringify([d.id, d.version])}>{d.name} · Grau {d.voxGrade} · {d.version}</option>)}
          </select></label>
          <button type="button" disabled={!chosenVox || initialVox.length >= (assistedVox ? 256 : 28) || initialVox.some(p => p.id === chosenVox?.id)} onClick={() => {
            if (!chosenVox || savingRef.current || blocked) return;
            setInitialVox(old => [...old, { id: chosenVox.id, version: chosenVox.version }]); setStarter(null);
          }}>Adicionar conhecimento inicial</button>
          {assistedVox && availableVox.length > initialVox.length && <button type="button" onClick={() => { setInitialVox(latestVox.slice(0, 256).map(item => ({ id: item.id, version: item.version }))); setStarter(null); }}>Indicar o catálogo inteiro ({latestVox.length} Vox)</button>}
          {initialVox.length > 12 && <button type="button" onClick={() => { setInitialVox([]); setStarter(null); }}>Limpar os {initialVox.length} Vox indicados</button>}
        </fieldset>
        {initialVox.length > 12 ? <p>{initialVox.length} Vox indicados. Cada NPC aprende até o máximo escolhido acima.</p> : initialVox.map(pin => <p key={pin.id}>{availableVox.find(d => d.id === pin.id && d.version === pin.version)?.name ?? pin.id} · {pin.version}
          <button type="button" disabled={saving || blocked} onClick={() => { setInitialVox(old => old.filter(p => p.id !== pin.id)); setStarter(null); }}>Remover Vox {pin.id}</button>
        </p>)}
      </details>}
      <details><summary>Lesão antiga sorteada (opcional)</summary>
        <p className="muted">Em branco, nunca acontece. Quando sai, o NPC ganha uma marca antiga, sem batalha inventada, com lado e lugar para você definir. É só descrição: o sistema não tem penalidade para ela. Quem reconstrói o próprio corpo não recebe. O valor experimental aprovado é 0,5.</p>
        <fieldset disabled={saving || blocked}>
          <label>Chance de lesão antiga, em % por NPC<input inputMode="decimal" maxLength={8} placeholder="0,5" value={injuryChance} onChange={e => { setInjuryChance(e.target.value); setStarter(null); }} /></label>
          {injuryKinds.map((name, kind) => <label key={name}>Peso de {name.toLowerCase()}<input inputMode="numeric" maxLength={7} value={injuryWeights[kind]}
            onChange={e => { setInjuryWeights(old => old.map((text, index) => index === kind ? e.target.value : text)); setStarter(null); }} /></label>)}
        </fieldset>
        <p className="muted">Os pesos dividem o evento que já saiu e começam nos valores experimentais aprovados, que somam 100. Mude como quiser; zero tira a condição.</p>
        {priorInjury && <p>Chance nominal por NPC: {injuryShares(priorInjury.percent, priorInjury.weights).map((share, kind) => `${injuryKinds[kind].toLowerCase()} ${share.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}%`).join(' · ')}. A efetiva aparece depois de preparar, porque depende do corpo e das lesões já digitadas de cada NPC.</p>}
      </details>
      <CyberRecipePanel models={cyberModels} form={cyberForm} problem={cyberProblem} disabled={saving || blocked} onChange={form => { setCyberForm(form); setStarter(null); }} />
      <AptitudePanel form={aptitudeForm} problem={aptitudeProblem} disabled={saving || blocked} onChange={form => { setAptitudeForm(form); setStarter(null); }} />
      <PurchasePanel markets={markets} form={purchaseForm} problem={purchaseProblem} disabled={saving || blocked} onChange={form => { setPurchaseForm(form); setStarter(null); }} />
      <NarrativePanel campaign={campaign} revision={result.campaignRevision} disabled={saving || blocked} form={narrativeText} problem={narrativeProblem} recipe={narrative ?? null}
        onChange={form => { setNarrativeText(form); setStarter(null); }} />
      <button type="button" disabled={!draftId || draftRevision < 1 || saving || blocked || invalidRelics || pureOrigin && (!selected.length || selected.some(row => !innateFor(row.slot).name.trim() || !innateFor(row.slot).concept.trim()))} onClick={() => void prepareStarter()}>Preparar fichas integrais{result.levelChoices ? '' : ` N${result.level}`}</button>
      {refused?.snapshot === history.current && <StarterCheckPanel path={`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(draftId)}`} selection={refused.selection} slots={selected.map(row => row.slot)} disabled={saving || blocked || outdated}
        onUnselect={slots => { change('unselect', slots); setSaveError(''); setSaveMessage(`Fora da seleção: ${slots.map(slot => slot + 1).join(', ')}. Eles continuam na prévia. Salve o rascunho e prepare de novo.`); }} />}
      {starter?.snapshot === history.current && <div>
        {starter.selection.legendaryEquipment && <p>Peça lendária, {starter.selection.legendaryEquipment.percent.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}% por NPC: {rareCount(starter.report.candidates.map(row => row.equipment?.legendary))}. Chance de sair ao menos uma vez neste lote: {atLeastOne(starter.selection.legendaryEquipment.percent, starter.report.candidates.length)}.</p>}
        {starter.selection.priorInjury && <p>Lesão antiga, {starter.selection.priorInjury.percent.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}% por NPC: {rareCount(starter.report.candidates.map(row => row.priorInjury))}. Chance de ao menos um NPC deste lote ficar com a marca: {injuryAtLeastOne(starter.report.candidates)}. Chance efetiva por NPC: {injuryEffectiveText(starter.report.candidates, starter.selection.priorInjury.percent)}.</p>}
        {starter.selection.voxPercent !== undefined && <p>Conhecimento inicial de Vox, {starter.selection.voxPercent.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}% por NPC: saiu em {starter.report.candidates.filter(row => row.vox).length} de {starter.report.candidates.length}.</p>}
        {starter.selection.cybernetics && <CyberTally outcomes={starter.report.candidates.map(row => row.cybernetics)} percent={starter.selection.cybernetics.percent} />}
        {starter.report.candidates.map(row => <article key={row.slot} aria-label={`Ficha integral ${row.slot + 1}`}>
          <h5>{row.name}</h5><p>{row.privateDescription}</p>
          {row.body && <p>{bodyText(row.body)}</p>}
          {row.level !== undefined && <p>Nível {row.level}, sorteado</p>}
          {row.genetics && <p>Potencial {row.genetics.potential} · Estoque verdadeiro {row.genetics.energyStock} · Orçamento de atributos {row.genetics.attributeBudget}</p>}
          <p>HP {row.hp} · Energy {row.energy} · {row.spent.talents} pontos de talentos</p>
          <InitialDeficits state={row.initialState} resolved={row.initialDeficits} />
          {row.initialState?.injuries && <ul aria-label={`Lesões iniciais da ficha ${row.slot + 1}`}>{row.initialState.injuries.map(injury => <li key={JSON.stringify([injury.region, injury.condition])}>Lesão inicial em {injuryText(injury)} · Fonte: {injury.source}</li>)}</ul>}
          {row.priorInjury && <p role="note">{priorInjuryText(row.priorInjury)}</p>}
          <NaturalGrantList grants={row.initialNaturals ?? []} names={attributes} />
          <ul>{row.talents.map(t => <li key={t.id}>{t.name}: {t.effect} ({t.version})</li>)}</ul>
          {row.talentPlan && <details><summary>{row.talentPlan.catalog ? 'Como os talentos foram escolhidos' : 'Chances dos talentos neste sorteio'}</summary>
            {row.talentPlan.catalog && <><p>{catalogText(row.talentPlan.catalog, (result.optimization?.quality ?? 0) > 0)}</p>
              <ul>{row.talentPlan.catalog.chosen.map(item => <li key={item.id}>{item.name}{item.basis === undefined ? '' : `: ${basisNames[item.basis]}`}</li>)}</ul></>}
            {row.talentPlan.depth !== undefined && <p>{depthText(row.talentPlan.depth)}</p>}
            {row.talentPlan.pairs?.length === 0 && <p>Sinergia medida: nenhum par de talentos muda de valor junto nesta ficha.</p>}
            {!!row.talentPlan.pairs?.length && <ul aria-label="Combinações de talentos">{row.talentPlan.pairs.map(pair => <li key={`${pair.first}-${pair.second}`}>{pairText(pair, row.talentPlan!.chances)}</li>)}</ul>}
            <ul>{[...row.talentPlan.chances].sort((a, b) => b.chance - a.chance).map(item => { const wanted = row.talentPlan!.preferences.find(preference => preference.id === item.id);
              return <li key={item.id}>{item.name}: {chanceText(item.chance)}{wanted && ` (${talentModes[wanted.mode].toLowerCase()}${wanted.factor ? `, ${wanted.factor} vezes` : ''}${row.talentPlan!.suggested?.includes(item.id) ? ', pela escolha inteligente' : ''})`}</li>; })}</ul>
            {unrecognized(row.talentPlan, available).length > 0 && <p role="status">O servidor não reconheceu o conteúdo de: {unrecognized(row.talentPlan, available).map(item => item.name).join(', ')}. Ficaram fora do sorteio.</p>}
            {!row.talentPlan.catalog && <p className="muted">Chance de cada talento entrar no pacote deste candidato, com a porcentagem arredondada. 0% quer dizer impossível: excluído, dependente de um excluído, fora do que este candidato pode ter ou sem espaço nos pontos. 100% quer dizer garantido.</p>}</details>}
          {row.immortality && <div><h6>Imortalidade histórica privada</h6><p>{row.immortality.acquisition.moment} · {row.immortality.acquisition.source} · Idade congelada: {row.immortality.acquisition.ageAtAcquisition}</p><p>Aquisição convencional; sacrifício memorial atestado. Sem execução de combate.</p></div>}
          {row.initialFirstEcho && <div><h6>Primeiro Eco histórico</h6><p>{row.initialFirstEcho.choice.moment} · {row.initialFirstEcho.choice.source}</p><p>Controle histórico preservado. Nenhum evento de combate.</p></div>}
          {row.avatarAcquisition && <div><h6>Aquisição de Avatar</h6><p>{row.avatarAcquisition.moment} · {row.avatarAcquisition.source}</p>
            <p>{row.initialRelic ? 'Sobrenatural · Cap 10' : 'Marcial · Cap 6'} · Sem Aspecto concedido.</p></div>}
          {row.initialProfane && <div><h6>Profano — Inata própria e Relíquia</h6>
            <p>Transformação: {row.initialProfane.choice.transformationSource}</p>
            <p>Inata privada: {row.initialProfane.choice.innate.name} · {row.initialProfane.choice.innate.concept}</p>
            <p>{row.initialProfane.choice.innate.description}</p><p>{row.initialProfane.choice.innate.limitations}</p>
            <p>{row.initialProfane.relicPlan.name} · Sobrenatural · Cap {row.initialProfane.relicPlan.cap}</p>
            <p>{row.initialProfane.choice.relic.personalizedForm} · Consentimento atestado: {row.initialProfane.choice.relic.source}</p>
            <p className="muted">Técnica desta Relíquia. {readingOf(row.initialProfane.choice.relic.relicId)}</p>
            <p>Sem manifestação executável, revelação ou Liberação automática.</p></div>}
          {row.initialRelic && <div><h6>Relíquia inicial existente</h6><p>{row.initialRelic.name} · Sobrenatural · Cap {row.avatarAcquisition || row.initialFirstEcho ? 10 : row.initialRelic.cap}</p>
            <p>{row.initialRelic.choice.personalizedForm} · Consentimento atestado: {row.initialRelic.choice.source}</p>
            <p className="muted">Técnica desta Relíquia. {readingOf(row.initialRelic.choice.relicId)}</p>
            <p>Sem revelação ou Liberação automática.</p></div>}
          {row.initialInnate && <div><h6>Inata narrativa privada</h6><p>{row.initialInnate.name} · {row.initialInnate.concept}</p>
            <p>{row.initialInnate.description}</p><p>{row.initialInnate.limitations}</p><p>Sem manifestação executável.</p></div>}
          {row.initialAcceptanceCapacities && <div><h6>Registro narrativo de Aceitação</h6>
            {row.initialAcceptanceCapacities.map(choice => <p key={choice.name}>{choice.name} · {choice.variableReference ? 'Referência variável' : `Custo de referência ${choice.fixedReferenceCost}`} · {choice.source}</p>)}
            <p>Sem autorização automática de execução.</p>
          </div>}
          {row.cybernetics && <CyberPlanView outcome={row.cybernetics} />}
          {row.aptitudes && <AptitudePlanView rows={row.aptitudes} names={masteries} />}
          {row.purchase && <PurchasePlanView plan={row.purchase} />}
          {row.vox && <div>
            <h6>Conhecimento inicial de Vox</h6>
            <p>{row.vox.learned.length}/{row.vox.learningSlots} slots de aprendizado. Nenhuma conjuração realizada.</p>
            {row.vox.assisted && <p>Proposta individual: {row.vox.assisted.eligible} elegíveis · máximo solicitado {row.vox.assisted.maximumNew} · {row.vox.assisted.intelligenceExcluded.length} excluídos por INT insuficiente.</p>}
            {row.vox.assisted?.initiallyPayable !== undefined && <p>Entre os elegíveis: {row.vox.assisted.initiallyPayable} com pagamento inicial comprovado · {row.vox.assisted.paymentBlocked} bloqueados · {row.vox.assisted.paymentUnknown} desconhecidos.</p>}
            {!!row.vox.assisted?.fits?.length && <ul aria-label="Função de cada Vox">{row.vox.assisted.fits.map(fit => <li key={fit.pin.id}>{row.vox!.learned.find(item => item.pin.id === fit.pin.id)?.name ?? fit.pin.id}: {fit.functions.map(kind => voxFunctions[kind]).join(', ')}{!fit.structured && ', lido do texto do catálogo'}</li>)}</ul>}
            {row.vox.learned.length === 0 && <p>Nenhum Vox aprendido nesta proposta.</p>}
            <ul>{row.vox.learned.map(v => <li key={v.pin.id}>{v.name} · Grau {v.grade} · INT mínima {v.learningIntelligence} · {v.hasActionAdapter || v.hasReactionAdapter ? 'Adaptador disponível; uso depende do contexto' : 'Execução não atestada'}
              {v.payment && <span> · {v.payment.status === 'payable' ? 'Pagamento inicial comprovado' : v.payment.status === 'blocked' ? 'Pagamento inicial bloqueado' : 'Pagamento inicial desconhecido'}
                {' · Custo '}{v.payment.cost ?? '—'}{' · Vazão '}{v.payment.limit ?? '—'}{' · Saldo '}{v.payment.balance ?? '—'}{v.payment.diagnostic && ` · ${v.payment.diagnostic}`}</span>}</li>)}</ul>
          </div>}
          {row.equipment && <div>
            <h6>Equipamento inicial</h6>
            {row.equipment.legendary && <p role="note">{legendaryText(row.equipment.legendary, item => modelName(item, models))}</p>}
            {row.equipment.occasional?.some(item => !item.fits) && <p role="note">Saiu no sorteio, mas passaria da carga confortável e ficou de fora: {row.equipment.occasional.filter(item => !item.fits).map(item => modelName(item, models)).join(', ')}.</p>}
            {row.equipment.items.length === 0 && <p>Nenhum equipamento proposto.</p>}
            {row.equipment.items.map((item, index) => <p key={JSON.stringify([index, item.modelId, item.version, item.placement])}>{item.name} · {item.quantity} un. · {equipmentPositions[item.placement]} · {pieceIntegrity(item)}</p>)}
            <p>Carga {row.equipment.weightKg} / {row.equipment.transportKg} kg · {row.equipment.weightKg > row.equipment.comfortableKg ? 'Acima da carga confortável' : 'Confortável'} · Mãos ocupadas {row.equipment.handsUsed}/2</p>
            <p>Preço de referência: {row.equipment.totalPrice ?? 'Indisponível'} (sem débito ou compra)</p>
            {starter.selection.assistedEquipment && <p className="actions">{[...new Set((starter.selection.equipment ?? []).filter(item => item.placement !== 0).map(item => item.placement))].sort((a, b) => a - b).map(placement => {
              const made = row.equipment!.items.find(item => item.placement === placement), lock: EquipmentLock = { slot: row.slot, placement, ...(made && { modelId: made.modelId, version: made.version }) };
              const held = samePiece(locks.find(item => lockKey(item) === lockKey(lock)), made);
              return <button key={placement} type="button" aria-pressed={held} disabled={saving || blocked} onClick={() => setLocks(old => [...old.filter(item => lockKey(item) !== lockKey(lock)), ...(held ? [] : [lock])])}>
                {held ? 'Destravar' : 'Travar'} {equipmentPositions[placement].toLowerCase()}{made ? '' : ' vazia'}</button>; })}</p>}
            {row.equipment.chances && <details><summary>Chances deste sorteio</summary>
              <ul>{row.equipment.chances.map(item => <li key={JSON.stringify([item.placement, item.modelId, item.version])}>{equipmentPositions[item.placement]}: {item.modelId ? modelName(item, models) : 'vazia'}, {chanceText(item.chance)}{(factor => factor ? ` (pesou ${factor} vezes, pela escolha inteligente)` : '')(row.equipment!.advice?.find(entry => entry.placement === item.placement && entry.modelId === item.modelId && entry.version === item.version)?.factor)}</li>)}</ul>
              <p className="muted">Chance de cada opção para este candidato, já contando maestria, mãos e carga. 0% quer dizer peso zero ou que a peça não cabe com o resto; carga confortável tem preferência.</p></details>}
          </div>}
        </article>)}
        <PreparedComparison key={`fichas ${starter.report.seal}`} sheets={starter.report.candidates} level={result.level} />
        <SheetExplanationPanel path={`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(draftId)}`} seal={starter.report.seal} selection={starter.selection}
          sheets={starter.report.candidates} skillNames={skillNames} masteryNames={conventionalMasteries} disabled={saving || blocked || outdated} />
        <ScenarioPanel key={starter.report.seal} path={`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(draftId)}`} seal={starter.report.seal} selection={starter.selection}
          candidates={starter.report.candidates} disabled={saving || blocked || outdated} />
        <StarterPowerPanel key={`power:${starter.report.seal}`} path={`/api/campaigns/${campaign}/generation/quick-drafts/${encodeURIComponent(draftId)}`} seal={starter.report.seal} selection={starter.selection}
          candidates={starter.report.candidates} disabled={saving || blocked || outdated} />
        <button type="button" disabled={saving || blocked} onClick={() => void confirmStarter()}>Confirmar NPCs privados na campanha</button>
      </div>}
    </section>}
    {saveMessage && <p role="status">{saveMessage} Alterações posteriores precisam ser salvas novamente.</p>}
    {saveError && <p role="alert" className="error">{saveError} Se a resposta se perdeu, tente novamente ou reabra pelo ID.</p>}
    <p role="status">{visible.length} visíveis de {rows.length} · {selected.length} selecionados · {rows.filter(row => row.favorite).length} favoritos · {rows.filter(row => row.discarded).length} descartados</p>
    <label>Filtrar candidatos<select value={filter} onChange={e => setFilter(e.target.value as ReviewFilter)}>
      <option value="active">Ativos</option><option value="favorites">Favoritos</option><option value="selected">Selecionados</option>
      <option value="discarded">Descartados</option><option value="all">Todos</option>
    </select></label>
    <button type="button" disabled={!activeVisible.length} onClick={() => change('select', activeVisible)}>Selecionar ativos visíveis</button>
    <button type="button" disabled={!selected.length} onClick={() => change('unselect', selected.map(row => row.slot))}>Limpar toda a seleção</button>
    {structuralLocked && <p role="status">Neste adaptador, rascunhos com planos autorais de Relíquia, Profano, Avatar ou Primeiro Eco salvos preservam a receita: edite a seleção e confirme os restantes no original. Para outra construção, gere nova prévia.</p>}
    <section className="panel" aria-label="Regeneração seletiva">
      <h3>Regeneração seletiva</h3>
      <p className="muted">Genética e valores naturais travados; atributos investidos podem ser destravados. Candidatos não selecionados permanecem idênticos. A regeneração cria uma nova prévia local, sem substituir o rascunho salvo. Nomes, descrições e seleção são mantidos. Os recursos dependentes são recalculados quando atributos ou perícias mudam. A mesma seed pode produzir os mesmos valores.</p>
      {result.masteryStatus !== 'conventional_only' && <p>Indisponível enquanto a política de maestrias estiver incompatível.</p>}
      <label>Seed de regeneração<input value={rerollSeed} onChange={e => setRerollSeed(e.target.value)} maxLength={20} inputMode="numeric" /></label>
      <label className="checkbox"><input type="checkbox" disabled={!canReroll(result, 'masteries')} checked={activeMasteries} onChange={e => setIncludeMasteries(e.target.checked)} />Regenerar maestrias</label>
      <label className="checkbox"><input type="checkbox" disabled={!canReroll(result, 'skills')} checked={activeSkills} onChange={e => setIncludeSkills(e.target.checked)} />Regenerar também perícias (destravar perícias)</label>
      {activeSkills && <details><summary>Travas individuais de perícias</summary>
        <fieldset><legend>Preservar pontos de perícias nos selecionados</legend>
          {Object.entries(skillNames).map(([id, name]) => <label key={id} className="checkbox"><input type="checkbox" checked={lockedSkills.includes(id)} onChange={e => setLockedSkills(previous => e.target.checked ? [...previous, id] : previous.filter(value => value !== id))} />Preservar perícia {name}</label>)}
        </fieldset>
      </details>}
      {activeMasteries && result.masteryStatus === 'conventional_only' && <details><summary>Travas individuais de maestrias</summary>
        <fieldset><legend>Preservar ranks de maestria nos selecionados</legend>
          {Object.entries(conventionalMasteries).map(([id, name]) => <label key={id} className="checkbox"><input type="checkbox" checked={lockedMasteries.includes(id)} onChange={e => setLockedMasteries(previous => e.target.checked ? [...previous, id] : previous.filter(value => value !== id))} />Preservar maestria {name}</label>)}
        </fieldset>
      </details>}
      <p className="muted">Travas de perícias e maestrias preservam os valores individuais, inclusive zero. Uma nova regeneração da categoria substitui suas travas anteriores nos selecionados.</p>
      <label className="checkbox"><input type="checkbox" disabled={!canReroll(result, 'attributes')} checked={activeAttributes} onChange={e => setIncludeAttributes(e.target.checked)} />Regenerar também atributos investidos (destravar atributos)</label>
      {activeAttributes && <fieldset>
        <legend>Preservar investimentos por atributo nos selecionados</legend>
        <p className="muted">Cada candidato conserva seus próprios valores atuais nas opções marcadas. As escolhas substituem as travas de atributo da regeneração anterior apenas nos selecionados; as travas aplicadas ficam na receita salva.</p>
        {attributes.map((name, kind) => <label key={kind} className="checkbox"><input type="checkbox" checked={lockedKinds.includes(kind)} onChange={e => setLockedKinds(previous => e.target.checked ? [...previous, kind] : previous.filter(value => value !== kind))} />Preservar investimento de {name}</label>)}
      </fieldset>}
      {still.length > 0 && <p className="muted">O sorteio de {still.join(' e de ')} requer variabilidade maior que zero. Transferências manuais continuam disponíveis.</p>}
      <button type="button" disabled={structuralLocked || !selected.length || result.masteryStatus !== 'conventional_only' || (!activeMasteries && !activeSkills && !activeAttributes)} onClick={() => void regenerate()}>Regenerar selecionados em nova prévia</button>
      <details><summary>Alternativa assistida de desbloqueio</summary>
        <p className="muted">Teste a retirada de uma única trava ativa para os selecionados, sem modificar a revisão atual. As demais travas continuam obrigatórias. Não prova que o desbloqueio seja necessário ou ótimo.</p>
        <label>Trava a testar<select value={releaseOptions.includes(release) ? release : ''} onChange={e => { setRelease(e.target.value); setAssisted(null); }}>
          <option value="">Escolha uma trava</option>
          {releaseOptions.map(option => <option key={option} value={option}>{assistedPropertyLabel(option)}</option>)}
        </select></label>
        <button type="button" disabled={structuralLocked || !selected.length || !releaseOptions.includes(release) || result.masteryStatus !== 'conventional_only'} onClick={() => void previewAssisted()}>Avaliar alternativa sem aplicar</button>
        {proposal && <section aria-label="Proposta assistida pendente">
          <p role="status">Alternativa avaliada. A revisão original ainda não mudou.</p>
          <p>Trava a remover: <strong>{assistedPropertyLabel(release)}</strong> nos {selected.length} selecionados.</p>
          {proposal.changes.length === 0 ? <p>Nenhuma diferença numérica encontrada com esta seed. Aceitar ainda altera a receita e remove a trava.</p> : <>
            {!proposal.changes.some(change => change.property === release) && <p>A propriedade desbloqueada não mudou numericamente nesta tentativa.</p>}
            <div className="table-review" tabIndex={0} role="region" aria-label="Diferenças da alternativa"><table><caption>Diferenças numéricas da alternativa</caption>
              <thead><tr><th scope="col">Candidato</th><th scope="col">Propriedade</th><th scope="col">Antes</th><th scope="col">Depois</th></tr></thead>
              <tbody>{proposal.changes.map(change => <tr key={`${change.slot}:${change.property}`}><th scope="row">{change.slot + 1}</th><td>{assistedPropertyLabel(change.property)}</td><td>{number(change.before)}</td><td>{number(change.after)}</td></tr>)}</tbody>
            </table></div>
          </>}
          <div className="actions"><button type="button" onClick={acceptAssisted}>Aceitar desbloqueio e alternativa</button>
            <button type="button" onClick={() => setAssisted(null)}>Descartar alternativa</button></div>
        </section>}
      </details>
      <GenerationAlternatives rows={rows} slot={alternativeSlot} count={alternativeCount} proposal={alternativeProposal} label={assistedPropertyLabel}
        disabled={structuralLocked || result.masteryStatus !== 'conventional_only' || (!activeMasteries && !activeSkills && !activeAttributes)}
        onSlot={setAlternativeSlot} onCount={setAlternativeCount} onCompare={() => void previewAlternatives()} onChoose={chooseAlternative} onDiscard={() => setAlternatives(null)} />
      {(result.seedOverrides ?? []).map(item => <p key={item.slot} className="muted">Candidato {item.slot + 1} · seed de perícias {item.skillsSeed ?? result.seed} · seed de maestrias {item.masteriesSeed ?? result.seed}{item.attributesSeed != null && ` · seed de atributos ${item.attributesSeed}`}</p>)}
      {(result.seedOverrides ?? []).filter(item => item.attributePins?.length || item.skillPins?.length || item.masteryPins?.length).map(item => <p key={item.slot} className="muted">Travas aplicadas ao candidato {item.slot + 1}: {[...(item.attributePins ?? []).map(pin => `${attributes[pin.kind]} (${pin.invested})`), ...(item.skillPins ?? []).map(pin => `${skillNames[pin.id] ?? pin.id} (${pin.points})`), ...(item.masteryPins ?? []).map(pin => `${conventionalMasteries[pin.id] ?? pin.id} (rank ${pin.rank})`)].join(', ')}</p>)}
    </section>
    <section className="panel" aria-label="Edição manual de investimentos">
      <details><summary>Transferência manual de pontos</summary>
        <p className="muted">Transfira pontos entre duas propriedades de um único candidato ativo. A categoria editada fica integralmente fixada na nova receita; esta edição explícita substitui as travas anteriores dessa categoria, sem mudar as outras. As travas do formulário de regeneração continuam sendo escolhas para futuras regenerações.</p>
        <label>Candidato para edição manual<select value={transferSlot} onChange={e => { setTransferSlot(e.target.value); setTransferFrom(''); setTransferTo(''); }}>
          <option value="">Escolha um candidato</option>{rows.filter(row => !row.discarded).map(row => <option key={row.slot} value={row.slot}>Candidato {row.slot+1}</option>)}
        </select></label>
        <label>Categoria da transferência<select value={transferCategory} onChange={e => { setTransferCategory(e.target.value as TransferCategory); setTransferFrom(''); setTransferTo(''); }}>
          <option value="skill">Perícias</option><option value="attribute">Atributos investidos</option><option value="mastery" disabled={result.masteryStatus !== 'conventional_only'}>Maestrias</option>
        </select></label>
        <label>Retirar pontos de<select value={transferFrom} onChange={e => setTransferFrom(e.target.value)}><option value="">Origem</option>
          {transferOptions.map(v => <option key={v.id} value={v.id}>{assistedPropertyLabel(`${transferCategory}:${v.id}`)} ({v.points})</option>)}
        </select></label>
        <label>Transferir pontos para<select value={transferTo} onChange={e => setTransferTo(e.target.value)}><option value="">Destino</option>
          {transferOptions.map(v => <option key={v.id} value={v.id}>{assistedPropertyLabel(`${transferCategory}:${v.id}`)} ({v.points})</option>)}
        </select></label>
        <label>Pontos a transferir<input inputMode="numeric" value={transferAmount} onChange={e => setTransferAmount(e.target.value)} /></label>
        {transferPlan && <p>Resultado solicitado: {assistedPropertyLabel(`${transferCategory}:${transferFrom}`)} {transferPlan.values.find(v => v.id === transferFrom)?.points} · {assistedPropertyLabel(`${transferCategory}:${transferTo}`)} {transferPlan.values.find(v => v.id === transferTo)?.points}. Orçamento preservado.</p>}
        <button type="button" disabled={structuralLocked || !transferPlan} onClick={() => void applyTransfer()}>Aplicar transferência em nova prévia</button>
        {transferConflict && result.limits && <section aria-label="Conflito da transferência com os limites">
          <h4>Limites que recusam esta transferência</h4>
          {transferConflict.row.status === 1 ? <ul>{transferConflict.row.conflicts.flatMap(conflict => pinConflictText(conflict, result.limits!, result, transferConflict.seed, limitName)).map(text => <li key={text}>{text}</li>)}</ul>
            : <p>Não dá para dizer qual limite conflita com os valores do candidato {transferConflict.row.slot + 1}.</p>}
          <p className="muted">Nenhum valor, trava ou limite foi alterado. A escolha do que mudar é sua.</p>
        </section>}
      </details>
      <SimilarPanel preview={result} rows={rows} disabled={blocked || saving} onForm={onSimilar} />
      <details><summary>Editar todos os valores de um NPC</summary>
        <p className="muted">Digite os valores que quiser, em qualquer categoria, e aplique de uma vez. Cada categoria precisa fechar o orçamento dela. O que você mudar fica marcado como manual; o resto da categoria, como preservado. Atributo natural extraordinário tem o próprio formulário, com fonte.</p>
        <label>NPC para editar<select value={editSlot} onChange={e => setEditSlot(e.target.value)}><option value="">Escolha um candidato</option>{rows.filter(row => !row.discarded).map(row => <option key={row.slot} value={row.slot}>Candidato {row.slot+1}</option>)}</select></label>
        {editSlot !== '' && rows.some(row => row.slot === Number(editSlot) && !row.discarded) && <ManualEditor key={`${editSlot}:${JSON.stringify(result.candidates.find(row => row.slot === Number(editSlot)))}`} preview={result} rows={rows} slot={Number(editSlot)}
          label={assistedPropertyLabel} disabled={structuralLocked} onApply={plan => void applyEdit(plan)} />}
      </details>
    </section>
    <section className="panel" aria-label="Comparação de selecionados">
      <h3>Comparação e estatísticas dos selecionados</h3>
      <p className="muted">A seleção inclui candidatos ocultos pelo filtro. Métricas isoladas não representam Índice de Poder ou força global.</p>
      <GenerationComparison preview={result} selected={selected} label={comparisonLabel} />
      <label>Métrica<select value={metric} onChange={e => setMetric(e.target.value as QuickMetric)}><MetricOptions /></select></label>
      <fieldset><legend>Selecionar por esta métrica</legend>
        <p className="muted">Troca a seleção atual pelos primeiros entre todos os ativos, inclusive os ocultos pelo filtro. Os outros continuam na lista, e dá para desfazer.</p>
        <label>Ordem<select value={topOrder} onChange={e => setTopOrder(e.target.value as MetricOrder)}><option value="highest">Maiores valores</option><option value="lowest">Menores valores</option></select></label>
        <label>Quantos selecionar<input inputMode="numeric" value={topCount} onChange={e => setTopCount(e.target.value)} maxLength={3} /></label>
        <button type="button" disabled={!top} onClick={selectTop}>Selecionar por métrica</button>
      </fieldset>
      <p>{comparison.measured.length}/{comparison.total} selecionados com {label} disponível.</p>
      {comparison.summary ? <>
        <p>Mínimo {number(comparison.summary.min)} · Média {number(comparison.summary.mean)} · Mediana {number(comparison.summary.median)} · Máximo {number(comparison.summary.max)}</p>
        <div className="table-review" tabIndex={0} role="region" aria-label="Comparação por métrica"><table><caption>{label} — ordem decrescente</caption><thead><tr><th scope="col">Candidato</th><th scope="col">Valor</th></tr></thead>
          <tbody>{comparison.measured.map(row => <tr key={row.slot}><th scope="row">Candidato {row.slot + 1}</th><td>{number(row.value)}</td></tr>)}
          {comparison.missing.map(slot => <tr key={slot}><th scope="row">Candidato {slot + 1}</th><td>Indisponível</td></tr>)}</tbody></table></div>
      </> : <p>Nenhuma medição disponível na seleção.</p>}
      <p className="muted">Exportações locais privadas, não importáveis como fichas. CSV contém o resumo numérico; JSON contém as projeções parciais selecionadas, metadados da receita e identidade manual opcional. CSV não inclui textos manuais.</p>
      <div className="actions">
        <button type="button" disabled={!selected.length} onClick={() => download('csv')}>Exportar seleção CSV</button>
        <button type="button" disabled={!selected.length} onClick={() => download('json')}>Exportar seleção JSON</button>
      </div>
    </section>
    <GenerationStatisticsPanel result={result} selected={selected} active={active} />
    <section className="panel" aria-label="Probabilidades da população">
      <h3>Pedida, efetiva e observada</h3>
      {odds?.result === result ? <GenerationOddsTable odds={odds.value} preview={result} skillNames={skillNames} sample={<SampleOddsPanel campaign={campaign} revision={revision} request={odds.request} skillNames={skillNames} />} />
        : <button type="button" disabled={saving || blocked} onClick={() => void compareOdds()}>Comparar probabilidades</button>}
    </section>
    <section className="panel" aria-label="Poder por área">
      <PowerReadingPanel campaign={campaign} preview={result} recipe={() => ({ ...recipe(), seedOverrides: result.seedOverrides })} attributes={attributes} disabled={saving || blocked || outdated} />
    </section>
    <section className="panel" aria-label="Como cada valor foi definido">
      <h3>Como cada valor foi definido</h3>
      {explanation?.result === result ? <GenerationExplanation value={explanation.value} label={comparisonLabel} />
        : <button type="button" disabled={saving || blocked} onClick={() => void explainValues()}>Explicar os valores</button>}
    </section>
    {!visible.length && <p>Nenhum candidato corresponde ao filtro.</p>}
      <div className="cards" data-jump="candidates" role="group" aria-label="Candidatos da prévia">{visible.map(row => { const candidate = result.candidates.find(c => c.slot === row.slot)!; return <article className="panel" key={candidate.slot} aria-label={`Candidato ${candidate.slot + 1}`}>
        <h3>Candidato {candidate.slot + 1}{row.identity?.name.trim() && ` — ${row.identity.name.trim()}`}{row.discarded ? ' · Descartado' : ''}</h3>
        {[...(result.immortalPlans ?? []).map(p => p.choice.slot), ...(result.firstEchoPlans ?? []).map(p => p.choice.acquisition.slot), ...(result.avatarPlans ?? []).map(p => p.choice.acquisition.slot), ...(result.profanePlans ?? []).map(p => p.choice.slot), ...(result.relicPlans ?? []).map(p => p.choice.slot)].includes(row.slot)
          && <p>Origem excepcional, escolhida pelo mestre:</p>}
        {result.immortalPlans?.filter(plan => plan.choice.slot === row.slot).map(plan => <p key={plan.choice.slot}>Imortal: Sobrenatural · Cap 6 · Idade congelada: {plan.choice.ageAtAcquisition}</p>)}
        {result.firstEchoPlans?.filter(plan => plan.choice.acquisition.slot === row.slot).map(plan => <p key={plan.choice.acquisition.slot}>Primeiro Eco: {plan.relicPlan || result.originPreset === 'pure-demon' || result.originPreset === 'pure-goddess' ? 'Sobrenatural · Cap 10' : 'Marcial · Cap 6'} · {plan.choice.acquisition.moment}</p>)}
        {result.avatarPlans?.filter(plan => plan.choice.acquisition.slot === row.slot).map(plan => <p key={plan.choice.acquisition.slot}>Avatar: {plan.relicPlan ? `Sobrenatural · Cap 10 · ${plan.relicPlan.name}` : 'Marcial · Cap 6'} · {plan.choice.acquisition.moment}</p>)}
        {result.profanePlans?.filter(plan => plan.choice.slot === row.slot).map(plan => <p key={plan.choice.slot}>Profano: {plan.choice.innate.name} · {plan.relicPlan.name} · Sobrenatural · Cap 6</p>)}
        {result.relicPlans?.find(plan => plan.choice.slot === row.slot) && <p>Relíquia planejada: {result.relicPlans.find(plan => plan.choice.slot === row.slot)?.name} · Sobrenatural · Cap 6</p>}
        {result.relicFailures?.filter(failure => failure.slot === row.slot).map(failure => <p role="status" key={failure.slot}>Histórico inválido para confirmação: {readinessLabels[failure.error] ?? failure.error}</p>)}
        {candidate.budget && <p>Nível {candidate.level} (sorteado) · Orçamento: {candidate.budget.attributes} atributos, {candidate.budget.skills} perícias, {candidate.budget.masteries} maestrias, {candidate.budget.talents} talentos (derivado)</p>}
        {candidate.genetics && <p>Potencial {candidate.genetics.potential} ({result.genetics?.potentialChoices ? 'automática' : 'manual'}) · Estoque verdadeiro {candidate.genetics.energyStock} ({result.genetics?.stockRange ? 'automática' : 'manual'}) · Orçamento de atributos {candidate.genetics.attributeBudget} (derivada)</p>}
        {candidate.secondary && result.limits?.secondary && <p role="note">{secondaryOutcomeText(candidate.secondary, result.limits.secondary, skillNames, conventionalMasteries)}</p>}
        {candidate.racial && <p role="note">Natureza sobrenatural. {racialText(candidate.racial).join(' ')}</p>}
        {candidate.extreme && <p role="note">{extremeText(candidate.extreme, attributes)}</p>}
        {candidate.optimization && <details><summary>O que a escolha inteligente mudou</summary>
          <div className="table-review generation-comparison" tabIndex={0} role="region" aria-label={`Escolha inteligente do candidato ${candidate.slot + 1}`}><table>
            <thead><tr><th scope="col">Medida</th><th scope="col">Sorteio</th><th scope="col">Ficha final</th><th scope="col">Oponente espelho</th></tr></thead>
            <tbody>{candidate.optimization.effects.map(effect => {
              const shown = effectRow(effect);
              return <tr key={effect.measure}><th scope="row">{shown.name}</th><td>{shown.before}</td><td>{shown.after}</td><td>{shown.mirror}</td></tr>;
            })}</tbody></table></div>
          <p className="muted">Ataque medido com {attributes[candidate.optimization.attribute]}{candidate.optimization.mastery ? ` e ${conventionalMasteries[candidate.optimization.mastery]}` : ', sem maestria'}, sem equipamento. {outcomeText(candidate.optimization)} São comparações desta ficha com ela mesma, não uma nota nem Índice de Poder.</p>
        </details>}
        <div className="actions">
          <button type="button" disabled={row.discarded} aria-pressed={row.favorite} aria-label={`${row.favorite ? 'Remover favorito' : 'Favoritar'} candidato ${row.slot + 1}`} onClick={() => change(row.favorite ? 'unfavorite' : 'favorite', [row.slot])}>{row.favorite ? 'Remover favorito' : 'Favoritar'}</button>
          <label className="checkbox"><input type="checkbox" disabled={row.discarded} checked={row.selected} onChange={e => change(e.target.checked ? 'select' : 'unselect', [row.slot])} />Selecionar candidato {row.slot + 1} para revisão</label>
          <button type="button" onClick={() => change(row.discarded ? 'restore' : 'discard', [row.slot])}>{row.discarded ? 'Restaurar' : 'Descartar'}</button>
        </div>
        <details><summary>Identidade descritiva manual</summary>
          <label>Nome provisório do candidato {row.slot + 1}<input maxLength={120} disabled={row.discarded} value={row.identity?.name ?? ''} onChange={e => changeIdentity(row.slot, 'name', e.target.value)} /></label>
          <label>Descrição provisória do candidato {row.slot + 1}<textarea maxLength={1000} disabled={row.discarded} value={row.identity?.description ?? ''} onChange={e => changeIdentity(row.slot, 'description', e.target.value)} /></label>
          <p className="muted">Preenchimento opcional pelo mestre, sem efeito mecânico. Preservado nesta revisão e no JSON selecionado; não cria história canônica. Nomes repetidos são permitidos.</p>
        </details>
        <details><summary>Estado inicial (opcional)</summary>
          <label>Preset do candidato {row.slot + 1}<select disabled={row.discarded} value={statePresetOf(row.initial)} onChange={e => e.target.value !== 'custom' && changeInitial(row.slot, presetInitial(e.target.value as StatePreset))}>
            {(Object.keys(statePresets) as StatePreset[]).map(id => <option key={id} value={id}>{statePresets[id].label}: HP {statePresets[id].hp}%, Energy {statePresets[id].energy}%</option>)}
            <option value="custom">Personalizado</option>
          </select></label>
          {([['hp', 'hpSource', 'HP', 'hpPercent'], ['energy', 'energySource', 'Energy', 'energyPercent']] as const).map(([amount, source, name, share]) => <div key={amount}>
            <label>{name} que resta, em %, do candidato {row.slot + 1}<input inputMode="decimal" maxLength={6} disabled={row.discarded} value={row.initial?.[share] ?? ''} onChange={e => changeInitial(row.slot, { [share]: e.target.value })} /></label>
            <label>Déficit de {name} do candidato {row.slot + 1}<input inputMode="decimal" maxLength={15} disabled={row.discarded} value={row.initial?.[amount] ?? ''} onChange={e => changeInitial(row.slot, { [amount]: e.target.value })} /></label>
            <label>Fonte do déficit de {name} do candidato {row.slot + 1}<input maxLength={300} disabled={row.discarded} value={row.initial?.[source] ?? emptyInitial[source]} onChange={e => changeInitial(row.slot, { [source]: e.target.value })} /></label>
          </div>)}
          <InitialInjuryFields slot={row.slot} injuries={row.initial?.injuries ?? []} disabled={row.discarded} onChange={injuries => changeInitial(row.slot, { injuries })} />
          <p className="muted">Vazio começa no máximo. Em cada recurso, use a porcentagem que resta ou o déficit em número, não os dois. Os presets são experimentais, só mudam HP e Energy e não aplicam condição de combate. A conta usa o máximo da ficha integral, que pode ser maior que o desta prévia, e a Energy que o personagem acessa, não o estoque. Não registra combate, descanso nem recuperação. O HP precisa ficar acima de zero.</p>
        </details>
        {!result.levelChoices && <GenerationNaturalGrants preview={result} slot={row.slot} names={attributes}
          disabled={row.discarded || saving || blocked} onApply={plan => void applyNatural(plan)} />}
        <div className="table-review" tabIndex={0} role="region" aria-label={`Tabela de atributos do candidato ${candidate.slot + 1}`}><table><caption>Atributos</caption><thead><tr><th scope="col">Atributo</th><th scope="col">Natural</th><th scope="col">Custo</th><th scope="col">Invest.</th><th scope="col">Origem do invest.</th><th scope="col">Base</th><th scope="col">MOD</th></tr></thead>
          <tbody>{candidate.attributes.map(a => <tr key={a.kind}><th scope="row">{attributes[a.kind] ?? a.kind}</th><td>{a.natural}{(result.initialNaturals ?? []).some(grant => grant.slot === row.slot && grant.kind === a.kind) && ' (extraordinário)'}</td><td>{a.cost}</td><td>{a.invested}</td><td>{valueOrigin(result, row.slot, 'attribute', String(a.kind))}</td><td>{a.base}</td><td>{a.modifier}</td></tr>)}</tbody></table></div>
        <details><summary>De onde vem cada valor</summary><ul>
          <li><strong>Automática:</strong> o gerador escolheu, seguindo a receita e as prioridades.</li>
          <li><strong>Manual:</strong> o mestre informou ou transferiu pontos.</li>
          <li><strong>Preservada:</strong> veio da versão anterior por uma trava ou porque a transferência não a tocou.</li>
          <li><strong>Derivada:</strong> Base, MOD, orçamento e recursos, calculados a partir dos outros.</li>
          <li><strong>Excepcional:</strong> condições históricas como Avatar, Primeiro Eco, Profano, Imortalidade e Relíquia inicial, e atributo natural extraordinário, sempre escolhidos pelo mestre.</li>
        </ul><p className="muted">Natural e custo seguem a origem racial, o Potencial e a condição excepcional escolhidos. Rascunhos antigos não guardavam a origem de valores fixados; eles aparecem como não registrada.</p></details>
        <p><strong>Recursos preliminares (derivados):</strong> HP {candidate.provisionalResources.currentHp}/{candidate.provisionalResources.hpMaximum} · Energy {candidate.provisionalResources.currentEnergy}/{candidate.provisionalResources.reserve}</p>
        <details><summary>Detalhes dos recursos</summary><p>Parcela protegida: {candidate.provisionalResources.protected} · Vazão: {candidate.provisionalResources.limit} · Controle: {candidate.provisionalResources.control * 100}% · Pool passivo: {candidate.provisionalResources.passivePool}</p><p className="muted">Sem talentos, equipamento ou capacidades; não representa a ficha definitiva.</p></details>
        {candidate.masteries !== null && <details><summary>Maestrias ({candidate.masteries.reduce((sum, m) => sum + m.purchasedPoints, 0)} pontos)</summary><ul>{candidate.masteries.map(m => <li key={m.id}>{m.name}: rank {m.rank}{m.rank > m.purchasedPoints && `, ${m.rank - m.purchasedPoints} de treino anterior`} · XP {m.experience} · {valueOrigin(result, row.slot, 'mastery', m.id)}</li>)}</ul></details>}
        <details><summary>Perícias ({candidate.skills.reduce((sum, s) => sum + s.points, 0)} pontos)</summary><ul>{candidate.skills.map(s => <li key={s.id}>{skillNames[s.id] ?? s.id}: {s.points} · {valueOrigin(result, row.slot, 'skill', s.id)}</li>)}</ul></details>
      </article>; })}</div>
    </fieldset>
  </section>;
}
