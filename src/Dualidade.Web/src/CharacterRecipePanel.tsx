import { useState } from 'react';
import type { Character } from './mesa';
import { applyCharacter, characterOffers, choiceNames, type Choice, type Offer } from './characterRecipe';
import type { TemplateRecipe } from './templateLibrary';

export function CharacterRecipePanel({ characters, disabled, labels, read, onForm }: { characters: Character[]; disabled: boolean;
  labels: { attributes: string[]; skills: Record<string, string> }; read: () => TemplateRecipe | null; onForm: (recipe: TemplateRecipe, name: string) => void }) {
  const [selected, setSelected] = useState('');
  const [choices, setChoices] = useState<Record<string, Choice>>({});
  const [error, setError] = useState('');
  const available = characters.filter(item => item.sheet?.private);
  const character = available.find(item => item.id === selected);
  const offers = character && characterOffers(character.sheet!, labels.attributes, labels.skills);
  const choose = (next: Record<string, Choice>) => { setError(''); setChoices(old => ({ ...old, ...next })); };
  // O atalho do grupo só mexe em quem aceita a escolha; o resto fica como estava, à vista.
  const all = (rows: Offer[], choice: Choice) => choose(Object.fromEntries(rows.filter(row => row.options.includes(choice)).map(row => [row.id, choice])));
  function take() {
    const current = read();
    if (!current) { setError('O formulário da receita tem um campo inválido. Corrija-o antes; nada foi mudado.'); return; }
    const result = applyCharacter(current, character!.sheet!, choices, labels.skills);
    if ('error' in result) { setError(result.error); return; }
    setError(''); onForm(result.recipe, character!.name);
  }
  const row = (offer: Offer) => offer.options.length === 0 ? <p key={offer.id}>{offer.label}: {offer.value}. <small className="muted">{offer.why}</small></p>
    : <label key={offer.id}>{offer.label}: {offer.value}<select value={choices[offer.id] ?? 'keep'} onChange={e => choose({ [offer.id]: e.target.value as Choice })}>
      {offer.options.map(choice => <option key={choice} value={choice}>{choiceNames[choice]}</option>)}</select></label>;
  const group = (title: string, rows: Offer[]) => <details><summary>{title}</summary>
    <div className="actions">{(['fix', 'prefer', 'draw', 'keep'] as const).map(choice => <button key={choice} type="button" onClick={() => all(rows, choice)}>{title}: {choiceNames[choice].toLowerCase()}</button>)}</div>
    {rows.map(row)}</details>;
  return <details>
    <summary>Receita a partir de um personagem</summary>
    <p className="muted">Escolha o que levar da ficha para o formulário. Nada é gravado: ajuste, gere a prévia e salve na biblioteca se quiser. A ficha não muda.</p>
    {available.length === 0 ? <p>Nenhum personagem com ficha nesta campanha.</p> : <fieldset disabled={disabled}><legend>Personagem de origem</legend>
      <label>Personagem<select value={character ? selected : ''} onChange={e => { setSelected(e.target.value); setChoices({}); setError(''); }}>
        <option value="">Escolha um personagem</option>{available.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
      {offers && <>
        {offers.general.map(row)}
        {group('Atributos', offers.attributes)}
        {group('Perícias', offers.skills)}
        <ul className="muted">
          <li>Preferência usa os pontos da ficha como peso: quem tem mais pontos recebe mais, sem garantia. Item sem peso próprio vale 1. Maestria preferida vira prioridade.</li>
          <li>Fixar atributo repete o valor base, sem modificadores. Fixar muita coisa pode não fechar com o orçamento do nível; use “Conferir limites sem gerar”.</li>
          <li>Não vão: nome, textos, talentos, equipamento, Relíquia, Inata, Vox, técnicas, Avatar, Primeiro Eco, Imortalidade, escolhas de estágio, natural extraordinário, rank exato de maestria e estado atual de HP e Energy.</li>
          <li>Levar para o formulário tira dele a condição excepcional e os planos individuais que estiverem abertos.</li>
        </ul>
        <button type="button" onClick={take}>Levar a ficha para o formulário</button>
      </>}
      {error && <p className="error" role="alert">{error}</p>}
    </fieldset>}
  </details>;
}
