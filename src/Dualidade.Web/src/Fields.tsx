import { useState, type ReactNode } from 'react';

// Número em edição pode ficar vazio; quem usa decide o que fazer com o campo sem valor.
export function NumberField({ label, value, set, min, step = 'any', required = false }: { label: string; value?: number; set: (value: number | undefined) => void; min?: number; step?: number | 'any'; required?: boolean }) {
  return <label>{label}<input type="number" min={min} step={step} required={required} value={value ?? ''} onChange={e => set(e.target.value === '' ? undefined : Number(e.target.value))} /></label>;
}
export function TextField({ label, value, set, required = false, max = 100, placeholder, list }: { label: string; value?: string; set: (value: string) => void; required?: boolean; max?: number; placeholder?: string; list?: string }) {
  return <label>{label}<input value={value ?? ''} maxLength={max} required={required} placeholder={placeholder} list={list} autoComplete="off" onChange={e => set(e.target.value)} /></label>;
}
export function Check({ label, value, set }: { label: string; value?: boolean; set: (value: boolean) => void }) {
  return <label className="checkbox"><input type="checkbox" checked={value ?? false} onChange={e => set(e.target.checked)} />{label}</label>;
}
export function Choice({ label, value, set, options }: { label: string; value?: string | number; set: (value: string) => void; options: [string | number, string][] }) {
  return <label>{label}<select aria-label={label} value={value ?? ''} onChange={e => set(e.target.value)}>{options.map(([id, name]) => <option key={id} value={id}>{name}</option>)}</select></label>;
}
// O texto e o formulário mostram o mesmo rascunho. Enquanto o JSON digitado não fecha, o formulário fica no último que valeu.
export function useDraft<T>(initial: T, read: (text: string) => T | null) {
  const [draft, setDraft] = useState(initial); const [text, setText] = useState<string | null>(null);
  return { draft, broken: text !== null && read(text) === null, text: text ?? (draft === null ? '' : JSON.stringify(draft, null, 2)),
    set: (next: T) => { setText(null); setDraft(next); }, type: (next: string) => { setText(next); const value = read(next); if (value !== null) setDraft(value); } };
}
export function Advanced({ label, text, type, rows = 15, children }: { label: string; text: string; type: (text: string) => void; rows?: number; children?: ReactNode }) {
  return <details><summary>Modo avançado</summary><p className="muted">É o mesmo rascunho do formulário, em JSON. Mudou aqui, muda lá.</p>{children}
    <label>{label}<textarea value={text} onChange={e => type(e.target.value)} rows={rows} spellCheck={false} /></label></details>;
}
