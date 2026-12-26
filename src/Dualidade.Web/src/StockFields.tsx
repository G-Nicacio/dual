import { useRef, type ChangeEvent } from 'react';
import { stockPresetOf, stockPresets, type StockPreset } from './stockPresets';

// O preset só preenche os três números; quem vale para a receita são eles. "Personalizado" aparece sozinho quando os números mudam.
export function StockFields() {
  const box = useRef<HTMLFieldSetElement>(null);
  const field = (name: string) => box.current!.querySelector<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>(`[name="${name}"]`)!;
  function choose(event: ChangeEvent<HTMLSelectElement>) {
    const value = event.target.value;
    if (value === 'custom') return;
    const preset = value === 'fixed' ? undefined : stockPresets[value as StockPreset];
    field('stockMinimum').value = String(preset?.minimum ?? '');
    field('stockMode').value = String(preset?.mode ?? '');
    field('stockMaximum').value = String(preset?.maximum ?? '');
    for (const name of ['stockCurve', 'stockSpread', 'stockWeight', 'stockOthers']) field(name).value = '';
  }
  function edited() {
    const [minimum, mode, maximum] = ['stockMinimum', 'stockMode', 'stockMaximum'].map(name => field(name).value.trim());
    const shaped = ['stockCurve', 'stockSpread', 'stockWeight', 'stockOthers'].some(name => field(name).value.trim());
    field('stockPreset').value = shaped ? 'custom' : minimum || mode || maximum
      ? stockPresetOf({ minimum: Number(minimum), maximum: Number(maximum), ...(mode && { mode: Number(mode) }) }) : 'fixed';
  }
  const range = ({ label, minimum, mode, maximum }: (typeof stockPresets)[StockPreset]) =>
    `${label}: ${minimum.toLocaleString('pt-BR')} a ${maximum.toLocaleString('pt-BR')}, mais perto de ${mode.toLocaleString('pt-BR')}`;
  return <fieldset ref={box}><legend>Estoque verdadeiro de Energy</legend>
    <label>Faixa de estoque<select name="stockPreset" defaultValue="common" onChange={choose}>
      {(Object.keys(stockPresets) as StockPreset[]).map(id => <option key={id} value={id}>{range(stockPresets[id])}</option>)}
      <option value="custom">Personalizado</option><option value="fixed">Valor fixo</option>
    </select></label>
    <label>Estoque mínimo do sorteio<input name="stockMinimum" inputMode="numeric" pattern="[0-9]{1,10}" defaultValue={stockPresets.common.minimum} onChange={edited} /></label>
    <label>Valor mais comum do sorteio<input name="stockMode" inputMode="numeric" pattern="[0-9]{1,10}" defaultValue={stockPresets.common.mode} onChange={edited} /></label>
    <label>Estoque máximo do sorteio<input name="stockMaximum" inputMode="numeric" pattern="[0-9]{1,10}" defaultValue={stockPresets.common.maximum} onChange={edited} /></label>
    <details><summary>Forma do sorteio e mistura de faixas (opcional)</summary>
      <label>Curva em volta do valor mais comum<select name="stockCurve" defaultValue="" onChange={edited}><option value="">Reta: triangular, ou igual para todos se não houver valor mais comum</option>
        <option value="1">Normal</option><option value="2">Lognormal</option></select></label>
      <label>Desvio da curva<input name="stockSpread" inputMode="numeric" pattern="[0-9]{1,10}" onChange={edited} /></label>
      <p className="muted">Na normal, o desvio é em pontos de estoque. Na lognormal, é em porcentagem do valor mais comum: 100 espalha da metade ao dobro, com cauda longa para cima, e o mínimo da faixa precisa ser pelo menos 1. As duas param nas pontas da faixa.</p>
      <label>Outras faixas misturadas (mínimo;mais comum;máximo;peso)<textarea name="stockOthers" rows={3} placeholder="20000;25000;40000;1" onChange={edited} /></label>
      <label>Peso da faixa principal na mistura<input name="stockWeight" inputMode="numeric" pattern="[0-9]{1,7}" onChange={edited} /></label>
      <p className="muted">Até três linhas. Cada NPC sorteia de qual faixa vem, pelo peso, e depois o valor dentro dela. Com peso 9 na principal e 1 na outra, um em cada dez vem da outra, em média.</p>
    </details>
    <label>Estoque de Energy fixo<input name="energyStock" type="number" min="0" max="1000000000" step="any" defaultValue="10000" required /></label>
    <p className="muted">As faixas são experimentais e editáveis. Os valores perto do mais comum saem mais; sem ele, todo inteiro da faixa tem a mesma chance. O valor fixo só vale com os três campos do sorteio vazios. A faixa não muda com o nível, e regenerar atributos, perícias ou maestrias não sorteia o estoque de novo.</p>
  </fieldset>;
}
