import { useState } from 'react';

// A marca é o nome do jogo: um disco partido ao meio, e em cada metade um pedaço da outra.
export function Sigil({ className }: { className?: string }) {
  return <svg className={className ? `sigil ${className}` : 'sigil'} viewBox="0 0 64 64" aria-hidden="true" focusable="false">
    <path className="sigil-red" d="M32 2a30 30 0 0 0 0 60Z" /><path className="sigil-pale" d="M32 2a30 30 0 0 1 0 60Z" />
    <path className="sigil-pale" d="M32 20a12 12 0 0 0 0 24Z" /><path className="sigil-red" d="M32 20a12 12 0 0 1 0 24Z" />
  </svg>;
}

export function Brand() {
  return <a className="brand" href="#main"><Sigil /><span>DUALIDADE<span className="studio">Mesa digital</span></span></a>;
}

const key = 'dualidade-tema';
// Preferência só de aparência e só deste navegador. Sem armazenamento disponível, vale até recarregar.
export function useTheme() {
  const [light, setLight] = useState(() => { try { return localStorage.getItem(key) !== 'escuro'; } catch { return true; } });
  return [light, () => {
    setLight(!light);
    try { localStorage.setItem(key, light ? 'escuro' : 'claro'); } catch { /* segue sem guardar */ }
  }] as const;
}

// Quanto resta de um recurso com máximo conhecido. O número escrito ao lado continua sendo a informação.
export function Gauge({ value, maximum }: { value: number | null | undefined; maximum: number | null | undefined }) {
  if (value == null || !maximum || maximum <= 0) return null;
  const share = Math.max(0, Math.min(1, value / maximum));
  return <span className={share <= .25 ? 'gauge low' : 'gauge'} aria-hidden="true"><span style={{ width: `${share * 100}%` }} /></span>;
}
