import { useRef, type ChangeEvent } from 'react';
import { stockPresetOf, stockPresets, type StockPreset } from './stockPresets';

// O preset só preenche os três números; quem vale para a receita são eles. "Personalizado" aparece sozinho quando os números mudam.
export function StockFields() {
  const box = useRef<HTMLFieldSetElement>(null);
  const field = (name: string) => box.current!.querySelector<HTMLInputElement | HTMLSelectElement>(`[name="${name}"]`)!;
  function choose(event: ChangeEvent<HTMLSelectElement>) {
    const value = event.target.value;
    if (value === 'custom') return;
    const preset = value === 'fixed' ? undefined : stockPresets[value as StockPreset];
    field('stockMinimum').value = String(preset?.minimum ?? '');
    field('stockMode').value = String(preset?.mode ?? '');
    field('stockMaximum').value = String(preset?.maximum ?? '');
  }
  function edited() {
    const [minimum, mode, maximum] = ['stockMinimum', 'stockMode', 'stockMaximum'].map(name => field(name).value.trim());
    field('stockPreset').value = minimum || mode || maximum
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
    <label>Estoque de Energy fixo<input name="energyStock" type="number" min="0" max="1000000000" step="any" defaultValue="10000" required /></label>
    <p className="muted">As faixas são experimentais e editáveis. Os valores perto do mais comum saem mais; sem ele, todo inteiro da faixa tem a mesma chance. O valor fixo só vale com os três campos do sorteio vazios. A faixa não muda com o nível, e regenerar atributos, perícias ou maestrias não sorteia o estoque de novo.</p>
  </fieldset>;
}
