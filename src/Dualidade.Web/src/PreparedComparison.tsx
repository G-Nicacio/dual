import { useState } from 'react';
import { comparePrepared, preparedLimit, type PreparedRow, type PreparedSheet } from './sheetComparison';

// Só leitura. Quem usa dá uma chave por preparação: outra ficha integral, outra comparação.
export function PreparedComparison({ sheets, level }: { sheets: PreparedSheet[]; level: number }) {
  const [all, setAll] = useState(false);
  const [chosen, setChosen] = useState(() => sheets.length <= preparedLimit ? sheets.map(sheet => sheet.slot) : []);
  if (sheets.length < 2) return null;
  const comparison = comparePrepared(sheets, chosen, level);
  const title = (slot: number) => `Candidato ${slot + 1} · ${sheets.find(sheet => sheet.slot === slot)?.name}`;
  const table = (name: string, rows: PreparedRow[] | null, missing: string, none: string) => {
    const shown = rows?.filter(row => all || row.differs) ?? [];
    return <section aria-label={name}><h6>{name}</h6>
      {!rows ? <p>{missing}</p> : rows.length === 0 ? <p>{none}</p> : shown.length === 0 ? <p>Tudo igual entre as fichas escolhidas.</p> :
        <div className="table-review generation-comparison" tabIndex={0} role="region" aria-label={`Fichas integrais: ${name.toLowerCase()}`}><table>
          <thead><tr><th scope="col">Propriedade</th>{comparison!.slots.map(slot => <th key={slot} scope="col">{title(slot)}</th>)}</tr></thead>
          <tbody>{shown.map(row => <tr key={row.key}><th scope="row">{row.label}</th>{row.cells.map((cell, index) => <td key={index}>{cell}</td>)}</tr>)}</tbody>
        </table></div>}
    </section>;
  };
  return <details><summary>Comparar fichas integrais lado a lado</summary>
    <p className="muted">Mostra o que já está em cada ficha preparada, na ordem dos candidatos. Não é classificação, e valor maior não quer dizer melhor. As contas de combate ficam à parte, porque dependem do que você digita. Olhar não muda fichas nem o que será confirmado.</p>
    <fieldset><legend>Fichas comparadas (de 2 a {preparedLimit})</legend>
      {sheets.map(sheet => <label key={sheet.slot} className="checkbox"><input type="checkbox" checked={chosen.includes(sheet.slot)}
        onChange={e => setChosen(old => e.target.checked ? [...old, sheet.slot] : old.filter(slot => slot !== sheet.slot))} />{title(sheet.slot)}</label>)}</fieldset>
    {!comparison ? <p role="status">Escolha de 2 a {preparedLimit} fichas. Escolhidas agora: {chosen.length}.</p> : <>
      <label className="checkbox"><input type="checkbox" checked={all} onChange={e => setAll(e.target.checked)} />Mostrar também o que é igual em todas</label>
      {table('Recursos e pontos', comparison.sheet, '', '')}
      {table('Talentos', comparison.talents, '', 'Nenhuma das fichas escolhidas tem talento.')}
      {table('Equipamento', comparison.equipment, 'Estas fichas foram preparadas sem equipamento inicial.', '')}
      {table('Vox', comparison.vox, 'Estas fichas foram preparadas sem Vox inicial, então não há o que comparar.', 'Nenhum Vox aprendido nestas fichas.')}
      {comparison.outside.some(items => items.length > 0) && <div><p>Fora da tabela, para ler na ficha de cada um:</p>
        <ul>{comparison.outside.map((items, index) => items.length > 0 && <li key={comparison.slots[index]}>{title(comparison.slots[index])}: {items.join(', ')}</li>)}</ul></div>}
    </>}
  </details>;
}
