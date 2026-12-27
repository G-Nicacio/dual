import { useEffect, useState } from 'react';
import { api } from './api';
import { conventionalMasteries } from './generationReview';
import type { Command, Mesa } from './mesa';
import { parseReference, powerNames, type PowerForm, type PowerReference } from './powerReading';
import { byArea, gapNames, matchesCharacterPower, matchesStarterPower, powerIndexText, shareable, shareText, validOwnPower, type CharacterPower, type OwnPower, type SheetPowerReport, type StarterPower } from './sheetPower';

const attributes = ['Força', 'Velocidade', 'Constituição', 'Precisão', 'Inteligência', 'Vontade'];
const rule = 'Cada área é comparada com uma ficha de referência que divide os pontos por igual, sem equipamento. 100 é igualar a referência. Não há nota final, nem ligação com o nível de ameaça da história.';
const blank: PowerForm = { level: '', potential: '1', stock: '10000' };

function Reference({ form, change }: { form: PowerForm; change: (part: Partial<PowerForm>) => void }) {
  return <>
    <label>Nível da ficha de referência<input inputMode="numeric" maxLength={2} value={form.level} onChange={e => change({ level: e.target.value })} /></label>
    <label>Potencial da ficha de referência<input inputMode="decimal" maxLength={7} value={form.potential} onChange={e => change({ potential: e.target.value })} /></label>
    <label>Estoque da ficha de referência<input inputMode="numeric" maxLength={10} value={form.stock} onChange={e => change({ stock: e.target.value })} /></label>
  </>;
}
// A referência é sempre digitada inteira: aqui não há receita para completar o que falta.
function complete(form: PowerForm): PowerReference | string {
  const parsed = parseReference(form);
  return typeof parsed === 'string' ? parsed : parsed.reference ?? 'Escolha o nível da ficha de referência.';
}

function Report({ label, rows: given }: { label: string; rows: { key: string; name: string; report: SheetPowerReport }[] }) {
  const [area, setArea] = useState('');
  const rows = area === '' ? given : byArea(given, Number(area));
  return <>
    {given.length > 1 && <label>Ordem das linhas<select value={area} onChange={e => setArea(e.target.value)}><option value="">Ordem dos candidatos</option>{powerNames.map((name, index) => <option key={name} value={index}>Maior índice em {name}</option>)}</select></label>}
    <div className="table-review generation-comparison" tabIndex={0} role="region" aria-label={label}><table>
      <thead><tr><th scope="col">Personagem</th>{powerNames.map(name => <th scope="col" key={name}>{name}</th>)}</tr></thead>
      <tbody>{rows.map(({ key, name, report }) => <tr key={key}>
        <th scope="row">{name}<br /><small>{attributes[report.attribute]}{report.mastery ? `, ${conventionalMasteries[report.mastery] ?? 'maestria sobrenatural'}` : ', sem maestria'}</small></th>
        {report.dimensions.map(item => <td key={item.measure}>{powerIndexText(item)}<br /><small>{shareText(item)}</small></td>)}
      </tr>)}</tbody></table></div>
    {rows.filter(row => row.report.gaps.length > 0).map(row => <p key={row.key} role="note">{row.name}: não entram na conta {row.report.gaps.map(gap => gapNames[gap]).join('; ')}. O poder real pode ser maior.</p>)}
    <p className="muted">A parte de cada fonte é somada nesta ordem: ficha, talentos, proteção e cibernética. Controle, suporte, autoridade sobre as regras e as outras áreas ainda não têm conta.</p>
  </>;
}

// Só leitura. Quem usa dá uma chave por preparação.
export function StarterPowerPanel({ path, seal, selection, candidates, disabled }: { path: string; seal: string; selection: object; candidates: { slot: number; name: string }[]; disabled: boolean }) {
  const [form, setForm] = useState(blank), [busy, setBusy] = useState(false), [error, setError] = useState(''), [reading, setReading] = useState<StarterPower | null>(null);
  const change = (part: Partial<PowerForm>) => { setReading(null); setError(''); setForm(old => ({ ...old, ...part })); };
  async function measure() {
    if (busy || disabled) return;
    const reference = complete(form); setReading(null);
    if (typeof reference === 'string') { setError(reference); return; }
    setBusy(true); setError('');
    try {
      const value = await api<StarterPower>(`${path}/starter-power`, { seal, selection, reference });
      if (!matchesStarterPower(value, seal, candidates.map(row => row.slot), reference)) throw new Error('A resposta não corresponde a estas fichas. Nada foi mostrado.');
      setReading(value);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível ler o poder.'); }
    finally { setBusy(false); }
  }
  return <section aria-label="Índice de Poder das fichas completas"><h5>Índice de Poder das fichas completas (experimental)</h5><p className="muted">{rule} Aqui entram os talentos e os números de combate da armadura e do escudo.</p>
    <form onSubmit={e => { e.preventDefault(); void measure(); }}><fieldset disabled={busy || disabled}><legend>Ficha de referência das fichas completas</legend>
      <Reference form={form} change={change} /><button type="submit">{busy ? 'Calculando…' : 'Ler o poder das fichas'}</button></fieldset></form>
    {error && <p className="error" role="alert">{error}</p>}
    {reading && <Report label="Poder das fichas completas" rows={reading.candidates.map(row => ({ key: String(row.slot), name: row.name, report: row.report }))} />}
  </section>;
}

// Personagem que já existe. O mestre lê tudo e decide quem vê o próprio índice; o jogador vê só o que foi liberado.
export function CharacterPowerPanel({ mesa, character, busy, command }: { mesa: Mesa; character: { id: string; name: string }; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> }) {
  return mesa.isGameMaster ? <MasterPower mesa={mesa} character={character} busy={busy} command={command} /> : <OwnPowerPanel mesa={mesa} character={character} />;
}

function MasterPower({ mesa, character, busy, command }: { mesa: Mesa; character: { id: string; name: string }; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> }) {
  const [form, setForm] = useState(blank), [waiting, setWaiting] = useState(false), [error, setError] = useState(''), [user, setUser] = useState('');
  const [read, setRead] = useState<CharacterPower | null>(null);
  // A leitura vale para a revisão em que foi feita: qualquer mudança na campanha pede outra.
  const reading = read?.campaignRevision === mesa.revision ? read : null;
  const change = (part: Partial<PowerForm>) => { setRead(null); setError(''); setForm(old => ({ ...old, ...part })); };
  async function measure() {
    if (waiting) return;
    const reference = complete(form); setRead(null);
    if (typeof reference === 'string') { setError(reference); return; }
    setWaiting(true); setError('');
    try {
      const value = await api<CharacterPower>(`/api/campaigns/${mesa.id}/characters/${character.id}/power`, reference);
      if (!matchesCharacterPower(value, character.id, reference)) throw new Error('A resposta não corresponde a esta ficha. Nada foi mostrado.');
      setRead(value);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível ler o poder.'); }
    finally { setWaiting(false); }
  }
  const players = mesa.members.filter(member => member.role === 0), granted = reading?.grants.includes(user) ?? false;
  return <details><summary>Índice de Poder por área (experimental)</summary><p className="muted">{rule}</p>
    <form onSubmit={e => { e.preventDefault(); void measure(); }}><fieldset disabled={waiting || busy}><legend>Ficha de referência</legend>
      <Reference form={form} change={change} /><button type="submit">{waiting ? 'Calculando…' : 'Ler o poder desta ficha'}</button></fieldset></form>
    {error && <p className="error" role="alert">{error}</p>}
    {reading && <><Report label={`Poder de ${character.name}`} rows={[{ key: character.id, name: character.name, report: reading.report }]} />
      {!shareable(reading.reference) ? <p className="muted">Para liberar a leitura a um jogador, use Potencial 1 e estoque 10.000 na referência, em qualquer nível de 1 a 10.</p>
        : <form onSubmit={e => { e.preventDefault(); void command({ action: 25, targetId: character.id, userId: user, reason: granted ? 'Índice próprio recolhido pelo mestre' : 'Índice próprio liberado pelo mestre', powerIndexDisclosure: { profileFingerprint: reading.fingerprint, enabled: !granted } }, mesa.revision!); }}>
          <h4>Deixar o jogador ver o próprio índice</h4><p className="muted">Ele vê só o índice desta ficha nesta régua, sem valores, fontes ou avisos. Funciona para quem controla a ficha e vale até você recolher. O índice de Energy pode dar pista do estoque dele.</p>
          <label>Jogador que verá o índice<select value={user} onChange={e => setUser(e.target.value)} required><option value="">Selecione</option>{players.map(member => <option key={member.userId} value={member.userId}>{member.displayName}{reading.grants.includes(member.userId) ? ' (liberado)' : ''}</option>)}</select></label>
          <button disabled={busy || !user}>{granted ? 'Recolher o índice' : 'Liberar o índice'}</button></form>}</>}
  </details>;
}

function OwnPowerPanel({ mesa, character }: { mesa: Mesa; character: { id: string; name: string } }) {
  const [rows, setRows] = useState<OwnPower[]>([]);
  // Refaz quando a campanha muda: ficha nova, índice novo; liberação recolhida, índice some.
  useEffect(() => {
    let live = true;
    void api<OwnPower[]>(`/api/campaigns/${mesa.id}/characters/${character.id}/own-power`).then(value => { if (live) setRows(validOwnPower(value, character.id) ? value : []); }).catch(() => { if (live) setRows([]); });
    return () => { live = false; };
  }, [mesa, character.id]);
  if (rows.length === 0) return null;
  return <section aria-label="Seu Índice de Poder"><h3>Seu Índice de Poder (experimental)</h3><p className="muted">{rule}</p>
    <div className="table-review generation-comparison" tabIndex={0} role="region" aria-label="Índice liberado pelo mestre"><table>
      <thead><tr><th scope="col">Referência</th>{powerNames.map(name => <th scope="col" key={name}>{name}</th>)}</tr></thead>
      <tbody>{rows.map(row => <tr key={row.reference.level}><th scope="row">Nível {row.reference.level}</th>{row.dimensions.map(item => <td key={item.measure}>{item.index === undefined ? 'sem conta' : powerIndexText(item)}</td>)}</tr>)}</tbody></table></div></section>;
}
