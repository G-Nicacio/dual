import { racialAbilities, racialNatureOf } from './racialAbilities.ts';
import { useRef, useState, type FormEvent } from 'react';
import { api } from './api';
import { Confirmation } from './components';
import type { AcceptanceCapacity, Character, Command, Mesa, RacialIdentity, Sheet } from './mesa';
import { ResourceEditor } from './ResourceEditor';
import { ResurgencePeakPanel } from './ResurgencePeakPanel';
import { MasteryLearning } from './MasteryLearning';
import { RebalancePanel } from './RebalancePanel';
import { attributeText, masteryProgress, SheetBudgetTable, SheetResources, skillText } from './SheetSummary';
import { InitialNaturalOrigin } from './InitialNaturalOrigin';

const attributes = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const skillNames = ['Atletismo', 'Acrobacia', 'Furtividade', 'Prestidigitação', 'Reflexos', 'Instinto', 'Percepção', 'Investigação', 'Intuição', 'Medicina', 'Conhecimento', 'Manipulação', 'Persuasão', 'Enganação', 'Intimidação', 'Atuação'];
const masteryIds = ['short-blades', 'long-blades', 'polearms', 'blunt', 'flexible', 'bows', 'crossbows', 'firearms', 'shields', 'martial-arts', 'vox'];
const masteryNames = ['Lâminas curtas', 'Lâminas longas', 'Haste', 'Contundentes', 'Flexíveis', 'Arcos', 'Bestas', 'Armas de fogo', 'Escudos', 'Artes Marciais', 'Vox'];
const val = (d: FormData, k: string) => String(d.get(k) ?? '');
const num = (d: FormData, k: string) => Number(val(d, k));
const optional = (d: FormData, k: string) => val(d, k) === '' ? null : num(d, k);
const racialOrigins = ['Humana', 'Híbrida', 'Demônio puro', 'Deusa pura', 'Profano'];
const racialNatures = ['Humana', 'Demoníaca', 'Divina'];
const hybridStages = ['Desconhecimento', 'Conflito', 'Coexistência', 'Aceitação', 'Assimilação'];
// Na ordem de SurvivalCategory.
const survivalCategories = ['Jogador (sobrevive)', 'Boss (sobrevive)', 'NPC importante (sobrevive)', 'Vontade extraordinária, concedida pelo mestre (sobrevive)', 'Miniboss (morre)', 'NPC ou inimigo comum (morre)'];
const disclosureFields = [
  ['realRace', 'Raça real', 1], ['nature', 'Natureza (registro textual)', 2], ['threat', 'Nível de Ameaça', 4],
  ['avatar', 'Condição de Avatar', 8], ['avatarAspect', 'Aspecto de Avatar', 16], ['potential', 'Potencial', 32],
  ['energyStock', 'Estoque de Energy', 64], ['innate', 'Técnica inata', 128], ['relic', 'Acesso por Relíquia', 256],
  ['otherSupernatural', 'Outro acesso sobrenatural', 512], ['firstEcho', 'Primeiro Eco', 1024],
  ['racialOrigin', 'Origem racial tipada', 2048], ['racialNature', 'Natureza energética tipada', 4096],
  ['hybridStage', 'Estágio de hibridização', 8192],
] as const;
function DisclosedFields({ fields }: { fields: Sheet['disclosed'] }) {
  if (!fields || Object.keys(fields).length === 0) return <p>Nenhum campo reservado revelado.</p>;
  return <dl>{disclosureFields.filter(([key]) => Object.hasOwn(fields, key)).map(([key, label]) => {
    const value = fields[key];
    const formatted = value == null || value === '' ? 'Não informado' : typeof value === 'boolean' ? value ? 'Sim' : 'Não'
      : typeof value === 'number' && key === 'racialOrigin' ? racialOrigins[value] ?? 'Não informado'
      : typeof value === 'number' && key === 'racialNature' ? racialNatures[value] ?? 'Não informado'
      : typeof value === 'number' && key === 'hybridStage' ? hybridStages[value] ?? 'Não informado' : String(value);
    return <div key={key}><dt>{label}</dt><dd>{formatted}</dd></div>;
  })}</dl>;
}
function RacialIdentitySummary({ identity }: { identity: RacialIdentity }) {
  return <dl><dt>Origem racial</dt><dd>{identity.origin == null ? 'Desconhecida' : racialOrigins[identity.origin]}</dd>
    <dt>Natureza energética</dt><dd>{identity.nature == null ? 'Desconhecida' : racialNatures[identity.nature]}</dd>
    <dt>Estágio de hibridização</dt><dd>{identity.stage == null ? 'Não registrado' : hybridStages[identity.stage]}</dd>
    <dt>Fonte da identidade</dt><dd className="multiline">{identity.source}</dd></dl>;
}
// Limites de apresentação do ADR 0014; a autorização e validação continuam no servidor.
function ascensionLimit(identity?: RacialIdentity | null): number | null {
  if (identity?.origin !== 1) return null;
  return identity.stage === 1 ? 3 : identity.stage === 2 ? 6 : identity.stage === 3 ? 10 : null;
}
function AscensionBudgetSummary({ data }: { data: NonNullable<Sheet['private']> }) {
  const limit = ascensionLimit(data.racialIdentity);
  const spent = data.ascensionUsage?.spentRounds;
  if (data.racialIdentity?.origin === 1 && data.racialIdentity.stage === 4) return <><p>Assimilação: sem limite de rodadas. Forma permanente.</p>{data.assimilationHistory && <dl><dt>Rodadas gastas antes da Assimilação</dt><dd>{data.assimilationHistory.previousUsage?.spentRounds ?? 'Não registrado'}</dd></dl>}</>;
  if (limit == null) return <p>{data.racialIdentity?.origin === 1 && data.racialIdentity.stage === 0 ? 'Desconhecimento: arbitrado pelo mestre.' : 'Orçamento convencional não aplicável ou não confirmado.'}</p>;
  return <dl><dt>Limite de rodadas</dt><dd>{limit}</dd><dt>Rodadas gastas</dt><dd>{spent ?? 'Não registrado'}</dd><dt>Rodadas restantes</dt><dd>{spent == null ? 'Desconhecidas' : limit - spent}</dd></dl>;
}
function AcceptanceSummary({ choices }: { choices: AcceptanceCapacity[] | null | undefined }) {
  if (choices == null) return <p>Escolhas da Aceitação não registradas.</p>;
  if (choices.length === 0) return <p>Nenhuma capacidade escolhida (decisão confirmada).</p>;
  return <ul>{choices.map(c => <li key={c.name}>{c.name} · {c.variableReference ? 'Referência variável, até 500 por utilização' : `Referência ${c.fixedReferenceCost}`} · {c.source}</li>)}</ul>;
}
function acceptanceChoices(d: FormData): AcceptanceCapacity[] {
  return [1, 2].filter(i => val(d, `capacity-${i}`).trim() !== '' || val(d, `capacity-source-${i}`).trim() !== '' || val(d, `capacity-reference-${i}`) !== '' || d.has(`capacity-variable-${i}`)).map(i => ({
    name: val(d, `capacity-${i}`).trim(), source: val(d, `capacity-source-${i}`).trim(),
    variableReference: d.has(`capacity-variable-${i}`),
    fixedReferenceCost: optional(d, `capacity-reference-${i}`),
  }));
}
export function SheetEditor({ mesa, character, busy, command }: { mesa: Mesa; character: Character; busy: boolean;
  command: (input: Command, revision?: number) => Promise<boolean> }) {
  const sheet = character.sheet; const gm = mesa.isGameMaster;
  const masteryAvailable = sheet ? Math.max(0, sheet.budget.masteries - sheet.spent.masteries) : 0;
  const masteryLegacyExcess = sheet ? Math.max(0, sheet.spent.masteries - sheet.budget.masteries) : 0;
  const masteryCosts = mesa.masteryRankCosts;
  const masteryCostPolicyUnit = masteryCosts?.length === 6
    && masteryCosts[0] === 0 && masteryCosts.slice(1).every(cost => cost === 1);
  const available = mesa.masteryCatalog ?? masteryIds.map((id, i) => ({ id, name: masteryNames[i] }));
  const originalMastery = gm ? sheet?.vox?.original?.masteryId : undefined;
  const groups = [...available.map(m => m.id), ...(originalMastery ? [originalMastery] : [])]; const groupNames = [...available.map(m => m.name), ...(originalMastery ? ['Vox 0 (reservado)'] : [])];
  const [error, setError] = useState(''); const [previewing, setPreviewing] = useState(false);
  const [preview, setPreview] = useState<{ input: Command; revision: number; sheet: Sheet } | null>(null);
  const focus = useRef<HTMLButtonElement | null>(null);
  async function prepare(change: Record<string, unknown>) {
    setError(''); setPreviewing(true); const revision = gm ? mesa.revision! : character.revision;
    const input = { action: 14, targetId: character.id, sheetChange: change };
    try { setPreview({ input, revision, sheet: await api<Sheet>(`/api/campaigns/${mesa.id}/sheet-preview`, { ...input, commandId: crypto.randomUUID(), expectedRevision: revision }) }); }
    catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível validar a ficha.'); }
    finally { setPreviewing(false); }
  }
  function submit(event: FormEvent<HTMLFormElement>, build: (d: FormData) => Record<string, unknown>) {
    event.preventDefault(); focus.current = event.currentTarget.querySelector('button[type="submit"],button:not([type])');
    void prepare(build(new FormData(event.currentTarget)));
  }
  const disabled = busy || previewing;
  const voxDefinitions = mesa.assets?.definitions ?? [];
  const activeVoxScope = mesa.assets?.private?.scopes?.find(scope => scope.end == null);
  const currentVoxDefinitions = new Map(voxDefinitions.map(d => [d.id, d]));
  const candidates = (activeVoxScope ? voxDefinitions.filter(d => activeVoxScope.pins.some(p => p.id === d.id && p.version === d.version)) : [...currentVoxDefinitions.values()])
    .filter(d => d.category === 0 && d.visibility === 2 && d.verified && d.voxGrade != null && d.origin?.entityKind === 0 && !d.origin.techniqueId && !d.origin.relicId && !d.origin.sourceId && !d.inheritsId && d.access?.masteryId === 'vox');
  const originals = (activeVoxScope ? voxDefinitions.filter(d => activeVoxScope.pins.some(p => p.id === d.id && p.version === d.version)) : [...currentVoxDefinitions.values()])
    .filter(d => d.category === 1 && d.voxOriginalCreatorId === character.id && d.voxGrade == null && d.visibility === 0 && d.verified && d.manualOnly);
  const originalRevisions = originals.filter(d => d.id === sheet?.vox?.original?.definition.id && d.version !== sheet?.vox?.original?.definition.version && d.access?.masteryId === originalMastery);
  const learnedVox = sheet?.vox?.learned ?? [];
  const newVox = candidates.filter(d => !learnedVox.some(p => p.id === d.id));
  const revisedVox = candidates.filter(d => learnedVox.some(p => p.id === d.id && p.version !== d.version && voxDefinitions.some(old => old.id === p.id && old.version === p.version && old.voxGrade === d.voxGrade)));

  const ascensionMaximum = ascensionLimit(sheet?.private?.racialIdentity);
  const identity = sheet?.private?.racialIdentity;
  const racialNature = racialNatureOf(identity), learnable = racialAbilities.filter(ability => ability.nature === racialNature && !ability.intrinsic);
  const nextHybridStage = identity?.origin === 1 ? identity.stage === 0 ? 1 : identity.stage === 1 ? 2 : identity.stage === 2 ? 3 : identity.stage === 3 ? 4 : null : null;
  return <section className="sheet" aria-label="Ficha mecânica">
    <h2>Ficha mecânica</h2>
    {error && !preview && <p role="alert" className="error">{error}</p>}
    {previewing && <p role="status">Validando a prévia no servidor…</p>}
    {!sheet ? <><p>Ficha mecânica ainda não inicializada. Nenhum recurso é criado ao abrir esta tela.</p>{gm && <button ref={focus} disabled={disabled} onClick={() => void prepare({ action: 0 })}>Inicializar ficha N1</button>}</> : <>
      <p>Nível <strong>{sheet.level}</strong> · {sheet.allocationPending ? 'Distribuição pendente' : 'Distribuição concluída'}</p>
      <dl><dt>Títulos</dt><dd>{sheet.profile.titles || 'não informados'}</dd><dt>Raça aparente</dt><dd>{sheet.profile.apparentRace || 'não informada'}</dd><dt>Biografia</dt><dd className="multiline">{sheet.profile.biography || 'não informada'}</dd></dl>
      {!gm && sheet.disclosed && <section aria-label="Informações reveladas"><h3>Informações reveladas</h3><DisclosedFields fields={sheet.disclosed} /></section>}
      <SheetResources sheet={sheet} />
      <p className="muted">Valores atuais são persistidos. Ler, trocar de ficha ou subir de nível não recarrega recursos.</p>
      <ResourceEditor mesa={mesa} character={character} busy={busy} command={command} />
      <section aria-label="Conhecimento de Vox"><h3>Vox — aprendizado permanente</h3>
        {!sheet.vox ? <><p>Conhecimento ainda não confirmado pelo mestre.</p>{gm && <form onSubmit={e => submit(e, d => ({ action: 20, reason: val(d, 'vox-reason') }))}><p>Confirme apenas se não há Vox previamente aprendidos a registrar.</p><label>Motivo do registro inicial<input name="vox-reason" required maxLength={1000} /></label><button disabled={disabled}>Confirmar conhecimento inicial vazio</button></form>}</> : <>
          <p>Espaços de aprendizado: {learnedVox.length} / {sheet.vox.slots}. Truques ocupam espaço. Vox aprendidos não podem ser substituídos.</p>{sheet.vox.masterBonusAvailable != null && <p>Maestria Mestre — ação bônus de Vox: {sheet.vox.masterBonusAvailable ? 'disponível' : 'usada; aguarda descanso aprovado'}.</p>}
          <ul>{learnedVox.map(p => <li key={p.id}>{voxDefinitions.find(d => d.id === p.id && d.version === p.version)?.name ?? p.id} · {p.version}</li>)}</ul>
          {gm && <><form key={`vox-learn-${character.revision}`} onSubmit={e => submit(e, d => { const picked = newVox[Number(val(d, 'vox-definition'))]; return { action: 21, reason: val(d, 'vox-reason'), voxDefinition: picked ? { id: picked.id, version: picked.version } : null }; })}>
            <label>Vox a aprender<select name="vox-definition" required disabled={newVox.length === 0}>{newVox.map((d, i) => <option key={d.id} value={i}>{d.name} · {d.voxGrade === 0 ? 'Truque' : `Grau ${d.voxGrade}`} · {d.version}</option>)}</select></label><label>Estudo aprovado / motivo<input name="vox-reason" required maxLength={1000} /></label><button disabled={disabled || newVox.length === 0 || learnedVox.length >= sheet.vox.slots}>Revisar aprendizado de Vox</button>
          </form>{revisedVox.length > 0 && <form key={`vox-revise-${character.revision}`} onSubmit={e => submit(e, d => { const picked = revisedVox[Number(val(d, 'vox-revision'))]; return { action: 22, reason: val(d, 'vox-reason'), voxDefinition: picked ? { id: picked.id, version: picked.version } : null }; })}><label>Revisão do Vox<select name="vox-revision" required>{revisedVox.map((d, i) => <option key={d.id} value={i}>{d.name} · {d.version}</option>)}</select></label><label>Motivo da revisão<input name="vox-reason" required maxLength={1000} /></label><button disabled={disabled}>Revisar versão do Vox aprendido</button></form>}</>}
        </>}
        {gm && sheet.vox && <section aria-label="Vox 0 reservado"><h4>Vox 0 — criação individual</h4>
          {sheet.vox.original ? <dl><dt>Fenômeno original</dt><dd>{voxDefinitions.find(d => d.id === sheet.vox?.original?.definition.id && d.version === sheet.vox?.original?.definition.version)?.name ?? sheet.vox.original.definition.id} · {sheet.vox.original.definition.version}</dd><dt>Maestria própria (identidade reservada)</dt><dd>{sheet.vox.original.masteryId}</dd><dt>Pesquisa aprovada</dt><dd className="multiline">{sheet.vox.original.researchEvidence}</dd></dl> : <form key={`vox-original-${character.revision}`} onSubmit={e => submit(e, d => { const picked = originals[Number(val(d, 'vox-original'))]; return { action: 23, reason: val(d, 'vox-research'), voxDefinition: picked ? { id: picked.id, version: picked.version } : null }; })}>
            <p>Nível 10, INT base de pelo menos 1.000, Mestre em Vox, compatibilidade racial e pesquisa aprovada. Importe primeiro a definição reservada com autoria e identidade de maestria próprias.</p>
            <label>Fenômeno original<select name="vox-original" required disabled={originals.length === 0}>{originals.map((d, i) => <option key={d.id} value={i}>{d.name} · {d.version}</option>)}</select></label><label>Registro da pesquisa e aprovação de originalidade<textarea name="vox-research" required maxLength={1000} /></label><button disabled={disabled || originals.length === 0}>Revisar criação de Vox 0</button>
          </form>}
          {sheet.vox.original && originalRevisions.length > 0 && <form onSubmit={e => submit(e, d => { const picked = originalRevisions[Number(val(d, 'original-revision'))]; return { action: 24, reason: val(d, 'revision-reason'), voxDefinition: picked ? { id: picked.id, version: picked.version } : null }; })}><label>Revisão editorial do mesmo Vox 0<select name="original-revision" required>{originalRevisions.map((d, i) => <option key={d.version} value={i}>{d.name} · {d.version}</option>)}</select></label><label>Motivo da revisão<input name="revision-reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia da revisão de Vox 0</button></form>}
          <p>Registro único, irreversível e independente dos espaços convencionais. A maestria própria aparece nos grupos reservados desta ficha; a execução manual depende de revisão e política de Energy aprovadas.</p>
        </section>}
        <p className="muted">Conjuração e recitação convencionais com arbitragem do mestre: aba Manifestações.</p>
      </section>
      <details className="help"><summary>Como funciona a distribuição?</summary><p>O orçamento inclui o custo natural dos atributos. Bônus e overrides não gastam pontos. A prévia não altera a ficha; a confirmação revalida permissões e revisão. Durante o encontro a alocação fica travada. Custos de maestria e conteúdo de talentos dependem de dados aprovados.</p></details>
      <SheetBudgetTable sheet={sheet} />
      {masteryLegacyExcess > 0 && <p role="status">Excedente legado de maestria: {masteryLegacyExcess} ponto(s) já registrados em PurchasedPoints. A ficha e os ranks são preservados; novas compras de maestria ficam bloqueadas enquanto o gasto superar o orçamento atual. Atributos, perícias e talentos mantêm seus próprios orçamentos.</p>}
      <form key={`allocation-${character.revision}`} onSubmit={e => submit(e, d => ({ action: 3,
        investments: sheet.investments.map(a => ({ kind: a.kind, investedPoints: num(d, `attribute-${a.kind}`) })),
        skillPoints: sheet.skills.map(s => ({ id: s.id, points: num(d, `skill-${s.id}`) })) }))}>
        <fieldset disabled={disabled || sheet.allocationLocked}><legend>Atributos e perícias</legend><div className="sheet-grid">{sheet.attributes.map(a => <label key={a.kind}>{attributeText(a)}
          <input aria-label={`Investimento ${attributes[a.kind]}`} name={`attribute-${a.kind}`} type="number" step="1" min={sheet.investments.find(i => i.kind === a.kind)!.investedPoints} defaultValue={sheet.investments.find(i => i.kind === a.kind)!.investedPoints} required /></label>)}</div>
          <div className="sheet-grid">{sheet.skills.map((s, i) => <label key={s.id}>{skillText(skillNames[i], s, sheet.talentSkillBonuses?.[s.id])}<input name={`skill-${s.id}`} type="number" min={s.points} max="10" step="1" defaultValue={s.points} required /></label>)}</div><button type="submit">Prévia da distribuição</button></fieldset>
      </form>
      {!!sheet.contextualTalentBonuses?.length && <section aria-label="Bônus de testes contextuais">
        <h4>Bônus de testes contextuais</h4>
        <p className="muted">Aplicar somente quando o mestre confirmar o contexto e o teste. O total inclui os bônus normais da perícia, mas não o atributo nem o dado. Não concede conhecimento, acesso, detecção ou ação automática.</p>
        <ul>{sheet.contextualTalentBonuses.map(row => <li key={row.talentId}>{row.label}: +{row.bonus}{row.skillTotal != null ? ` · contribuição da perícia ${row.skillTotal}` : ' · bônus ao teste pertinente'} ({row.talentId})</li>)}</ul>
      </section>}
      <h3>Maestrias</h3><ul>{sheet.masteries.map(m => <li key={m.groupId}>{groupNames[groups.indexOf(m.groupId)] ?? m.groupId}: {masteryProgress(m)}{m.experience > 0 && ` (XP antigo guardado: ${m.experience})`}</li>)}</ul>
      {mesa.masteryRankCosts ? <form onSubmit={e => submit(e, d => ({ action: 7, masteryId: val(d, 'mastery'), rank: num(d, 'rank') }))}><label>Grupo de maestria<select name="mastery">{groups.map((id, i) => <option key={id} value={id}>{groupNames[i]}</option>)}</select></label><label>Rank desejado<input name="rank" type="number" min="1" max="5" step="1" defaultValue="1" required /></label><p className="muted">Custo configurado por rank: {mesa.masteryRankCosts.slice(1).join(', ')}. A regra vigente exige um ponto por rank para novas compras.</p><button disabled={disabled || sheet.allocationLocked || masteryAvailable === 0 || !masteryCostPolicyUnit}>Prévia da compra de maestria</button></form> : <p className="muted">Compra de rank indisponível: custo de conversão depende de decisão explícita do mestre.</p>}
      {mesa.masteryRankCosts && !masteryCostPolicyUnit && <p role="alert">A política não unitária desta campanha foi preservada como configuração histórica ({mesa.masteryRankCosts.join(', ')}). Novas compras ficam bloqueadas. Para habilitá-las, o mestre deve registrar explicitamente [0,1,1,1,1,1] em Dados aprovados da ficha → Custos de compra de rank de maestria. Isso não converte nem altera PurchasedPoints já registrados.</p>}
      <h3>Talentos</h3>{(mesa.talentCatalog ?? []).filter(t => t.public && t.verified && !t.typedPrerequisites?.some(r => r.kind === 2)).length === 0 && <p>Catálogo canônico ainda não importado (P01). Nenhum dos 195 talentos foi inventado.</p>}
      <div className="cards">{(mesa.talentCatalog ?? []).filter(t => t.public && t.verified && !t.typedPrerequisites?.some(r => r.kind === 2)).map(t => <article key={t.id}><h4>{t.name} · custo {t.cost}</h4><p>{t.description}</p>{t.effects?.map((effect, i) => <p key={i}>{effect.description}</p>)}{sheet.talents.find(a => a.definitionId === t.id)?.maxUses != null && <p>Usos restantes: {sheet.talents.find(a => a.definitionId === t.id)?.remainingUses} / {sheet.talents.find(a => a.definitionId === t.id)?.maxUses}</p>}<p className="muted">Categoria: {t.category}. Nível mínimo: {t.minimumLevel}. Pré-requisitos: {[...t.prerequisites, ...(t.typedPrerequisites ?? []).map(r => r.sourceText)].join(', ') || 'nenhum'}. Revisão {t.version}.</p>{sheet.talents.some(a => a.definitionId === t.id) ? <p>Adquirido</p> : <button disabled={disabled || sheet.allocationLocked || (mesa.talentExecutablePins != null && !mesa.talentExecutablePins.some(pin => pin.id === t.id && pin.version === t.version))} onClick={event => { focus.current = event.currentTarget; void prepare({ action: 9, talentId: t.id }); }}>Prévia: adquirir {t.name}</button>}</article>)}</div>
      <button disabled={disabled || sheet.allocationLocked} onClick={event => { focus.current = event.currentTarget; void prepare({ action: 10 }); }}>Prévia: concluir distribuição</button>
      {gm && sheet.private && <>
        <details><summary>Perfil e dados físicos</summary><form key={`gm-1-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 1, profile: {
          titles: val(d, 'titles'), portrait: val(d, 'portrait'), biography: val(d, 'biography'), apparentRace: val(d, 'race'), age: optional(d, 'age'), heightMetres: optional(d, 'height'), weightKg: optional(d, 'weight') } }))}>
          <label>Títulos<input name="titles" defaultValue={sheet.profile.titles} maxLength={1000} /></label><label>Retrato (URL HTTPS)<input type="url" name="portrait" defaultValue={sheet.profile.portrait} /></label><label>Biografia<textarea name="biography" defaultValue={sheet.profile.biography} maxLength={10000} /></label><label>Raça aparente<input name="race" defaultValue={sheet.profile.apparentRace} maxLength={200} /></label>
          <label>Idade<input name="age" type="number" min="0" step="any" defaultValue={sheet.profile.age ?? ''} /></label><label>Altura em metros<input name="height" type="number" min="0.01" step="any" defaultValue={sheet.profile.heightMetres ?? ''} /></label><label>Peso em kg<input name="weight" type="number" min="0" step="any" defaultValue={sheet.profile.weightKg ?? ''} /></label><button disabled={disabled}>Prévia do perfil</button></form></details>
        <InitialNaturalOrigin key={character.id} campaign={mesa.id} character={character.id} names={attributes} current={sheet.private.naturalAllocations} />
        <details><summary>Dados reservados e concessões do mestre</summary>{sheet.private.classResolutionRequired && <p role="alert">Classe histórica sem prova suficiente no legado. O mestre deve registrá-la antes de autorizar progressão geral.</p>}<p>Classe histórica: {sheet.private.historicalClass == null ? 'a resolver' : ['Marcial', 'Sobrenatural'][sheet.private.historicalClass]}. Teto natural: {sheet.private.levelCap ?? 'a resolver'}. Perder acesso não remove desenvolvimento.</p><form key={`gm-2-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 2, reason: val(d, 'reason'), historicalClass: optional(d, 'historicalClass'), secrets: {
          realRace: val(d, 'realRace'), nature: val(d, 'nature'), threat: val(d, 'threat'), avatarAspect: val(d, 'avatarAspect'), potential: num(d, 'potential'), energyStock: optional(d, 'stock'), motivations: val(d, 'motivations').trim() || null,
          access: { innate: d.has('innate'), relic: d.has('relic'), otherSupernatural: d.has('other'), firstEcho: d.has('echo'), avatar: sheet.private!.secrets.access?.avatar ?? false } },
          attributes: sheet.private!.naturalAllocations.map(a => ({ ...a, naturalValue: num(d, `natural-${a.kind}`), naturalBudgetCost: num(d, `cost-${a.kind}`) })) }))}>
          <label>Classe histórica confirmada<select name="historicalClass" defaultValue={sheet.private.historicalClass ?? ''}><option value="">Sem nova concessão</option><option value="0">Marcial</option><option value="1">Sobrenatural</option></select></label><label>Raça real<input name="realRace" defaultValue={sheet.private.secrets.realRace} maxLength={200} /></label><label>Natureza<input name="nature" defaultValue={sheet.private.secrets.nature} maxLength={200} /></label><label>NA (atribuído pelo mestre)<input name="threat" defaultValue={sheet.private.secrets.threat} maxLength={100} /></label><label>Aspecto de Avatar<input name="avatarAspect" defaultValue={sheet.private.secrets.avatarAspect} maxLength={200} /></label><label>Potencial<input type="number" name="potential" min="0.001" step="any" defaultValue={sheet.private.secrets.potential} required /></label><label>Estoque verdadeiro (sem automação nesta fase)<input type="number" name="stock" min="0" step="any" defaultValue={sheet.private.secrets.energyStock ?? ''} /></label>
          <label>Motivações (quem tem o talento de negociação lê isto sozinho)<textarea name="motivations" defaultValue={sheet.private.secrets.motivations ?? ''} maxLength={2000} /></label>
          {(['innate', 'relic', 'other', 'echo'] as const).map((id, i) => <label className="checkbox" key={id}><input name={id} type="checkbox" defaultChecked={[sheet.private!.secrets.access?.innate, sheet.private!.secrets.access?.relic, sheet.private!.secrets.access?.otherSupernatural, sheet.private!.secrets.access?.firstEcho][i] ?? false} />{['Acesso efetivo à inata', 'Acesso efetivo à Relíquia', 'Outro acesso sobrenatural confirmado', 'Primeiro Eco confirmado'][i]}</label>)}
          {sheet.private.naturalAllocations.map(a => <div className="sheet-grid" key={a.kind}><label>Natural {attributes[a.kind]}<input name={`natural-${a.kind}`} type="number" min="1" step="any" defaultValue={a.naturalValue} required /></label><label>Custo natural {attributes[a.kind]}<input name={`cost-${a.kind}`} type="number" min="0" step="1" defaultValue={a.naturalBudgetCost} required /></label></div>)}
          <label>Motivo da concessão<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia da configuração reservada</button></form></details>
        <details><summary>Identidade racial (reservada)</summary>
          {sheet.private.racialIdentity ? <><RacialIdentitySummary identity={sheet.private.racialIdentity} /><p>Registro inicial confirmado. Alterações posteriores dependem do fluxo de evolução ou correção autorizado.</p>
            {(identity?.stage === 3 || identity?.stage === 4) && <><h4>{identity.stage === 4 ? 'Histórico das escolhas da Aceitação' : 'Escolhas da Aceitação'}</h4><AcceptanceSummary choices={sheet.private.acceptanceCapacities} /></>}
            {nextHybridStage != null && <form key={`gm-stage-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 17, targetHybridStage: nextHybridStage, reason: val(d, 'reason'), ...(nextHybridStage === 3 ? { acceptanceCapacities: acceptanceChoices(d) } : {}) }))}>
              {nextHybridStage === 1 ? <p>Desconhecimento → Conflito. O limite passa a 3 rodadas. O uso anterior e a forma continuam desconhecidos até registro confirmado. Não recupera HP ou Energy.</p> : nextHybridStage === 2 ? <p>Conflito → Coexistência. O limite passa de 3 para 6 rodadas, preservando o uso acumulado conhecido ou desconhecido. Não recupera HP ou Energy.</p> : nextHybridStage === 3 ? <p>Coexistência → Aceitação. O limite passa a 10 rodadas, preservando o gasto. Confirme até duas capacidades raciais para uso fora da forma. A escolha é fixa; o registro não concede aprendizado nem executa poderes.</p> : <p>Aceitação → Assimilação. Evolução irreversível: forma permanente, sem limite de rodadas. O uso anterior permanece no histórico. Não recupera HP ou Energy nem concede aprendizado.</p>}
              {nextHybridStage === 3 && <fieldset><legend>Escolhas permanentes da Aceitação</legend><p>Informe somente capacidades raciais compatíveis com a natureza do personagem e sua fonte confirmada. Para referência variável, marque a opção; o limite é 500 por utilização. Deixar os dois nomes vazios confirma nenhuma escolha.</p>{[1, 2].map(i => <div key={i} className="sheet-grid"><label>Capacidade {i}<input name={`capacity-${i}`} maxLength={100} /></label><label>Fonte da capacidade {i}<input name={`capacity-source-${i}`} maxLength={1000} /></label><label>Referência fixa {i}<input name={`capacity-reference-${i}`} type="number" min="0" max="500" step="any" /></label><label className="checkbox"><input name={`capacity-variable-${i}`} type="checkbox" />Referência variável {i}</label></div>)}</fieldset>}
              <label>Motivo da evolução racial<input name="reason" required maxLength={1000} /></label>
              <button disabled={disabled}>Prévia da evolução para {hybridStages[nextHybridStage]}</button>
              <p className="muted">O servidor exige uma fronteira segura, sem combate ativo do personagem, forma convencional ativa ou débito pendente.</p>
            </form>}
          </> :
            <form key={`gm-racial-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 14, reason: val(d, 'reason'), racialIdentity: { origin: optional(d, 'origin'), nature: optional(d, 'nature'), stage: optional(d, 'stage'), source: val(d, 'source') } }))}>
              <p>Registre somente informações confirmadas. Raça aparente e rótulos antigos não comprovam identidade. O estágio só se aplica à origem híbrida. O registro não concede poderes nem inicializa o orçamento de Ascensão.</p>
              <label>Origem racial<select name="origin" defaultValue=""><option value="">Desconhecida</option>{racialOrigins.map((name, i) => <option key={i} value={i}>{name}</option>)}</select></label>
              <label>Natureza energética<select name="nature" defaultValue=""><option value="">Desconhecida</option>{racialNatures.map((name, i) => <option key={i} value={i}>{name}</option>)}</select></label>
              <label>Estágio de hibridização<select name="stage" defaultValue=""><option value="">Não registrado</option>{hybridStages.map((name, i) => <option key={i} value={i}>{name}</option>)}</select></label>
              <label>Fonte da identidade<input name="source" required maxLength={1000} /></label><label>Motivo do registro<input name="reason" required maxLength={1000} /></label>
              <button disabled={disabled}>Prévia do registro racial</button>
            </form>}
          {racialNature != null && <form key={`gm-abilities-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 28, reason: val(d, 'reason'), racialKnowledge: learnable.filter(ability => d.has(`ability-${ability.id}`)).map(ability => ability.id) }))}>
            <h4>Capacidades raciais conhecidas</h4>
            <p>Já vêm com a natureza: {racialAbilities.filter(ability => ability.nature === racialNature && ability.intrinsic).map(ability => ability.name).join(', ')}. Marque as que esta pessoa aprendeu. O registro libera a compra dos talentos e da maestria de cada uma; não ativa a forma nem usa a capacidade.</p>
            <fieldset><legend>Aprendidas</legend>{learnable.map(ability => <label className="checkbox" key={ability.id}><input name={`ability-${ability.id}`} type="checkbox" defaultChecked={sheet.private!.racialKnowledge?.includes(ability.id) ?? false} />{ability.name}</label>)}</fieldset>
            <label>Motivo do registro<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia das capacidades raciais</button>
          </form>}
          {mesa.isGameMaster && racialNature != null && <form aria-label="Preparar capacidades raciais para o combate" key={`gm-racial-combat-${mesa.revision}`} onSubmit={e => { e.preventDefault(); void command({ action: 32, targetId: character.id, reason: val(new FormData(e.currentTarget), 'reason') }, mesa.revision!); }}>
            <h4>Capacidades raciais no combate</h4>
            <p>Registra a revisão e os preços de Energy de cada capacidade que esta pessoa já conhece. Depois disso, o rascunho do encontro já sai com elas. Não ensina nada, não ativa a forma e não muda preço que já existe. A Klatka continua precisando da geometria aprovada pelo mestre.</p>
            <label>Motivo da preparação<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Preparar para o combate</button>
          </form>}
        </details>
        <details><summary>Orçamento de Ascensão (reservado)</summary>
          <AscensionBudgetSummary data={sheet.private} />
          {ascensionMaximum != null && !sheet.private.ascensionUsage && <form key={`gm-ascension-usage-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 15, reason: val(d, 'reason'), ascensionUsage: { spentRounds: num(d, 'spentRounds') } }))}>
            <p>Informe o uso acumulado confirmado. Zero só deve ser registrado quando o mestre souber que nenhuma rodada foi utilizada. Não ativa a forma nem recarrega recursos.</p>
            <label>Rodadas já gastas<input name="spentRounds" type="number" min="0" max={ascensionMaximum} step="1" required /></label>
            <label>Motivo do registro de uso<input name="reason" required maxLength={1000} /></label>
            <button disabled={disabled}>Prévia do registro de Ascensão</button>
          </form>}
          {sheet.private.ascensionUsage && <p>Uso inicial confirmado. Descansos aprovados e o relógio alteram o orçamento pelas regras existentes; este formulário não permite sobrescrita.</p>}
          {ascensionMaximum != null && <><dl><dt>Forma convencional</dt><dd>{sheet.private.conventionalAscensionActive == null ? 'Não confirmada' : sheet.private.conventionalAscensionActive ? 'Ativa' : 'Inativa'}</dd></dl>
            {sheet.private.conventionalAscensionActive == null && <form key={`gm-ascension-inactive-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 18, reason: val(d, 'reason') }))}>
              <p>Registre somente se a forma convencional estiver comprovadamente inativa. Não encerra uma forma ativa nem altera o orçamento.</p>
              <label>Motivo do registro da forma<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia da forma inativa</button>
            </form>}</>}
        </details>
        <details><summary>Ao chegar a 0 HP</summary>
          <p>Hoje este personagem <strong>{sheet.private.survivesAtZero ? 'cai e testa sobrevivência' : 'morre ao chegar a 0 HP'}</strong>. Imortalidade e regeneração vital continuam valendo.</p>
          <form key={`survival-${mesa.revision}`} onSubmit={e => submit(e, d => {
            const category = val(d, 'survivalCategory'), override = val(d, 'survivalOverride');
            return { action: 26, ...(category || override ? { survival: { ...(category ? { category: Number(category) } : {}), ...(override ? { override: override === 'yes' } : {}) } } : {}), reason: val(d, 'survivalReason') };
          })}>
            <label>Categoria<select name="survivalCategory" defaultValue={sheet.private.survival?.category ?? ''}><option value="">Automática: jogador sobrevive, NPC comum morre</option>{survivalCategories.map((name, i) => <option key={name} value={i}>{name}</option>)}</select></label>
            <label>Exceção só para este personagem<select name="survivalOverride" defaultValue={sheet.private.survival?.override == null ? '' : sheet.private.survival.override ? 'yes' : 'no'}><option value="">Seguir a categoria</option><option value="yes">Testa sobrevivência</option><option value="no">Morre a 0 HP</option></select></label>
            <label>Motivo da classificação<input name="survivalReason" required maxLength={1000} /></label><button disabled={disabled}>Prévia da classificação</button>
          </form>
        </details>
        <details><summary>Revelação de informações reservadas</summary>
          <p>Os campos marcados ficam disponíveis aos controladores autorizados desta ficha. Desmarcar retira a informação da projeção futura, sem apagar conhecimento anterior nem mudar o personagem.</p>
          <form key={`disclosure-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 19, disclosure: d.getAll('disclosure').reduce<number>((mask, field) => mask | Number(field), 0), reason: val(d, 'disclosureReason') }))}>
            <fieldset><legend>Campos revelados</legend>{disclosureFields.map(([key, label, flag]) => <label className="checkbox" key={key}><input type="checkbox" name="disclosure" value={flag} defaultChecked={((sheet.private?.disclosure ?? 0) & flag) !== 0} />{label}</label>)}</fieldset>
            <label>Motivo da revelação ou ocultação<input name="disclosureReason" required maxLength={1000} /></label><button disabled={disabled}>Prévia de visibilidade</button>
          </form><DisclosedFields fields={sheet.disclosed} />
        </details>
        <details><summary>Ressurgimento Instintivo (reservado)</summary>
          {sheet.private.resurgence ? <dl><dt>Integridade inicial</dt><dd>{sheet.private.resurgence.initialIntegrity}</dd><dt>Integridade restante</dt><dd>{sheet.private.resurgence.remainingIntegrity}</dd><dt>Despertar pendente</dt><dd>{sheet.private.resurgence.awaitingAwakening ? 'Sim (CD 30)' : 'Não'}</dd></dl> : <p>Nenhum uso registrado digitalmente nesta campanha; isso não comprova histórico fora do sistema.</p>}
          <p>A concessão permanece bloqueada até a ficha de ápice e o bot com aprovação do mestre.</p>
          {mesa.isGameMaster && mesa.revision != null && !sheet.private.resurgence && <ResurgencePeakPanel campaign={mesa.id} revision={mesa.revision} character={character.id} disabled={busy} />}
        </details>
        <details><summary>Condição de Avatar (reservada)</summary>{sheet.private.avatarAcquisition || sheet.private.secrets.access?.avatar ? <p>Condição confirmada. Aquisição irreversível.</p> : <form key={`gm-avatar-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 16, avatarMoment: val(d, 'moment'), reason: val(d, 'reason') }))}><p>A aquisição é irreversível e exige origem mortal confirmada. Não concede níveis nem recursos.</p><label>Momento da aquisição<input name="moment" required maxLength={1000} /></label><label>Fonte / motivo<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia da aquisição de Avatar</button></form>}</details>
        {mesa.isGameMaster && mesa.revision != null && <RebalancePanel mesa={mesa} character={character} disabled={disabled} attributes={attributes} skillName={id => skillNames[sheet.skills.findIndex(item => item.id === id)] ?? id} onPrepare={change => void prepare(change)} />}
        <details><summary>Progressão por marco</summary><form key={`gm-13-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 13, reason: val(d, 'reason') }))}><p>Nível atual: {sheet.level}. Teto: {sheet.private.levelCap ?? 'classe histórica a resolver'}.</p><label>Motivo do marco<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia de subir um nível</button></form></details>
        <details><summary>Aprendizagem e treinamento narrativo</summary><p className="muted">O XP antigo está arquivado e o progresso novo começa em 0,00%. Ele vem sozinho do fim do combate com recompensa e das aulas abaixo. O mestre também pode conceder um rank inteiro por treinamento.</p>
          {gm && <MasteryLearning mesa={mesa} character={character.id} groups={groups} names={groupNames} disabled={disabled} command={command} onLesson={change => void prepare(change)} />}
          <form key={`gm-8-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 8, masteryId: val(d, 'mastery'), rank: num(d, 'rank'), reason: val(d, 'reason') }))}><label>Grupo para concessão narrativa<select name="mastery">{groups.map((id, i) => <option key={id} value={id}>{groupNames[i]}</option>)}</select></label><label>Novo rank<input name="rank" type="number" min="1" max="5" defaultValue="1" required /></label><label>Motivo do treinamento<input name="reason" required /></label><button disabled={disabled}>Prévia da concessão narrativa</button></form></details>
        <details><summary>Modificadores e expiração</summary><ul>{sheet.private.modifiers.filter(m => m.active).map(m => <li key={m.id}>{attributes[m.attribute]} · {['aditivo', 'multiplicador', 'override'][m.operation]} {m.value} · {m.layer === 0 ? 'permanente' : 'temporário'}<button disabled={disabled} onClick={event => { focus.current = event.currentTarget; void prepare({ action: 5, modifierId: m.id }); }}>Encerrar modificador</button></li>)}</ul>
          <form key={`gm-4-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 4, modifier: { id: crypto.randomUUID(), attribute: num(d, 'attribute'), layer: num(d, 'layer'), operation: num(d, 'operation'), value: num(d, 'value'), priority: num(d, 'priority'), active: true }, reason: val(d, 'reason') }))}>
            <label>Atributo<select name="attribute">{attributes.map((a, i) => <option value={i} key={a}>{a}</option>)}</select></label><label>Camada<select name="layer"><option value="0">Permanente</option><option value="1">Temporária</option></select></label><label>Operação<select name="operation"><option value="0">Somar</option><option value="1">Multiplicar</option><option value="2">Override</option></select></label><label>Valor<input name="value" type="number" step="any" required /></label><label>Prioridade do override<input name="priority" type="number" step="1" defaultValue="0" required /></label><label>Fonte / motivo<input name="reason" required /></label><button disabled={disabled}>Prévia do modificador</button></form></details>
        <details><summary>Janela de distribuição e estado persistente</summary><p>Elegibilidade para próximo encontro: {sheet.canEnterEncounter ? 'liberada' : 'bloqueada por distribuição pendente'}.</p>
          <form key={`gm-11-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 11, locked: d.has('locked'), reason: val(d, 'reason') || null }))}><label className="checkbox"><input name="locked" type="checkbox" defaultChecked={sheet.allocationLocked} />Travar distribuição durante encontro</label><label>Ressalva auditada para pendência<input name="reason" maxLength={1000} /></label><button disabled={disabled}>Prévia da janela</button></form>
          {!sheet.resources && <><form key={`gm-12-${mesa.revision}`} onSubmit={e => submit(e, d => ({ action: 12, currentHp: optional(d, 'hp'), currentEnergy: optional(d, 'energy'), reason: val(d, 'reason') }))}><label>HP atual registrado<input name="hp" type="number" min="0" step="any" defaultValue={sheet.currentHp ?? ''} /></label><label>Saldo atual de Energy registrado<input name="energy" type="number" min="0" step="any" defaultValue={sheet.currentEnergy ?? ''} /></label><label>Motivo do registro manual<input name="reason" required /></label><button disabled={disabled}>Prévia do estado manual</button></form><p className="muted">Registro inicial anterior à ativação dos recursos. Depois da inicialização, use o painel Energy e saúde.</p></>}</details>
      </>}
      <details><summary>Histórico da ficha</summary><ol>{sheet.history.map(h => <li key={h.commandId}>{h.action} · nível {h.previousLevel} → {h.newLevel}{h.grantedExperience > 0 && ` · XP geral histórico inativo ${h.grantedExperience}`}</li>)}</ol></details>
    </>}
    {preview && <Confirmation title="Confirmar alteração da ficha?" confirmLabel="Confirmar ficha" pending={busy} returnFocusTo={focus} onClose={() => setPreview(null)} onConfirm={() => {
      void command(preview.input, preview.revision).then(ok => { if (ok) setPreview(null); else setError('Não foi possível confirmar. Em falha de conexão, tentar novamente preserva esta confirmação. Se a mesa mudou, cancele e gere uma nova prévia.'); });
    }}><p>A confirmação revalidará a revisão e o acesso.</p>{[7, 8, 27].includes(Number(preview.input.sheetChange?.action)) && <section aria-label="Prévia das maestrias"><ul>{preview.sheet.masteries.flatMap(m => {
      const now = masteryProgress(m), old = sheet?.masteries.find(o => o.groupId === m.groupId), before = old ? masteryProgress(old) : 'sem registro';
      return now === before ? [] : [<li key={m.groupId}>{groupNames[groups.indexOf(m.groupId)] ?? m.groupId}: {before} → {now}</li>];
    })}</ul></section>}{preview.sheet.vox && [20, 21, 22].includes(Number(preview.input.sheetChange?.action)) && <section aria-label="Prévia do aprendizado"><p>Espaços: {sheet?.vox?.learned.length ?? 0} → {preview.sheet.vox.learned.length} / {preview.sheet.vox.slots}.</p><ul>{preview.sheet.vox.learned.map(p => <li key={p.id}>{voxDefinitions.find(d => d.id === p.id && d.version === p.version)?.name ?? p.id} · {p.version}</li>)}</ul></section>}{gm && [23, 24].includes(Number(preview.input.sheetChange?.action)) && preview.sheet.vox?.original && <section aria-label="Prévia da criação de Vox 0"><p role="note">{preview.input.sheetChange?.action === 23 ? 'Confirmar cria um registro irreversível, sem gastar espaços convencionais.' : 'A revisão conserva autoria, pesquisa e maestria.'}</p><p>Fenômeno: {voxDefinitions.find(d => d.id === preview.sheet.vox?.original?.definition.id && d.version === preview.sheet.vox?.original?.definition.version)?.name ?? preview.sheet.vox.original.definition.id} · {preview.sheet.vox.original.definition.version}</p><p>Maestria: {preview.sheet.vox.original.masteryId}</p><p>Pesquisa: {preview.sheet.vox.original.researchEvidence}</p></section>}{gm && preview.input.sheetChange?.action === 19 && <section aria-label="Prévia dos campos revelados"><h3>Campos que ficarão visíveis</h3><DisclosedFields fields={preview.sheet.disclosed} /></section>}{gm && preview.sheet.private?.racialIdentity && !sheet?.private?.racialIdentity && <><p>Confirmar o registro inicial da identidade racial.</p><RacialIdentitySummary identity={preview.sheet.private.racialIdentity} /></>}{gm && preview.sheet.private?.ascensionUsage && !sheet?.private?.ascensionUsage && <><p>Confirmar o registro inicial do uso de Ascensão.</p><AscensionBudgetSummary data={preview.sheet.private} /></>}{gm && preview.input.sheetChange?.action === 18 && <p>Confirmar o registro da forma convencional inativa, sem alterar o orçamento.</p>}{gm && preview.input.sheetChange?.action === 17 && sheet?.private?.racialIdentity && preview.sheet.private?.racialIdentity && <><p>Confirmar a evolução racial: {hybridStages[sheet.private.racialIdentity.stage!]} → {hybridStages[preview.sheet.private.racialIdentity.stage!]}.</p><p>Orçamento após a evolução:</p><AscensionBudgetSummary data={preview.sheet.private} />{preview.sheet.private.racialIdentity.stage === 4 && <p role="note">Confirmar a Assimilação é irreversível.</p>}{preview.sheet.private.racialIdentity.stage === 3 && <><p>Escolhas fixas após confirmação:</p><AcceptanceSummary choices={preview.sheet.private.acceptanceCapacities} /></>}</>}{preview.sheet.private?.avatarAcquisition && !sheet?.private?.avatarAcquisition && <p role="note">Confirmar esta aquisição de Avatar é irreversível.</p>}{error && <p role="alert" className="error">{error}</p>}<dl><dt>Nível</dt><dd>{sheet?.level ?? '—'} → {preview.sheet.level}</dd><dt>HP atual</dt><dd>{sheet?.currentHp ?? 'não informado'} → {preview.sheet.currentHp ?? 'não informado'}</dd><dt>Saldo de Energy</dt><dd>{sheet?.currentEnergy ?? 'não informado'} → {preview.sheet.currentEnergy ?? 'não informado'}</dd><dt>Pontos de atributo utilizados</dt><dd>{sheet?.spent.attributes ?? 0} → {preview.sheet.spent.attributes}</dd></dl><details><summary>Comparar valores derivados</summary><table><thead><tr><th>Atributo</th><th>Antes</th><th>Depois</th></tr></thead><tbody>{preview.sheet.attributes.map(a => <tr key={a.kind}><th>{attributes[a.kind]}</th><td>{sheet?.attributes.find(old => old.kind === a.kind)?.effective ?? '—'}</td><td>{a.effective}</td></tr>)}</tbody></table><p>HP máximo: {sheet?.hpMaximum ?? '—'} → {preview.sheet.hpMaximum}.</p><p>Perícias utilizadas: {sheet?.spent.skills ?? 0} → {preview.sheet.spent.skills}. Maestrias utilizadas: {sheet?.spent.masteries ?? 0} → {preview.sheet.spent.masteries}. Talentos utilizados: {sheet?.spent.talents ?? 0} → {preview.sheet.spent.talents}.</p></details></Confirmation>}
  </section>;
}
