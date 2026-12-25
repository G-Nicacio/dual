// Documentary checkpoint only; never imports, authorizes or executes talents.
import { readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { readTalentRows } from './catalog-inventory.mjs';

export const sourceHash = 'c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a';
const prefixes = ['DF', 'MB', 'EN', 'CJ', 'MT'];
const expectedIds = prefixes.flatMap(prefix => Array.from({ length: 20 }, (_, i) => `${prefix}${String(i + 1).padStart(2, '0')}`));
const priorityIds = 'DF07 DF08 MB06 MB07 MB08 MB09 MB10 EN06 EN07 EN08 EN09 MT01 MT02 MT03 MT04 MT05'.split(' ');
const baselineIds = 'DF01 DF03 DF06 DF11 DF16 MB01 MB02 MB03 MB16 EN01 EN03 CJ15 CJ16 MT06 MT07 MT08 MT09 MT11 MT12 MT13 MT14 MT16 MT17 MT18'.split(' ');
const sorted = values => [...values].sort().join(',');
const require = (condition, message) => { if (!condition) throw new Error(message); };
export function readAudit() {
    return JSON.parse(readFileSync(new URL('../docs/fase09/mega2-avatar-catalog-audit.json', import.meta.url), 'utf8'));
}

export function validateAudit(audit) {
    require(audit.schema === 'g09-avatar-catalog-audit-v1' && audit.sourceSha256 === sourceHash
        && audit.costSourceLine === 47880 && String(audit.sourceRange) === '47897,48117' && audit.baselineReviewedCount === 24, 'Identidade documental divergente');
    require(Array.isArray(audit.rows) && audit.rows.length === 100 && sorted(audit.rows.map(r => r.id)) === sorted(expectedIds), 'Cobertura documental divergente');
    require(sorted(audit.rows.filter(r => r.status === 'reviewed_baseline').map(r => r.id)) === sorted(baselineIds), 'Baseline revisada divergente');
    require(sorted(audit.rows.filter(r => r.priority === true).map(r => r.id)) === sorted(priorityIds), 'Fila de revisão divergente');
    const byId = new Map(audit.rows.map(r => [r.id, r]));
    const sourceLines = new Set();
    const reconstructed = [];
    for (const row of audit.rows) {
        require(Number.isInteger(row.sourceLine) && row.sourceLine >= 47897 && row.sourceLine <= 48117 && !sourceLines.has(row.sourceLine), 'Linha documental inválida');
        sourceLines.add(row.sourceLine);
        require(row.cost === 1 && typeof row.name === 'string' && row.name.trim() && typeof row.effect === 'string' && row.effect.trim()
            && typeof row.requirements === 'string' && row.requirements.trim() && typeof row.workstream === 'string' && row.workstream.trim(), 'Conteúdo documental inválido');
        require(Object.keys(row).sort().join(',') === 'cost,effect,id,name,otherPrerequisites,priority,requirements,sourceLine,status,talentPrerequisites,workstream', 'Campo documental inesperado');
        require(row.status === 'reviewed_baseline' || row.status === 'documentary_only', 'Promoção indevida');
        require(typeof row.priority === 'boolean' && (row.status === 'reviewed_baseline') === (row.workstream === 'existing_reviewed'), 'Classificação inválida');
        if (row.priority) require(row.status === 'documentary_only' && row.otherPrerequisites.length === 0 && row.talentPrerequisites.every(id => {
            const parent = byId.get(id);
            return parent && (parent.priority || parent.status === 'reviewed_baseline');
        }), 'Fila sem fechamento de requisitos');
        reconstructed.push(`| ${row.id} | ${row.name} | ${row.effect} | ${row.requirements} |`);
    }
    const graph = readTalentRows(reconstructed, 1);
    for (const item of graph) {
        const row = byId.get(item.id);
        require(JSON.stringify(item.talentPrerequisites) === JSON.stringify(row.talentPrerequisites)
            && JSON.stringify(item.otherPrerequisites) === JSON.stringify(row.otherPrerequisites), 'Requisitos documentais divergentes');
    }
    return { total: audit.rows.length, reviewedBaseline: baselineIds.length, documentaryOnly: audit.rows.length - baselineIds.length, priority: priorityIds.length };
}

export function verifySource(audit, bytes) {
    const report = validateAudit(audit);
    require(createHash('sha256').update(bytes).digest('hex') === sourceHash, 'Hash da Fonte C divergente');
    const lines = bytes.toString('utf8').split(/\r\n|\n|\r/);
    require(lines[audit.costSourceLine - 1] === 'Todos custam **1 ponto**, com 4 pontos iniciais e mais 4 por nível adquirido, totalizando 40 no nível 10.', 'Orçamento original divergente');
    const selected = readTalentRows(lines.slice(47896, 48117), 47897);
    require(selected.length === audit.rows.length, 'Contagem da Fonte C divergente');
    for (const row of audit.rows) {
        const match = selected.find(r => r.id === row.id);
        require(match && match.sourceLine === row.sourceLine, `Referência original divergente: ${row.id}`);
        const [id, name, effect, requirements] = lines[row.sourceLine - 1].split('|').slice(1, -1).map(c => c.trim());
        require(id === row.id && name === row.name && effect === row.effect && requirements === row.requirements, `Texto original divergente: ${row.id}`);
    }
    return report;
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
    const source = process.argv[2];
    if (!source) throw new Error('Uso: node scripts/avatar-catalog-audit.mjs <Fonte C original>');
    console.log(JSON.stringify(verifySource(readAudit(), readFileSync(source))));
}
