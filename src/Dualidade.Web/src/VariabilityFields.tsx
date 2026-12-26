import { useRef, type ChangeEvent } from 'react';
import { convertedVariability, variabilityCategories, variabilityNames } from './variability';

// Receita anterior às categorias volta igual enquanto o mestre não mexer aqui: a conversão é escolha dele e parte do que ela já usava.
export function VariabilityFields() {
  const box = useRef<HTMLFieldSetElement>(null);
  const field = (name: string) => box.current!.querySelector<HTMLInputElement | HTMLSelectElement>(`[name="${name}"]`)!;
  const convert = (except?: string) => variabilityCategories.filter(key => `variability-${key}` !== except).forEach(key => {
    field(`variability-${key}`).value = String(convertedVariability[key] ?? '');
  });
  function choose(event: ChangeEvent<HTMLSelectElement>) {
    if (event.target.value === 'own') convert();
    else variabilityCategories.forEach(key => { field(`variability-${key}`).value = ''; });
  }
  function edited(event: ChangeEvent<HTMLInputElement>) {
    if (field('variabilityMode').value !== 'legacy') return;
    field('variabilityMode').value = 'own';
    convert(event.target.name);
  }
  return <fieldset ref={box}><legend>Variabilidade</legend>
    <label>Variabilidade geral (0 a 1)<input name="variability" type="number" min="0" max="1" step="any" defaultValue="0.25" required /></label>
    <label>Como a variabilidade vale<select name="variabilityMode" defaultValue="own" onChange={choose}>
      <option value="own">Por categoria: em branco, a categoria usa a geral</option>
      <option value="legacy">Como nas receitas antigas: a geral vale só para atributos</option>
    </select></label>
    {variabilityCategories.map(key => <label key={key}>{`Variabilidade de ${variabilityNames[key]}`}
      <input name={`variability-${key}`} type="number" min="0" max="1" step="any" defaultValue={key === 'skills' ? '1' : ''} onChange={edited} /></label>)}
    <p className="muted">Receita nova começa com perícias em 1, que sorteia todos os pontos livres, e maestrias em branco, que usam a geral. Com 0, a categoria segue só os pesos da receita. Nas perícias, o valor é a parte dos pontos livres que vai a sorteio. Nível, Potencial e estoque sorteados não mudam com isto.</p>
    <p className="muted">No modo antigo, as perícias saem todas do sorteio e as maestrias saem fixas até você regenerar. Um template antigo abre assim e gera o mesmo resultado; preencher uma categoria passa a receita para o modo por categoria.</p>
  </fieldset>;
}
