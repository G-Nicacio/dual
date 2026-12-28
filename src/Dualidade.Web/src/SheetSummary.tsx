import { Gauge } from './Brand';
import type { Sheet } from './mesa';

const attributes = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const percent = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const reserves = [['attributes', 'Atributos'], ['skills', 'Perícias'], ['masteries', 'Maestrias'], ['talents', 'Talentos']] as const;

// Um leitor só para a ficha do personagem e para a preparada pelo gerador: as duas chegam da mesma projeção do servidor.
export type SummarySheet = Pick<Sheet, 'budget' | 'spent' | 'attributes' | 'skills' | 'masteries' | 'talentSkillBonuses' | 'hpMaximum' | 'currentHp' | 'currentEnergy'>;

export const attributeText = (item: SummarySheet['attributes'][number]) => item.available === false ? `${attributes[item.kind]} · INDISPONÍVEL · contribuição omitida`
  : `${attributes[item.kind]} · base ${item.base} · efetivo ${item.effective} · MOD ${item.modifier}`;
export const skillText = (name: string, item: SummarySheet['skills'][number], talent?: number) =>
  `${name}${item.externalBonus !== 0 ? ` (bônus ${item.externalBonus})` : ''}${talent ? ` (talento +${talent})` : ''}`;
export const masteryProgress = (item: SummarySheet['masteries'][number]) => `rank ${item.rank}, ${item.rank === 5 ? 'MAX' : `progresso ${percent.format(item.learningPercent ?? 0)}%`}`;

export function SheetResources({ sheet }: { sheet: SummarySheet }) {
  return <div className="resource-summary"><p>HP atual: <strong>{sheet.currentHp ?? 'não informado'}</strong> / {sheet.hpMaximum}<Gauge value={sheet.currentHp} maximum={sheet.hpMaximum} /></p><p>Saldo atual de Energy: <strong>{sheet.currentEnergy ?? 'não informado'}</strong></p></div>;
}

export function SheetBudgetTable({ sheet }: { sheet: SummarySheet }) {
  return <table><caption>Orçamento e pontos utilizados</caption><thead><tr><th>Reserva</th><th>Total</th><th>Usado</th><th>Disponível</th></tr></thead>
    <tbody>{reserves.map(([key, name]) => <tr key={key}><th>{name}</th><td>{sheet.budget[key]}</td><td>{sheet.spent[key]}</td>
      <td>{key === 'masteries' ? Math.max(0, sheet.budget[key] - sheet.spent[key]) : sheet.budget[key] - sheet.spent[key]}</td></tr>)}</tbody></table>;
}

// A ficha inteira só para leitura. Na ficha do personagem, atributos e perícias são os próprios campos de distribuição.
export function SheetSummary({ sheet, skillNames, masteryNames }: { sheet: SummarySheet; skillNames: Record<string, string>; masteryNames: Record<string, string> }) {
  return <><SheetResources sheet={sheet} /><SheetBudgetTable sheet={sheet} />
    <ul aria-label="Atributos da ficha">{sheet.attributes.map(item => <li key={item.kind}>{attributeText(item)}</li>)}</ul>
    <ul aria-label="Perícias da ficha">{sheet.skills.map(item => <li key={item.id}>{skillText(skillNames[item.id] ?? item.id, item, sheet.talentSkillBonuses?.[item.id])}: {item.points}</li>)}</ul>
    <ul aria-label="Maestrias da ficha">{sheet.masteries.map(item => <li key={item.groupId}>{masteryNames[item.groupId] ?? item.groupId}: {masteryProgress(item)}</li>)}</ul></>;
}
