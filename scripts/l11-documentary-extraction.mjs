// Extração documental limitada a marcadores explícitos. Nunca produz regras executáveis.
export function revisionIdentity(sourceHash, authorEdition = null, reference = null) {
    return { revision: 'documentary-source-sha256:' + sourceHash,
        authorRevision: authorEdition === null ? { state: 'unknown', reason: 'Sem edição autoral explícita universal.' }
            : { state: 'recovered_text_requires_adaptation', evidence: [{ reference, excerpt: authorEdition, state: 'historical_unapproved' }] } };
}
const labels = { ativação: 'action', ação: 'action', alcance: 'range', alvo: 'target', duração: 'duration', resistência: 'dispute', manutenção: 'cost', custo: 'cost', recarga: 'recharge' };
const patterns = {
    action: /ação (?:bônus|principal|de movimento|livre)|\breaç(?:ão|ões)\b/iu,
    range: /\b\d+(?:[.,]\d+)?\s*(?:km|m|metros)\b|\btoque\b/iu,
    target: /\balvo\b|\b(?:uma?|duas?|três|\d+) (?:criaturas?|existências?|adversários?|aliados?|objetos?|inimigos?)\b/iu,
    duration: /\b(?:naquele|neste|nesse|no mesmo|próximo) turno\b|\b(?:um|uma|duas|dois|três|\d+)\s*(?:rodadas?|turnos?|segundos?|minutos?|horas?)\b|\bsustentad[oa]\b/iu,
    maintenance: /\bmanutenção\b/iu,
    trigger: /\b(?:quando|sempre que|ao acertar|ao sofrer|após|antes de|enquanto|se (?:estiver|o|a|errar|acertar|falhar|obtiver|tiver|for))\b/iu,
    useLimit: /\b(?:uma|duas|três|\d+) vez(?:es)? por\b|\bpor (?:turno|rodada)\b/iu,
    recharge: /\bdescanso (?:curto|longo)\b/iu,
    dispute: /\bdisputa\b|\bteste(?:s)? de\b|\bcontra (?:Intuição|Enganação|Reflexos|FOR|CON|VON|INT)\b|\bresistência\b/iu,
    magnitude: /[+−-]\s*\d+|\b\d+(?:[.,]\d+)?\s*%|\b\d+d\d+\b|\b(?:dobr[ao]|metade)\b/iu,
    cost: /\bcusto\b|\bcusta\b|\bgratuit[oa]\b|\bsem (?:custo|consumo)\b|\bmais energia\b/iu,
    composition: /\bacumula\b|\bcumulativ|\bmultiplica|\balém d|\badiciona[il]|\badicionais\b/iu,
    termination: /\b(?:encerra|cessa|termina|desaparece|expira)\b/iu,
    reversal: /\b(?:reverte|retorna ao|restaura|desfaz)\b/iu,
    exceptions: /\b(?:exceto|salvo|não pode|não permite|apenas|somente|desde que)\b/iu
};
export function extractDocumentary(text, reference) {
    const fields = Object.fromEntries(['origin', 'visibility', ...Object.keys(patterns)].map(field => [field,
        { state: 'unknown', reason: `A fonte ${reference} não explicita ${field}; ausência independente do executor.` }]));
    const fact = (excerpt, at = reference) => ({ reference: at, excerpt, state: 'historical_unapproved', adaptation: 'typed_adaptation_pending' });
    const clauses = text.split(/(?<=[.;])\s+|\n/).filter(Boolean);
    for (const [field, pattern] of Object.entries(patterns)) {
        const matches = clauses.filter(clause => pattern.test(clause));
        if (matches.length) fields[field] = { state: field === 'action' && matches.some(c => /\bou\b|não (?:gasta|consome|usa)/iu.test(c)) ? 'ambiguous' : 'recovered_text_requires_adaptation', evidence: matches.map(c => fact(c)) };
    }
    // Tabelas de propriedades são estrutura da fonte, não inferência de linguagem livre.
    for (const row of text.split(/\r?\n/)) {
        const cells = row.split('|').slice(1, -1).map(c => c.trim());
        if (cells.length !== 2) continue;
        const key = cells[0].toLocaleLowerCase('pt-BR');
        const field = labels[key];
        if (!field || !cells[1] || /^[-:]+$/.test(cells[1])) continue;
        fields[field] = { state: /^(?:não se aplica|inaplicável)\.?$/iu.test(cells[1]) ? 'proven_not_applicable' : 'recovered_text_requires_adaptation', evidence: [fact(row)] };
    }
    fields.effect = { state: 'recovered_text_requires_adaptation', evidence: [fact(text)] };
    return fields;
}

export function applyPrecedence(fields, id, decision) {
    if (!decision) return fields;
    const laterDecision = { state: 'confirmed_later_decision', reference: decision[0], note: decision[1], ...(decision[2] ? { sourceExcerpt: decision[2] } : {}), scope: 'mechanic_not_definition_authorization' };
    const result = { ...fields, effect: { ...fields.effect, state: id === 'DM03' ? 'superseded' : 'historical_precedence_review', laterDecision } };
    for (const key of id === 'DM03' ? ['magnitude', 'cost'] : id === 'DM04' ? ['useLimit'] : []) {
        if (fields[key]?.state !== 'unknown') result[key] = { ...fields[key], state: 'superseded', laterDecision };
    }
    return result;
}
