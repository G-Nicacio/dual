import { useState } from 'react';
import { archetypeProblem, archetypes, type Archetype, type ArchetypeId, type ArchetypeRecipe } from './archetypes';
import { conventionalMasteries } from './generationReview';
import { checkEnvelope } from './reusableSets';
import { ReusableSetPanel } from './ReusableSetPanel';

type Level = '' | 'main' | 'lesser';
const attributeNames = ['Primeiro atributo principal', 'Segundo atributo principal', 'Primeiro atributo secundário', 'Segundo atributo secundário'];

// D09-035: montar, guardar e trazer arquétipos próprios. Trazer só o põe na lista; quem muda a receita é o botão de usar.
export function OwnArchetypePanel({ campaign, revision, disabled, labels, onUse }: { campaign: string; revision: number; disabled: boolean; labels: { attributes: string[]; skills: Record<string, string> };
  onUse: (recipe: ArchetypeRecipe, id: string, label: string) => void }) {
  const [strength, setStrength] = useState(50), [kinds, setKinds] = useState(['', '', '', '']);
  const [skills, setSkills] = useState<Record<string, Level>>({}), [masteries, setMasteries] = useState<Record<string, Level>>({});
  const skillIds = Object.keys(labels.skills), masteryIds = Object.keys(conventionalMasteries);
  const at = (levels: Record<string, Level>, ids: string[], level: Level) => ids.filter(id => (levels[id] ?? '') === level);
  const chosen = kinds.map(value => value === '' ? NaN : Number(value));
  const lesserSkills = at(skills, skillIds, 'lesser'), lesserMasteries = at(masteries, masteryIds, 'lesser');
  const recipe: ArchetypeRecipe = { strength, primary: strength ? chosen.slice(0, 2) : [], secondary: strength ? chosen.slice(2) : [], skills: at(skills, skillIds, 'main'), masteries: at(masteries, masteryIds, 'main'),
    ...(lesserSkills.length && { lesserSkills }), ...(lesserMasteries.length && { lesserMasteries }) };
  const problem = archetypeProblem(recipe, skillIds, masteryIds);
  function start(item: Archetype) {
    const levels = (main: readonly string[], lesser: readonly string[] = []) => Object.fromEntries([...main.map(id => [id, 'main' as const]), ...lesser.map(id => [id, 'lesser' as const])]);
    setStrength(item.strength); setKinds([...item.primary, ...item.secondary, '', '', '', ''].slice(0, 4).map(String)); setSkills(levels(item.skills, item.lesserSkills)); setMasteries(levels(item.masteries, item.lesserMasteries));
  }
  const pick = (title: string, ids: string[], names: Record<string, string>, levels: Record<string, Level>, change: (next: Record<string, Level>) => void) => <details><summary>{title}</summary><div className="actions">
    {ids.map(id => <label key={id}>{names[id]} no arquétipo<select value={levels[id] ?? ''} onChange={e => change({ ...levels, [id]: e.target.value as Level })}><option value="">Sem preferência</option><option value="main">Preferida</option><option value="lesser">Preferida, peso menor</option></select></label>)}</div></details>;
  const list = (ids: readonly string[], known: Record<string, string>) => ids.map(id => known[id]).join(', ') || 'nenhuma';
  return <details><summary>Arquétipos próprios da campanha</summary>
    <p className="muted">Monte um arquétipo seu, guarde com nome e versões e use como os outros, sozinho ou em mistura. Ele tem as mesmas regras: é preferência, não concede nada.</p>
    <fieldset disabled={disabled}><legend>Montar arquétipo</legend>
      <label>Começar de<select value="" onChange={e => start(archetypes[e.target.value as ArchetypeId])}><option value="">Copiar um arquétipo do sistema</option>{(Object.keys(archetypes) as ArchetypeId[]).map(id => <option key={id} value={id}>{archetypes[id].label}</option>)}</select></label>
      <label>Força do arquétipo<select value={strength} onChange={e => setStrength(Number(e.target.value))}><option value={0}>Equilibrado, sem atributo preferido</option><option value={50}>50%</option><option value={75}>75%</option></select></label>
      {strength > 0 && kinds.map((value, index) => <label key={index}>{attributeNames[index]}<select value={value} onChange={e => setKinds(old => old.map((item, i) => i === index ? e.target.value : item))}><option value="">Escolha</option>{labels.attributes.map((name, kind) => <option key={name} value={kind}>{name}</option>)}</select></label>)}
      {pick('Perícias do arquétipo', skillIds, labels.skills, skills, setSkills)}
      {pick('Maestrias do arquétipo', masteryIds, conventionalMasteries, masteries, setMasteries)}
      {problem && <p role="status">{problem}</p>}
    </fieldset>
    <ReusableSetPanel campaign={campaign} revision={revision} disabled={disabled} library="archetype-sets" title="Arquétipos guardados" heading="Arquétipos guardados" destination="a lista de arquétipos"
      intro="Só para o mestre desta campanha. Salvar cria versão nova e guarda as anteriores. Receita já feita com um arquétipo não muda quando ele ganha versão."
      used="Escolha-o na lista acima e use na receita." recipe={problem ? null : recipe} check={value => checkEnvelope(value, own => archetypeProblem(own, skillIds, masteryIds) === '', 'arquétipos')}
      onUse={(own, item) => onUse(own, `${item.setId}:${item.revision}`, `${item.name}, versão ${item.revision}`)}
      describe={own => <p>{own.strength === 0 ? 'Equilibrado' : `Força ${own.strength}%, principais ${own.primary.map(kind => labels.attributes[kind]).join(' e ')}, secundários ${own.secondary.map(kind => labels.attributes[kind]).join(' e ')}`}. Perícias: {list([...own.skills, ...(own.lesserSkills ?? [])], labels.skills)}. Maestrias: {list([...own.masteries, ...(own.lesserMasteries ?? [])], conventionalMasteries)}.</p>} />
  </details>;
}
