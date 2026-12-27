// Testes rolados pelo servidor. Os números seguem Domain/Checks.cs.
export type CheckRecord = { id: string; at: number; characterId: string; kind: number; skill: string | null; natural: number; total: number; again?: number; difficulty?: number; passed?: boolean; secret?: boolean; opponentId?: string; found?: string };
export const checkCommand = 30;
export const checkKinds = ['Perícia', 'Resistência mental', 'Manter encantamento', 'Ler motivações'];
export const skillLabels: Record<string, string> = { athletics: 'Atletismo', acrobatics: 'Acrobacia', stealth: 'Furtividade', 'sleight-of-hand': 'Prestidigitação',
  reflexes: 'Reflexos', instinct: 'Instinto', perception: 'Percepção', investigation: 'Investigação', insight: 'Intuição', medicine: 'Medicina',
  knowledge: 'Conhecimento', manipulation: 'Manipulação', persuasion: 'Persuasão', deception: 'Enganação', intimidation: 'Intimidação', performance: 'Atuação' };
// Situações que os talentos revisados reconhecem, na ordem do servidor.
export const checkContexts = ['Análise energética', 'Energy detectável', 'Conhecimento de ritual demoníaco', 'Ligar evidências', 'Intuição contra mentira', 'Diagnóstico médico', 'Identidade falsa', 'Intimidação direta', 'Reflexo contra área', 'Condição física',
  'Queda ou empurrão', 'Registros de ritual', 'Condição mental', 'Medo sobrenatural', 'Manipulação mental', 'Recuperação de condição mental', 'Pesquisa de Vox', 'Acrobacia em movimento', 'Interferência de Energy'];

type Form = { kind: number; character: string; skill: string; attribute: string; context: string; against: string; difficulty: string; opponent: string; opponentSkill: string; secret: boolean; implants: boolean };
// Só vai o que o tipo do teste aceita: um campo que sobrou de outra escolha faria o servidor recusar.
export function buildCheck(form: Form, gm: boolean): { change: Record<string, unknown> | null; problem: string } {
  const fail = (problem: string) => ({ change: null, problem }), base = { kind: form.kind, characterId: form.character };
  if (form.kind === 3) return form.opponent ? { change: { ...base, opponentId: form.opponent }, problem: '' } : fail('Escolha de quem ler as motivações.');
  const attribute = form.attribute === '' ? {} : { attribute: Number(form.attribute) }, skill = form.kind === 0 ? { skill: form.skill } : {};
  if (form.kind === 0 && form.skill === 'performance' && form.attribute === '') return fail('Atuação não tem atributo fixo. Escolha um.');
  const own = { ...base, ...skill, ...attribute };
  if (!gm) return { change: own, problem: '' };
  const reserved = { ...(form.context === '' ? {} : { context: Number(form.context) }), ...(form.secret ? { secret: true } : {}), ...(form.kind === 0 && form.implants ? { implants: true } : {}) };
  if (form.against === 'person') return !form.opponent ? fail('Escolha o oponente.') : form.opponentSkill === 'performance' ? fail('O oponente precisa resistir com outra perícia.') : { change: { ...own, ...reserved, opponentId: form.opponent, opponentSkill: form.opponentSkill }, problem: '' };
  const typed = form.difficulty.trim().replace(',', '.');
  if (form.against === 'number' || form.kind !== 0) return /^\d{1,4}(\.\d{1,2})?$/.test(typed) && Number(typed) <= 1000 ? { change: { ...own, ...reserved, difficulty: Number(typed) }, problem: '' } : fail('Informe a dificuldade, de 0 a 1.000.');
  return { change: { ...own, ...reserved }, problem: '' };
}
export function checkText(row: CheckRecord, name: (id: string) => string): string {
  if (row.kind === 3) return `${name(row.characterId)} leu as motivações${row.opponentId ? ` de ${name(row.opponentId)}` : ''}: ${row.found ?? ''}`;
  const what = row.kind === 0 ? skillLabels[row.skill ?? ''] ?? 'Teste' : checkKinds[row.kind];
  const dice = row.again === undefined ? `d20 ${row.natural}` : `d20 ${row.natural} e ${row.again}, vale o maior`;
  return `${name(row.characterId)} · ${what}: ${dice} · total ${row.total}${row.opponentId ? ` contra ${name(row.opponentId)}` : ''}${row.difficulty === undefined ? '' : ` · dificuldade ${row.difficulty}`}${row.passed === undefined ? '' : row.passed ? ' · passou' : ' · falhou'}${row.secret ? ' · secreto' : ''}`;
}
