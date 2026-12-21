// Avaliação documental reservada. Não produz DTO importável nem aprovação.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { inventory } from './catalog-inventory.mjs';
import { extractDocumentary, applyPrecedence, revisionIdentity } from './l11-documentary-extraction.mjs';

const expected = 'c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a';
const hash = bytes => createHash('sha256').update(bytes).digest('hex');
const recovered = value => ({ state: 'recovered_text_requires_adaptation', value });
const unknown = reason => ({ state: 'unknown', reason });
const revisions = {
    DM03: ['docs/decisions/0017-l04-c1-especializacoes.md', 'Dano por proximidade; desconto vital histórico superado.'],
    DM04: ['docs/decisions/0017-l04-c1-especializacoes.md', 'Conferir composição/referência/limite vigentes do L04, sem reutilizar números históricos.'],
    CJ05: ['docs/l03-auditoria.md', 'Conferir ação de recitação e Conjurador Polifônico vigentes; texto antigo não habilita executor.'],
    DV10: ['docs/l06-qa-relatorio.md', 'Duração Trwanie tem contrato posterior; composição deste talento exige seleção autoral.'],
    DV11: ['docs/l09-qa-final-relatorio.md', 'Doskonałość tem contrato posterior; não importar sobretaxa histórica como regra vigente.'],
    DV12: ['docs/l09-qa-final-relatorio.md', 'Amplificação é por parâmetro individual; não multiplicar toda definição.'],
    DM05: ['docs/l07-qa-relatorio.md', 'Regeneração especializada tem contrato posterior; aprovação genérica não autoriza este talento.']
};

export function assess(history, index) {
    if (hash(history) !== expected) throw Error('Edição original divergente');
    const text = new TextDecoder('utf-8', { fatal: true }).decode(history);
    const lines = text.split(/\r\n|\n|\r/);
    const original = inventory(text, index);
    const requirementClass = token => token === 'Sobrenatural'
        ? { category: 'predicate_representable', representation: 'TalentRequirementKind.CharacterClass', remaining: 'Classe histórica autoritativa; não conceder classe pelo requisito.' }
        : { category: 'known_capability_reference', representation: 'TalentRequirementKind.LearnedCapability', remaining: 'Vincular identidade/revisão real e provar aprendizado/acesso; texto não autoriza.' };
    const records = [...original.talents.map(t => ({ ...t, category: t.id.replace(/\d/g, ''), kind: 'talent' })),
        ...original.vox.map(v => ({ ...v, category: `vox-grade-${v.degree}`, kind: 'vox' }))].map(entry => {
        const start = entry.sourceLine - 1;
        let end = start + 1;
        if (entry.sourceKind === 'section') {
            while (end < 51564 && !/^#{1,2} /.test(lines[end])) end++;
        }
        const raw = lines.slice(start, end).join('\n');
        const cells = lines[start].split('|').slice(1, -1).map(x => x.trim());
        const body = entry.kind === 'talent' ? cells[2] : entry.sourceKind === 'table' ? cells[3] : raw;
        const reference = `C${start + 1}–${end}`;
        const descriptive = entry.kind === 'vox' && entry.sourceKind === 'table' ? cells[2] + '\n' + body : body;
        let fields = extractDocumentary(descriptive, reference);
        fields.effect.evidence = [{ reference, excerpt: body, state: 'historical_unapproved', adaptation: 'typed_adaptation_pending' }];
        if (entry.kind === 'vox') {
            const common = value => ({ state: 'recovered_text_requires_adaptation', evidence: [{ reference: 'C51012–51055', excerpt: value, state: 'historical_unapproved', adaptation: 'typed_adaptation_pending' }] });
            if (fields.action.state === 'unknown') fields.action = common(lines.slice(51011,51055).find(line => line.includes('**Ativação:**')));
            fields.cost = fields.cost.state === 'unknown' ? common(lines.slice(51011,51055).find(line => line.startsWith('| ' + (entry.degree === 0 ? 'Truques' : entry.degree) + ' |'))) : fields.cost;
            if (fields.duration.state === 'unknown') fields.duration = common(lines.slice(51011,51055).find(line => line.includes('**Duração:**')));
        }
        const decision = revisions[entry.id];
        const term = entry.id === 'DM03' || entry.id === 'DM04' || entry.id === 'CJ05' ? entry.id
            : entry.id === 'DV10' ? 'Trwanie' : entry.id === 'DM05' ? 'regenera' : 'Doskona';
        const decisionLines = decision ? readFileSync(decision[0], 'utf8').split(/\r?\n/) : [];
        const decisionLine = decisionLines.findIndex(line => !line.startsWith('#') && line.toLowerCase().includes(term.toLowerCase()));
        const override = decision ? [decision[0] + (decisionLine >= 0 ? '#L' + (decisionLine + 1) : ''), decision[1], decisionLine >= 0 ? decisionLines[decisionLine] : null] : null;
        fields = applyPrecedence(fields, entry.id, override);
        const missing = Object.entries(fields).filter(([, value]) => value.state === 'unknown').map(([field]) => field);
        const review = {
            ...entry, ...revisionIdentity(expected, entry.kind === 'vox' ? lines[51013] : null, entry.kind === 'vox' ? 'C51014' : null), documentaryFingerprint: hash(raw), source: { sha256: expected, reference: `C${start + 1}–${end}`, raw },
            currentAuthorDecision: override ? { reference: override[0], note: override[1], scope: 'mechanic_only_not_definition_approval' } : unknown('D01: seleção individual não comprovada.'),
            experimentalBaseline: { state: 'historical_unapproved', reference, excerpt: raw, approval: 'Seleção de playtest (decisão D01) adiada; não é o talento D01.' },
            requirements: entry.kind === 'talent' ? { state: 'recovered_text_requires_adaptation', evidence: [{ reference, excerpt: entry.requirements, state: 'historical_unapproved' }] } : { state: 'recovered_text_requires_adaptation', evidence: [{ reference: 'C51012–51055', excerpt: lines.slice(51011,51055).find(line => line.startsWith('| ' + (entry.degree === 0 ? 'Truques' : entry.degree) + ' |')), state: 'historical_unapproved' }] },
            dependencies: entry.talentPrerequisites ?? [],
            nonIdRequirements: (entry.otherPrerequisites ?? []).map(token => ({ token, ...requirementClass(token) })),
            fields, executor: unknown('Ausente vínculo de todos os parâmetros a um executor testado desta definição.'),
            testEvidence: { state: 'not_definition_evidence', reference: 'docs/fase-08-matriz-integrada.md', note: 'Testes genéricos/fixtures não homologam este registro.' },
            missingFields: missing,
            conflicts: override ? [override[1]] : [],
            classifications: ['source_recovered', 'awaiting_author_selection', 'awaiting_typed_adaptation', ...(override ? ['historical_revision_requires_precedence'] : []),
                ...(/mestre|narrativ|compatíve|conceitu|conhecid|escolhid/i.test(body) ? ['arbitration_dependency_to_review'] : [])],
            nextAction: `${entry.kind}:${entry.id} (${reference}): preservar dados explícitos de ${Object.entries(fields).filter(([,v]) => v.state !== 'unknown').map(([k]) => k).join(', ')}; esclarecer apenas ${missing.join(', ') || 'a seleção de baseline e revisão'}; ${override ? 'aplicar precedência específica antes de adaptar' : 'decisão D01 de seleção de playtest continua adiada'}.`,
            gates: { ...entry.gates, sourceRecovered: 'evidenced' }
        };
        return review;
    });
    const groups = new Map();
    for (const r of records) {
        const key = r.name.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();
        groups.set(key, [...groups.get(key) ?? [], `${r.kind}:${r.id}`]);
    }
    const documentaryStates = {};
    for (const r of records) for (const v of Object.values(r.fields)) documentaryStates[v.state] = (documentaryStates[v.state] ?? 0) + 1;
    return { documentaryStates, stateCountUnit: 'documentary_fields_not_approved_definitions', schemaVersion: 2, visibility: 'master_only_private_documentary', sourceSha256: expected,
        summary: { ...original.summary, recovered: records.length, confirmedDefinitionRules: 0, approvedDefinitionBaselines: 0,
            completeTypedDefinitions: 0, definitionExecutorEvidence: 0, eligibilityConfirmed: 0,
            explicitHistoricalPrecedence: records.filter(r => r.conflicts.length).length },
        applicability: 'unknown não significa inaplicável; recovered_text não significa parâmetro aprovado. Nenhum campo foi zerado para completar lacunas.',
        duplicateNames: [...groups.values()].filter(ids => ids.length > 1),
        semanticDuplicateAssessment: 'Nomes iguais são candidatos, não prova de equivalência; semântica narrativa não é unificada automaticamente.',
        records };
}

if (process.argv[1] && resolve(process.argv[1]) === resolve(fileURLToPath(import.meta.url))) {
    const [, , historyPath, indexPath, output] = process.argv;
    if (!historyPath || !indexPath || !output || !resolve(output).startsWith(resolve('.tools') + sep)) throw Error('Saída deve estar em .tools/ (reservado)');
    const report = assess(readFileSync(historyPath), readFileSync(indexPath, 'utf8'));
    mkdirSync(resolve(output, '..'), { recursive: true });
    writeFileSync(output, JSON.stringify(report, null, 2) + '\n');
    console.log(JSON.stringify(report.summary));
}
