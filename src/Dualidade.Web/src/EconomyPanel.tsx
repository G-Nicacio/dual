import { useState, type ReactNode } from 'react';
import { api, refusal } from './api';
import type { Command, Mesa } from './mesa';
import { act, availabilities, buyers, credits, economyCommand, eventKinds, legalities, modes, parseNumber, parseRows, parseValue, periods, services, showValue, signed, slug, split, transactionKinds, valuations, type Economy, type EconomyValue, type FullEconomy, type Person, type Quote } from './economy';

type Send = (change: Record<string, unknown>, character?: string) => Promise<boolean>;
type Props = { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> };

export function EconomyPanel({ mesa, busy, command }: Props) {
  const economy = mesa.economy, gm = mesa.isGameMaster;
  const revision = (character?: string) => gm ? mesa.revision! : mesa.characters.find(c => c.id === character)!.revision;
  const send: Send = (change, character) => command({ action: economyCommand, targetId: character, economyChange: change }, revision(character));
  if (!economy) return <section className="panel" aria-label="Economia"><h2>Economia</h2>
    <p>Esta campanha ainda não usa a economia global. Ligar cria os sete países, só com a hiperpotência definida, e nada mais: nenhum preço, estoque ou população é inventado.</p>
    {gm && <form onSubmit={e => { e.preventDefault(); const d = new FormData(e.currentTarget); void send({ action: act.enable, id: crypto.randomUUID(), reason: String(d.get('reason')) }); }}>
      <label>Motivo para ligar a economia<input name="reason" required maxLength={1000} /></label><button disabled={busy}>Ligar a economia</button></form>}</section>;
  return <section aria-label="Economia"><h2>Economia</h2><p>Dia {economy.day} da campanha.{economy.full && ` Modo ${modes[economy.full.mode]?.toLowerCase()}, processado até o dia ${economy.full.processedDay}.`}</p>
    {economy.full?.pausedReason && <p role="alert" className="error">A economia parou: {refusal(economy.full.pausedReason)} O tempo da mesa continua. Corrija o cadastro e avance de novo.</p>}
    {economy.people.map(person => <Finances key={person.characterId} mesa={mesa} economy={economy} person={person} busy={busy} send={send} />)}
    <Shop mesa={mesa} economy={economy} busy={busy} send={send} revision={revision} />
    {economy.full && <Master mesa={mesa} economy={economy} full={economy.full} busy={busy} send={send} />}
  </section>;
}

const field = (d: FormData, name: string) => String(d.get(name) ?? '').trim();
const whole = (text: string) => /^\d{1,15}$/.test(text.trim() || '0') ? Number(text.trim() || '0') : null;

function Finances({ mesa, economy, person, busy, send }: { mesa: Mesa; economy: Economy; person: Person; busy: boolean; send: Send }) {
  const [error, setError] = useState(''), name = mesa.characters.find(c => c.id === person.characterId)?.name ?? 'Ficha', id = person.characterId;
  const controls = mesa.isGameMaster || mesa.characters.find(c => c.id === id)?.canControl;
  function submit(e: React.FormEvent<HTMLFormElement>, build: (d: FormData, physical: number, digital: number) => Record<string, unknown> | null) {
    e.preventDefault(); const form = e.currentTarget, d = new FormData(form), physical = whole(field(d, 'physical')), digital = whole(field(d, 'digital')); setError('');
    const change = physical === null || digital === null ? null : build(d, physical, digital);
    if (!change) { setError('Use créditos inteiros, sem centavos.'); return; }
    void send({ characterId: id, reason: field(d, 'reason'), ...change }, id).then(ok => { if (ok) form.reset(); });
  }
  const pockets = <><label>Dinheiro físico<input name="physical" inputMode="numeric" maxLength={15} /></label><label>Saldo digital<input name="digital" inputMode="numeric" maxLength={15} /></label></>;
  const reason = <label>Motivo<input name="reason" required maxLength={1000} /></label>;
  return <article className="panel" aria-label={`Finanças de ${name}`}><h3>{name}</h3>
    <dl><dt>Dinheiro físico</dt><dd>{credits(person.physical)}</dd><dt>Saldo digital</dt><dd>{credits(person.digital)}</dd><dt>Bens com valor conhecido</dt><dd>{credits(person.knownPropertyValue)}{person.propertyValueIncomplete && ' e outros sem valor definido'}</dd>
      <dt>Dívidas</dt><dd>{credits(person.debts.reduce((sum, debt) => sum + debt.balance, 0))}</dd></dl>
    {error && <p role="alert" className="error">{error}</p>}
    <details><summary>Bens de {name}</summary>{person.property.length + person.borrowed.length === 0 ? <p>Nenhum item.</p> : <ul>{[...person.property, ...person.borrowed].map(line => <li key={line.itemId}>{line.name}: {line.value === null ? line.status : `${credits(line.value)}, ${line.status}`}</li>)}</ul>}
      <p className="muted">O valor é o de uma unidade nova no catálogo. Quanto alguém paga depende do comprador e do estado da peça.</p></details>
    {person.debts.length > 0 && <details open><summary>Dívidas de {name}</summary><ul>{person.debts.map(debt => <li key={debt.id}>{debt.creditor}: faltam {credits(debt.balance)} de {credits(debt.principal)}{debt.terms && `. ${debt.terms}`}</li>)}</ul></details>}
    <details><summary>Movimentações de {name}</summary>{person.transactions.length === 0 ? <p>Nenhuma.</p> : <ul>{person.transactions.map(t => <li key={t.id}>Dia {t.day}, {transactionKinds[t.kind]}: {t.physical !== 0 && `${signed(t.physical)} em dinheiro`}{t.physical !== 0 && t.digital !== 0 && ' e '}{t.digital !== 0 && `${signed(t.digital)} no digital`}{t.physical === 0 && t.digital === 0 && 'sem entrada de dinheiro'}. {t.reason}</li>)}</ul>}</details>
    {controls && <details><summary>Mexer no dinheiro de {name}</summary>
      <form aria-label={`Sacar ou depositar de ${name}`} onSubmit={e => submit(e, d => { const amount = whole(field(d, 'amount')); return amount ? { action: act.convert, physical: d.get('way') === 'in' ? -amount : amount, digital: d.get('way') === 'in' ? amount : -amount } : null; })}>
        <label>Operação<select name="way"><option value="out">Sacar</option><option value="in">Depositar</option></select></label><label>Quantia<input name="amount" required inputMode="numeric" maxLength={15} /></label>{reason}<button disabled={busy}>Trocar de bolso</button></form>
      <form aria-label={`Transferir de ${name}`} onSubmit={e => submit(e, (d, physical, digital) => ({ action: act.transfer, counterpartId: field(d, 'to'), physical, digital }))}>
        <label>Transferir para<select name="to" required><option value="">Escolha</option>{mesa.characters.filter(c => c.id !== id).map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>{pockets}{reason}<button disabled={busy}>Transferir</button></form>
      {person.debts.some(debt => debt.balance > 0) && <form aria-label={`Pagar dívida de ${name}`} onSubmit={e => submit(e, (d, physical, digital) => ({ action: act.payDebt, id: field(d, 'debt'), physical, digital }))}>
        <label>Dívida<select name="debt">{person.debts.filter(debt => debt.balance > 0).map(debt => <option key={debt.id} value={debt.id}>{debt.creditor}</option>)}</select></label>{pockets}{reason}<button disabled={busy}>Pagar</button></form>}
      {economy.full && <>
        <form aria-label={`Ajustar carteira de ${name}`} onSubmit={e => submit(e, (d, physical, digital) => { const sign = d.get('way') === 'take' ? -1 : 1; return { action: act.adjustWallet, physical: sign * physical, digital: sign * digital }; })}>
          <label>Ajuste do mestre<select name="way"><option value="give">Entra</option><option value="take">Sai</option></select></label>{pockets}{reason}<button disabled={busy}>Ajustar</button></form>
        <form aria-label={`Registrar dívida de ${name}`} onSubmit={e => submit(e, (d, physical, digital) => { const principal = whole(field(d, 'principal')); return principal ? { action: act.borrow, physical, digital, debt: { id: crypto.randomUUID(), characterId: id, creditor: field(d, 'creditor'), principal, balance: principal, terms: field(d, 'terms') } } : null; })}>
          <label>Credor<input name="creditor" required maxLength={100} /></label><label>Valor devido<input name="principal" required inputMode="numeric" maxLength={15} /></label><label>Condições<input name="terms" maxLength={1000} /></label>
          <p className="muted">Se a dívida trouxe dinheiro, diga quanto entrou. Vazio quer dizer que não entrou nada.</p>{pockets}{reason}<button disabled={busy}>Registrar dívida</button></form></>}
    </details>}
  </article>;
}

function Shop({ mesa, economy, busy, send, revision }: { mesa: Mesa; economy: Economy; busy: boolean; send: Send; revision: (character?: string) => number }) {
  const [draft, setDraft] = useState<{ change: Record<string, unknown>; character: string; quote: Quote; revision: number } | null>(null), [error, setError] = useState(''), [loading, setLoading] = useState(false), [physical, setPhysical] = useState('0');
  const buyersList = economy.people.filter(p => mesa.isGameMaster || mesa.characters.find(c => c.id === p.characterId)?.canControl);
  // A cotação vale para a leitura em que foi feita. Mudou alguma coisa, pede outra.
  const current = draft && draft.revision === revision(draft.character) ? draft : null, selling = current?.change.action === act.sell, wallet = economy.people.find(p => p.characterId === current?.character);
  async function ask(change: Record<string, unknown>, character: string) {
    setError(''); setDraft(null); setLoading(true);
    try {
      const quote = await api<Quote>(`/api/campaigns/${mesa.id}/economy-quote`, { commandId: crypto.randomUUID(), expectedRevision: revision(character), action: economyCommand, targetId: character, economyChange: { reason: 'Cotação', characterId: character, ...change } });
      setDraft({ change, character, quote, revision: revision(character) }); setPhysical(String(change.action === act.sell ? quote.total : split(quote.total, economy.people.find(p => p.characterId === character)?.physical ?? 0).physical));
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível cotar.'); } finally { setLoading(false); }
  }
  function confirm(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault(); if (!current) return; const cash = whole(physical), reason = field(new FormData(e.currentTarget), 'reason');
    if (cash === null || cash > current.quote.total) { setError('O dinheiro físico vai de zero até o total.'); return; }
    void send({ ...current.change, characterId: current.character, expectedTotal: current.quote.total, physical: cash, digital: current.quote.total - cash, reason }, current.character).then(ok => { if (ok) setDraft(null); });
  }
  return <article className="panel" aria-label="Mercado"><h3>Mercado</h3>
    {economy.offers.length === 0 ? <p>{mesa.isGameMaster ? 'Nenhum mercado cadastrado.' : 'O mestre ainda não abriu nenhum mercado.'}</p> : <div className="table-review" tabIndex={0} role="region" aria-label="Ofertas"><table><thead><tr><th scope="col">Item</th><th scope="col">Onde</th><th scope="col">Situação</th><th scope="col">Preço</th></tr></thead>
      <tbody>{economy.offers.map(offer => <tr key={offer.marketId}><th scope="row">{offer.item}</th><td>{offer.market}, {offer.country}, {offer.channel}</td><td>{availabilities[offer.availability]}{offer.legality !== 1 && `, ${legalities[offer.legality]?.toLowerCase()}`}</td><td>{offer.price === null ? refusal(offer.error ?? '') : credits(offer.price)}</td></tr>)}</tbody></table></div>}
    {error && <p role="alert" className="error">{error}</p>}
    {economy.offers.length > 0 && buyersList.length > 0 && <>
      <form aria-label="Cotar compra" onSubmit={e => { e.preventDefault(); const d = new FormData(e.currentTarget), quantity = whole(field(d, 'quantity')); if (!quantity) { setError('Informe a quantidade.'); return; } void ask({ action: act.buy, marketId: field(d, 'market'), quantity }, field(d, 'who')); }}>
        <label>Quem compra<select name="who">{buyersList.map(p => <option key={p.characterId} value={p.characterId}>{mesa.characters.find(c => c.id === p.characterId)?.name}</option>)}</select></label>
        <label>Oferta<select name="market">{economy.offers.map(o => <option key={o.marketId} value={o.marketId}>{o.item}, {o.market}</option>)}</select></label><label>Quantidade<input name="quantity" inputMode="numeric" defaultValue="1" maxLength={6} /></label><button disabled={busy || loading}>Ver preço da compra</button></form>
      {mesa.isGameMaster && <form aria-label="Cotar venda ou reparo" onSubmit={e => {
        e.preventDefault(); const d = new FormData(e.currentTarget), [who, itemId] = field(d, 'item').split('|'), way = field(d, 'way'), kind = Number(field(d, 'kind')), factor = field(d, 'factor') ? parseNumber(field(d, 'factor')) : undefined, restored = parseNumber(field(d, 'restored'));
        if (!who || !itemId || factor === null || way === 'repair' && restored === null) { setError('Escolha a peça e informe números válidos.'); return; }
        void ask({ marketId: field(d, 'market'), itemId, individualFactor: factor, ...(way === 'repair' ? { action: act.repair, service: kind, restored } : { action: act.sell, buyer: kind }) }, who);
      }}><Trade economy={economy} mesa={mesa} /><button disabled={busy || loading}>Ver valor</button></form>}</>}
    {current && <form aria-label="Confirmar negócio" onSubmit={confirm}><p role="status">Total: <strong>{credits(current.quote.total)}</strong>{current.quote.quantity > 1 && `, ${credits(current.quote.unitPrice)} cada`}.</p>
      {mesa.isGameMaster && !current.quote.negotiated && <p className="muted">Base {current.quote.base} × raridade {current.quote.rarity} × marca {current.quote.corporation} × nível de preços {current.quote.priceLevel} × procura {current.quote.scarcity} × legalidade {current.quote.compliance} × transporte {current.quote.logistics}.</p>}
      <label>{selling ? 'Recebe em dinheiro físico' : 'Paga em dinheiro físico'}<input value={physical} inputMode="numeric" maxLength={15} onChange={e => setPhysical(e.target.value)} /></label>
      <p>No digital: {credits(Math.max(0, current.quote.total - (whole(physical) ?? 0)))}.{wallet && ` Tem ${credits(wallet.physical)} em dinheiro e ${credits(wallet.digital)} no digital.`}</p>
      <label>Motivo<input name="reason" required maxLength={1000} /></label><button disabled={busy}>{selling ? 'Confirmar venda' : current.change.action === act.repair ? 'Confirmar reparo' : 'Confirmar compra'}</button><button type="button" onClick={() => setDraft(null)}>Desistir</button></form>}
  </article>;
}

function Trade({ mesa, economy }: { mesa: Mesa; economy: Economy }) {
  const [way, setWay] = useState('sell'), [kind, setKind] = useState('0'), options = way === 'sell' ? buyers : services;
  return <><label>Operação<select name="way" value={way} onChange={e => { setWay(e.target.value); setKind('0'); }}><option value="sell">Vender</option><option value="repair">Reparar</option></select></label>
    <label>Peça<select name="item"><option value="">Escolha</option>{economy.people.flatMap(p => [...p.property, ...way === 'repair' ? p.borrowed : []].map(line => <option key={line.itemId} value={`${p.characterId}|${line.itemId}`}>{line.name}, de {mesa.characters.find(c => c.id === p.characterId)?.name}</option>))}</select></label>
    <label>Mercado de referência<select name="market">{economy.offers.map(o => <option key={o.marketId} value={o.marketId}>{o.item}, {o.market}</option>)}</select></label>
    <label>{way === 'sell' ? 'Comprador' : 'Serviço'}<select name="kind" value={kind} onChange={e => setKind(e.target.value)}>{options.map((text, i) => <option key={text} value={i}>{text}</option>)}</select></label>
    {Number(kind) === options.length - 1 && <label>Fator individual<input name="factor" required inputMode="decimal" /></label>}
    {way === 'repair' && <label>Integridade a recuperar<input name="restored" required inputMode="decimal" /></label>}</>;
}

// ---- Cadastro do mestre ----
type Spec = { name: string; label: string; kind?: 'text' | 'number' | 'value' | 'choice' | 'check' | 'rows'; options?: { value: string; label: string }[]; optional?: boolean; columns?: number };
type Parsed = Record<string, string | number | boolean | null | EconomyValue | { name: string; values: number[] }[]>;

function Editor<T extends { id: string }>({ title, items, name, specs, initial, build, busy, send, extra, fixed }: { title: string; items: T[]; name: (item: T) => string; specs: Spec[]; initial: (item: T) => Record<string, string | boolean>; build: (values: Parsed, id: string, old: T | undefined) => Record<string, unknown>; busy: boolean; send: Send; extra?: (item: T) => ReactNode; fixed?: boolean }) {
  const [chosen, setChosen] = useState(fixed ? items[0]?.id ?? '' : ''), [error, setError] = useState(''), old = items.find(item => item.id === chosen), values = old ? initial(old) : {};
  return <details><summary>{title} ({items.length})</summary>
    <label>{title}: editar<select value={chosen} onChange={e => { setChosen(e.target.value); setError(''); }}>{!fixed && <option value="">Cadastrar novo</option>}{items.map(item => <option key={item.id} value={item.id}>{name(item)}</option>)}</select></label>
    <form key={chosen + JSON.stringify(values)} aria-label={`Cadastro de ${title.toLowerCase()}`} onSubmit={e => {
      e.preventDefault(); const form = e.currentTarget, d = new FormData(form), out: Parsed = {}; setError('');
      for (const spec of specs) {
        const text = field(d, spec.name); let value: Parsed[string];
        if (spec.kind === 'check') value = d.has(spec.name);
        else if (spec.kind === 'value') { value = parseValue(text); if (value === null) { setError(`Confira ${spec.label}.`); return; } }
        else if (spec.kind === 'rows') { value = parseRows(String(d.get(spec.name) ?? ''), spec.columns ?? 1); if (value === null) { setError(`Confira ${spec.label}: uma linha por grupo.`); return; } }
        else if (spec.kind === 'number') { value = text === '' ? null : parseNumber(text); if (value === null && !(text === '' && spec.optional)) { setError(`Confira ${spec.label}.`); return; } }
        else value = text === '' ? null : text;
        out[spec.name] = value;
      }
      const id = old?.id ?? slug(String(out.name ?? '')) + '-' + crypto.randomUUID().slice(0, 4);
      void send({ reason: field(d, 'reason'), ...build(out, id, old) }).then(ok => { if (ok && !old) form.reset(); });
    }}><div className="sheet-grid">{specs.map(spec => spec.kind === 'check' ? <label className="checkbox" key={spec.name}><input type="checkbox" name={spec.name} defaultChecked={Boolean(values[spec.name])} />{spec.label}</label>
      : <label key={spec.name}>{spec.label}{spec.kind === 'choice' ? <select name={spec.name} defaultValue={String(values[spec.name] ?? '')} required={!spec.optional}><option value="">{spec.optional ? 'Nenhum' : 'Escolha'}</option>{spec.options!.map(o => <option key={o.value} value={o.value}>{o.label}</option>)}</select>
        : spec.kind === 'rows' ? <textarea name={spec.name} rows={4} defaultValue={String(values[spec.name] ?? '')} /> : <input name={spec.name} defaultValue={String(values[spec.name] ?? '')} required={!spec.optional && spec.kind !== 'value'} maxLength={1000} inputMode={spec.kind ? 'decimal' : undefined} />}</label>)}</div>
      {error && <p role="alert" className="error">{error}</p>}<label>Motivo<input name="reason" required maxLength={1000} /></label><button disabled={busy}>{old ? 'Salvar mudança' : 'Cadastrar'}</button></form>
    {old && extra?.(old)}</details>;
}

const text = (value: number | string | null | undefined) => value == null ? '' : String(value);
function Master({ mesa, economy, full, busy, send }: { mesa: Mesa; economy: Economy; full: FullEconomy; busy: boolean; send: Send }) {
  const [preview, setPreview] = useState<{ revision: number; value: Economy } | null>(null), [error, setError] = useState('');
  const countries = full.configuration.countries.map(c => ({ value: c.id, label: c.name })), products = full.products ?? [], corporations = full.corporations ?? [], factories = full.factories ?? [], markets = full.markets ?? [], routes = full.routes ?? [], events = full.events ?? [];
  const models = [...new Map((mesa.assets?.models ?? []).map(m => [`${m.id}|${m.version}`, m.name])).entries()].map(([value, label]) => ({ value, label })), productName = (id: string) => { const p = products.find(x => x.id === id); return p ? `${models.find(m => m.value === `${p.modelId}|${p.modelVersion}`)?.label ?? p.modelId}${p.corporationId ? `, ${corporations.find(c => c.id === p.corporationId)?.name}` : ''}` : id; };
  const productOptions = products.map(p => ({ value: p.id, label: productName(p.id) })), list = (names: string[], skip = 0) => names.map((label, i) => ({ value: String(i), label })).slice(skip);
  const names = new Map([...countries.map(c => [c.value, c.label] as const), ...corporations.map(c => [c.id, c.name] as const), ...factories.map(f => [f.id, f.name] as const), ...markets.map(m => [m.id, m.name] as const)]);
  const routeName = (r: { factoryId: string; marketId: string }) => `${names.get(r.factoryId)} para ${names.get(r.marketId)}`, targets = [...names].map(([value, label]) => ({ value, label })).concat(routes.map(r => ({ value: r.id, label: `Rota: ${routeName(r)}` })));
  const remove = (item: { id: string }) => <form onSubmit={e => { e.preventDefault(); void send({ action: act.remove, id: item.id, reason: field(new FormData(e.currentTarget), 'reason') }); }}><label>Motivo da retirada<input name="reason" required maxLength={1000} /></label><button className="quiet" disabled={busy}>Retirar cadastro sem uso</button></form>;
  const shown = preview?.revision === mesa.revision ? preview.value : null, editor = { busy, send };
  async function look() {
    setError(''); setPreview(null);
    try { setPreview({ revision: mesa.revision!, value: await api<Economy>(`/api/campaigns/${mesa.id}/economy-preview`, { commandId: crypto.randomUUID(), expectedRevision: mesa.revision, action: economyCommand, economyChange: { action: act.advance, reason: 'Prévia' } }) }); }
    catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível calcular a prévia.'); }
  }
  return <article className="panel" aria-label="Economia do mestre"><h3>Mundo</h3>
    <p className="muted">Campo vazio quer dizer que ninguém configurou, e um traço quer dizer que não se aplica. Zero é zero de verdade. O mercado só anda sozinho quando tem tudo o que a conta usa.</p>
    <form aria-label="Modo da economia" onSubmit={e => { e.preventDefault(); const d = new FormData(e.currentTarget); void send({ action: act.setMode, mode: Number(field(d, 'mode')), reason: field(d, 'reason') }); }}>
      <label>Modo<select name="mode" key={full.mode} defaultValue={full.mode}>{modes.map((m, i) => <option key={m} value={i}>{m}</option>)}</select></label><label>Motivo<input name="reason" required maxLength={1000} /></label><button disabled={busy}>Trocar modo</button></form>
    {full.processedDay < economy.day && <form aria-label="Avançar economia" onSubmit={e => { e.preventDefault(); void send({ action: act.advance, reason: field(new FormData(e.currentTarget), 'reason') }).then(ok => { if (ok) setPreview(null); }); }}>
      <p>Faltam {economy.day - full.processedDay} dias por processar.{full.mode === 0 && ' No modo manual eles só ficam registrados, sem simulação.'}</p>{full.mode !== 0 && <button type="button" disabled={busy} onClick={() => void look()}>Prévia do avanço</button>}
      {error && <p role="alert" className="error">{error}</p>}{shown && <div role="status"><p>Nada foi gravado ainda. Até o dia {shown.full!.processedDay}:</p><Log full={shown.full!} after={full.processedDay} names={names} /></div>}
      <label>Motivo do avanço<input name="reason" required maxLength={1000} /></label><button disabled={busy || full.mode !== 0 && !shown}>Confirmar avanço da economia</button></form>}
    <Editor title="Países" fixed items={full.configuration.countries} name={c => c.name} {...editor} specs={[{ name: 'name', label: 'Nome do país' }, { name: 'population', label: 'População', kind: 'value' }, { name: 'level', label: 'Nível de preços inicial', kind: 'value' }, { name: 'basket', label: 'Cesta: grupo = peso em %', kind: 'rows' }, { name: 'description', label: 'Descrição', optional: true }]}
      initial={c => ({ name: c.name, population: showValue(c.population), level: showValue(c.initialPriceLevel), basket: (c.basket ?? []).map(w => `${w.group} = ${w.percent}`).join('\n'), description: c.description })}
      build={(v, _, old) => ({ action: act.saveCountry, country: { ...old, name: v.name, population: v.population, initialPriceLevel: v.level, description: v.description ?? '', basket: rows(v.basket).length ? rows(v.basket).map(r => ({ group: r.name, percent: r.values[0] })) : null } })} />
    <Editor title="Custo da cesta" fixed items={full.configuration.countries.filter(c => c.basket)} name={c => c.name} {...editor} specs={[{ name: 'costs', label: 'Grupo = custo de referência; custo atual', kind: 'rows', columns: 2 }]}
      initial={c => ({ costs: (full.indexes?.find(i => i.countryId === c.id)?.costs ?? c.basket!.map(w => ({ group: w.group, reference: 100, current: 100 }))).map(r => `${r.group} = ${r.reference}; ${r.current}`).join('\n') })}
      build={(v, id) => ({ action: act.saveIndex, index: { countryId: id, costs: rows(v.costs).map(r => ({ group: r.name, reference: r.values[0], current: r.values[1] })), link: 1, initialIndex: 1, index: 1, priceLevel: 1 } })}
      extra={c => { const index = full.indexes?.find(i => i.countryId === c.id); return index && <p>Nível de preços {index.priceLevel}, inflação do último mês {index.inflationPercent}%.</p>; }} />
    <Editor title="Corporações" items={corporations} name={c => c.name} {...editor} extra={remove} specs={[{ name: 'name', label: 'Nome da corporação' }, { name: 'minimum', label: 'Índice mínimo', kind: 'number' }, { name: 'maximum', label: 'Índice máximo', kind: 'number' }, { name: 'current', label: 'Índice atual', kind: 'number' }, { name: 'volatility', label: 'Variação por semana', kind: 'number' }, { name: 'trend', label: 'Tendência por semana', kind: 'number' }, { name: 'country', label: 'Sede', kind: 'choice', options: countries, optional: true }, { name: 'stopped', label: 'Índice parado', kind: 'check' }]}
      initial={c => ({ name: c.name, minimum: text(c.index.minimum), maximum: text(c.index.maximum), current: text(c.index.current), volatility: text(c.index.weeklyVolatility), trend: text(c.index.weeklyTrend), country: c.countryId ?? '', stopped: !c.active })}
      build={(v, id) => ({ action: act.saveCorporation, corporation: { id, name: v.name, active: !v.stopped, countryId: v.country, index: { id, minimum: v.minimum, maximum: v.maximum, current: v.current, weeklyVolatility: v.volatility, weeklyTrend: v.trend } } })} />
    <Editor title="Produtos" items={products} name={p => productName(p.id)} {...editor} extra={remove} specs={[{ name: 'model', label: 'Modelo do catálogo', kind: 'choice', options: models }, { name: 'corporation', label: 'Marca', kind: 'choice', options: corporations.map(c => ({ value: c.id, label: c.name })), optional: true }, { name: 'valuation', label: 'Valor', kind: 'choice', options: list(valuations) }, { name: 'base', label: 'Preço antes da raridade (vazio usa o catálogo)', kind: 'number', optional: true }, { name: 'negotiated', label: 'Preço negociado', kind: 'number', optional: true }]}
      initial={p => ({ model: `${p.modelId}|${p.modelVersion}`, corporation: p.corporationId ?? '', valuation: String(p.valuation), base: text(p.basePrice), negotiated: text(p.negotiatedPrice) })}
      build={(v, id, old) => { const [modelId, modelVersion] = String(v.model).split('|'); return { action: act.saveProduct, product: { id: old?.id ?? `produto${id}`, modelId, modelVersion, corporationId: v.corporation, valuation: Number(v.valuation), basePrice: v.base, negotiatedPrice: v.negotiated } }; }} />
    <Editor title="Mercados" items={markets} name={m => m.name} {...editor} specs={[{ name: 'name', label: 'Nome do mercado' }, { name: 'country', label: 'País', kind: 'choice', options: countries }, { name: 'product', label: 'Produto', kind: 'choice', options: productOptions }, { name: 'channel', label: 'Canal' }, { name: 'legality', label: 'Legalidade', kind: 'choice', options: list(legalities) },
      { name: 'stock', label: 'Estoque', kind: 'value' }, { name: 'compliance', label: 'Fator legal', kind: 'value' }, { name: 'logistics', label: 'Fator de transporte', kind: 'value' }, { name: 'scarcity', label: 'Pressão de procura (0,5 a 10)', kind: 'number', optional: true }, { name: 'coverage', label: 'Meses de estoque desejados', kind: 'number', optional: true }, { name: 'reference', label: 'Preço de referência da procura', kind: 'number', optional: true }, { name: 'elasticity', label: 'Elasticidade', kind: 'number' },
      { name: 'population', label: 'Público', kind: 'value' }, { name: 'access', label: 'Fração que pode comprar', kind: 'value' }, { name: 'interest', label: 'Fração interessada', kind: 'value' }, { name: 'frequency', label: 'Compras por pessoa ao mês', kind: 'value' }, { name: 'circumstance', label: 'Fator de circunstância', kind: 'value' }, { name: 'institutional', label: 'Compras de organizações ao mês', kind: 'value' }, { name: 'open', label: 'Aberto aos jogadores', kind: 'check' }, { name: 'clandestine', label: 'Mercado clandestino liberado', kind: 'check' }]}
      initial={m => ({ name: m.name, country: m.countryId, product: m.productId, channel: m.channel, legality: String(m.legality), stock: showValue(m.stock), compliance: showValue(m.compliance), logistics: showValue(m.logistics), scarcity: text(m.scarcity), coverage: text(m.idealCoverageMonths), reference: text(m.referencePrice), elasticity: text(m.elasticity),
        population: showValue(m.demand?.population), access: showValue(m.demand?.access), interest: showValue(m.demand?.interest), frequency: showValue(m.demand?.monthlyFrequency), circumstance: showValue(m.demand?.circumstance), institutional: showValue(m.demand?.institutional), open: m.openToPlayers, clandestine: m.clandestine })}
      build={(v, id, old) => ({ action: act.saveMarket, market: { ...old, id, name: v.name, countryId: v.country, productId: v.product, channel: v.channel, legality: Number(v.legality), stock: v.stock, compliance: v.compliance, logistics: v.logistics, scarcity: v.scarcity, idealCoverageMonths: v.coverage, referencePrice: v.reference, elasticity: v.elasticity, openToPlayers: v.open, clandestine: v.clandestine,
        demand: [v.population, v.access, v.interest, v.frequency, v.circumstance, v.institutional].every(x => (x as EconomyValue).state === 0) ? null : { population: v.population, access: v.access, interest: v.interest, monthlyFrequency: v.frequency, circumstance: v.circumstance, institutional: v.institutional } } })}
      extra={m => <><p>Último mês: vendeu {m.lastSales}, faltaram {m.lastUnmet}.</p>{remove(m)}</>} />
    <Editor title="Fábricas" items={factories} name={f => f.name} {...editor} specs={[{ name: 'name', label: 'Nome da fábrica' }, { name: 'product', label: 'Produto', kind: 'choice', options: productOptions }, { name: 'country', label: 'País', kind: 'choice', options: countries, optional: true }, { name: 'rate', label: 'Produção por mês', kind: 'number' }, { name: 'capacity', label: 'Capacidade por mês', kind: 'number' }, { name: 'restart', label: 'Ritmo de retomada', kind: 'number', optional: true }, { name: 'reserve', label: 'Reserva', kind: 'number' }, { name: 'stopped', label: 'Fábrica parada', kind: 'check' }]}
      initial={f => ({ name: f.name, product: f.productId, country: f.countryId ?? '', rate: text(f.line.monthlyRate), capacity: text(f.line.capacity), restart: text(f.line.restartRate), reserve: text(f.reserve), stopped: !f.line.active })} extra={remove}
      build={(v, id, old) => ({ action: act.saveFactory, factory: { id, name: v.name, productId: v.product, countryId: v.country, reserve: v.reserve, line: { id, active: !v.stopped, monthlyRate: v.rate, capacity: v.capacity, residual: old?.line.residual ?? 0, restartRate: v.restart } } })} />
    <Editor title="Rotas" items={routes} name={routeName} {...editor} extra={remove} specs={[{ name: 'factory', label: 'Fábrica', kind: 'choice', options: factories.map(f => ({ value: f.id, label: f.name })) }, { name: 'market', label: 'Mercado', kind: 'choice', options: markets.map(m => ({ value: m.id, label: m.name })) }, { name: 'percent', label: 'Parte da produção, em %', kind: 'number' }, { name: 'capacity', label: 'Limite por mês', kind: 'number', optional: true }, { name: 'delay', label: 'Dias de viagem', kind: 'number' }, { name: 'closed', label: 'Rota fechada', kind: 'check' }]}
      initial={r => ({ factory: r.factoryId, market: r.marketId, percent: text(r.percent), capacity: text(r.capacity), delay: text(r.delayDays), closed: !r.open })}
      build={(v, id, old) => ({ action: act.saveRoute, route: { id: old?.id ?? `rota${id}`, factoryId: v.factory, marketId: v.market, percent: v.percent, capacity: v.capacity, delayDays: v.delay, open: !v.closed } })} />
    <Editor title="Eventos" items={events} name={e => e.name} {...editor} specs={[{ name: 'name', label: 'Nome do evento' }, { name: 'why', label: 'O que aconteceu' }, { name: 'kind', label: 'O que muda', kind: 'choice', options: list(eventKinds) }, { name: 'target', label: 'Em quem', kind: 'choice', options: targets }, { name: 'start', label: 'Começa no dia', kind: 'number' }, { name: 'end', label: 'Termina no dia', kind: 'number', optional: true }, { name: 'factor', label: 'Multiplica por', kind: 'number' }, { name: 'group', label: 'Grupo da cesta', optional: true }, { name: 'minimum', label: 'Novo índice mínimo', kind: 'number', optional: true }, { name: 'maximum', label: 'Novo índice máximo', kind: 'number', optional: true }]}
      initial={e => ({ name: e.name, why: e.reason, kind: String(e.kind), target: e.targetId, start: text(e.startDay), end: text(e.endDay), factor: text(e.factor) })}
      build={(v, id) => ({ action: act.saveEvent, event: { id, name: v.name, reason: v.why, kind: Number(v.kind), targetId: v.target, startDay: v.start, endDay: v.end, factor: v.factor, group: v.group, minimum: v.minimum, maximum: v.maximum } })}
      extra={e => <form onSubmit={f => { f.preventDefault(); void send({ action: act.endEvent, id: e.id, reason: field(new FormData(f.currentTarget), 'reason') }); }}><label>Motivo do encerramento<input name="reason" required maxLength={1000} /></label><button disabled={busy}>Encerrar evento</button></form>} />
    <details><summary>Equipamento emprestado ({full.loans?.length ?? 0})</summary><p className="muted">Peça de uma organização fica com quem usa, mas não conta como bem da pessoa e não pode ser vendida por ela.</p>
      <ul>{(full.loans ?? []).map(loan => <li key={loan.itemId}>{economy.people.flatMap(p => p.borrowed).find(l => l.itemId === loan.itemId)?.name ?? loan.itemId}, de {loan.owner} <button disabled={busy} onClick={() => void send({ action: act.endLoan, id: loan.itemId, reason: 'Fim do empréstimo' })}>Passou a ser de quem usa</button></li>)}</ul>
      <form aria-label="Registrar empréstimo" onSubmit={e => { e.preventDefault(); const d = new FormData(e.currentTarget); void send({ action: act.saveLoan, loan: { itemId: field(d, 'item'), owner: field(d, 'owner') }, reason: field(d, 'reason') }); }}>
        <label>Peça emprestada<select name="item" required><option value="">Escolha</option>{economy.people.flatMap(p => p.property.map(l => <option key={l.itemId} value={l.itemId}>{l.name}, com {mesa.characters.find(c => c.id === p.characterId)?.name}</option>))}</select></label><label>Dono<input name="owner" required maxLength={100} /></label><label>Motivo<input name="reason" required maxLength={1000} /></label><button disabled={busy}>Registrar empréstimo</button></form></details>
    <details><summary>O que aconteceu na economia</summary><Log full={full} after={-1} names={names} /></details>
  </article>;
}
const rows = (value: Parsed[string]) => value as { name: string; values: number[] }[];

function Log({ full, after, names }: { full: FullEconomy; after: number; names: Map<string, string> }) {
  const list = (full.periods ?? []).filter(p => p.day > after);
  return list.length === 0 ? <p>Nada registrado.</p> : <ul>{list.map(p => <li key={p.id}>Dia {p.day}, {periods[p.period]?.toLowerCase()}: {names.get(p.subject) ?? p.subject}. {p.detail}</li>)}</ul>;
}
