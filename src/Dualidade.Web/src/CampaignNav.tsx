import { createPortal } from 'react-dom';
import type { Mesa } from './mesa';

// Traços de 20 × 20, só decorativos: o nome da seção está sempre escrito ao lado.
const icons: Record<string, string> = {
  Mesa: 'M3 8h14M5 8v8M15 8v8M10 2l3 3-3 3-3-3Z',
  Fichas: 'M5 2h10v16H5ZM8 13h4M10 9a2 2 0 1 0 0-4 2 2 0 0 0 0 4Z',
  Arena: 'M3 3h14v14H3ZM3 10h14M10 3v14',
  Combate: 'M3 3l11 11M17 3L6 14M12 16l4-4M4 12l4 4M15 15l2 2M5 15l-2 2',
  'Inventário e catálogos': 'M4 7h12v10H4ZM7 7V5a3 3 0 0 1 6 0v2M4 11h12',
  Cibernética: 'M6 6h8v8H6ZM8 6V2M12 6V2M8 18v-4M12 18v-4M6 8H2M6 12H2M18 8h-4M18 12h-4',
  Rituais: 'M10 2c3 3 4 5 4 7a4 4 0 0 1-8 0c0-2 1-4 4-7ZM7 16h6M5 18h10M10 13v3',
  Economia: 'M10 2a8 8 0 1 0 0 16 8 8 0 0 0 0-16ZM10 5l3 5-3 5-3-5Z',
  Registros: 'M4 3h9l3 3v11H4ZM7 8h6M7 11h6M7 14h4',
  Ajuda: 'M10 2a8 8 0 1 0 0 16 8 8 0 0 0 0-16ZM8 8a2 2 0 1 1 2 2v2M10 14v1',
  'Tempo e descanso': 'M5 2h10M5 18h10M6 2c0 5 8 11 8 16M14 2c0 5-8 11-8 16',
  'Gerador de NPCs': 'M10 2l7 4v8l-7 4-7-4V6ZM3 6l7 4 7-4M10 10v8',
  Administração: 'M3 5h8M15 5h2M13 3v4M3 10h2M9 10h8M7 8v4M3 15h8M15 15h2M13 13v4',
};

export function CampaignNav({ mesa, tab, open, startTutorial, rail }: { mesa: Mesa; tab: string; open: (tab: string) => void; startTutorial: () => void; rail: HTMLElement | null }) {
  const gm = mesa.isGameMaster;
  const groups: [string, string[]][] = [
    ['Jogar', ['Mesa', 'Fichas', 'Arena', 'Combate']],
    ['Consultar', ['Inventário e catálogos', ...(gm || mesa.cybernetics ? ['Cibernética'] : []), ...(gm || mesa.rituals ? ['Rituais'] : []), ...(gm || mesa.economy ? ['Economia'] : []), 'Registros', 'Ajuda']],
    ...(gm ? [['Conduzir', ['Tempo e descanso', 'Gerador de NPCs', 'Administração']] as [string, string[]]] : []),
  ];
  const content = <nav className="sections" aria-label="Seções da campanha">
    {groups.map(([label, items]) => <div key={label} className="section-group" data-label={label}>{items.map(item =>
      <button key={item} aria-current={tab === item ? 'page' : undefined} onClick={() => open(item)}>
        <svg viewBox="0 0 20 20" aria-hidden="true" focusable="false"><path d={icons[item]} /></svg>{item}</button>)}</div>)}
    <a href={`/api/campaigns/${mesa.id}/export`} download>Exportar minha visão</a>
    <button className="start-tutorial" onClick={startTutorial}><svg viewBox="0 0 20 20" aria-hidden="true" focusable="false"><path d="M10 5C8 3 5 3 2 4v12c3-1 6-1 8 1 2-2 5-2 8-1V4c-3-1-6-1-8 1ZM10 5v12" /></svg>Tutorial</button>
  </nav>;
  return rail ? createPortal(content, rail) : content;
}
