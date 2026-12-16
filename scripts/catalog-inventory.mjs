// Inventário documental L00.1. Não importa definições nem executa regras.
import { readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const talentId = /^[A-Z]{1,2}\d{2}$/;
const lines = text => text.split(/\r\n|\n|\r/);
const cells = line => {
    requireCondition(line.trimEnd().endsWith('|'), 'Tabela sem delimitador final');
    return line.split('|').slice(1, -1).map(cell => cell.trim());
};
const sha256 = bytes => createHash('sha256').update(bytes).digest('hex');
const requireCondition = (condition, message) => { if (!condition) throw new Error(message); };
const expectedTalentCounts = { D: 15, I: 12, A: 12, C: 12, T: 12, DF: 20, MB: 20, EN: 20, CJ: 20, MT: 20, DM: 12, DV: 12, ES: 8 };
const expectedVoxCounts = [14, 14, 16, 20, 12, 10, 5, 4, 6, 6];

function uniqueById(entries, label) {
    const result = new Map();
    for (const entry of entries) {
        requireCondition(!result.has(entry.id), `${label}: ID duplicado ${entry.id}`);
        result.set(entry.id, entry);
    }
    return result;
}

export function validateTalentGraph(entries) {
    const byId = uniqueById(entries, 'Talento');
    const active = new Set();
    const visited = new Set();
    function visit(id) {
        requireCondition(byId.has(id), `Talento: referência ausente ${id}`);
        requireCondition(!active.has(id), `Talento: ciclo em ${id}`);
        if (visited.has(id)) return;
        active.add(id);
        for (const dependency of byId.get(id).talentPrerequisites) visit(dependency);
        active.delete(id);
        visited.add(id);
    }
    for (const id of byId.keys()) visit(id);
}

function gates() {
    return {
        sourceRecovered: 'evidenced',
        authorRule: 'not_evaluated',
        playtestBaseline: 'not_evaluated',
        parametersComplete: 'not_evaluated',
        executorTested: 'not_evaluated',
        eligibilityAndKnowledge: 'not_evaluated',
        automaticUse: 'not_authorized',
        automaticGeneration: 'not_authorized'
    };
}

export function readTalentRows(sourceLines, firstLine) {
    const result = [];
    for (const [offset, line] of sourceLines.entries()) {
        if (!/^\|\s*[A-Z]{1,2}\d{2}\s*\|/.test(line)) continue;
        const [id, name, effect, requirements, ...extra] = cells(line);
        requireCondition(!extra.length && talentId.test(id) && name && effect && requirements, `Talento: linha inválida ${firstLine + offset}`);
        const tokens = requirements === '—' ? [] : requirements.split(',').map(token => token.trim());
        requireCondition(tokens.every(Boolean), `Talento: requisito vazio ${id}`);
        result.push({ id, name, sourceLine: firstLine + offset, requirements,
            talentPrerequisites: tokens.filter(token => talentId.test(token)),
            otherPrerequisites: tokens.filter(token => !talentId.test(token)), gates: gates() });
    }
    validateTalentGraph(result);
    return result;
}

export function readVoxIndex(text) {
    const result = [];
    let inIndex = false;
    for (const [offset, line] of lines(text).entries()) {
        if (line === '### Índice dos 107 Vox') { inIndex = true; continue; }
        if (inIndex && /^#{1,3} /.test(line)) break;
        if (!inIndex) continue;
        if (!/^\|\s*\d+\s*\|\s*\d{3}\s*\|/.test(line)) continue;
        const [degree, id, name, ...extra] = cells(line);
        requireCondition(!extra.length && /^[0-9]$/.test(degree) && /^\d{3}$/.test(id) && name, `Vox: índice inválido na linha ${offset + 1}`);
        result.push({ id, name, degree: Number(degree), indexLine: offset + 1 });
    }
    uniqueById(result, 'Índice Vox');
    return result;
}

export function readVoxRows(sourceLines, firstLine) {
    const result = [];
    for (const [offset, line] of sourceLines.entries()) {
        const heading = /^## Vox nº (\d+) — (.+)$/.exec(line);
        const row = /^\|\s*(\d+)\s*\|\s*\*\*(.+?)\*\*\s*\|/.exec(line);
        const match = heading ?? row;
        if (!match) continue;
        if (heading) {
            const next = sourceLines.slice(offset + 1);
            const end = next.findIndex(value => /^#{1,2} /.test(value));
            const body = next.slice(0, end < 0 ? next.length : end);
            requireCondition(body.some(value => /^\|\s*Propriedade\s*\|\s*Valor\s*\|/.test(value))
                && body.some(value => value.trim() && !/^[|#<]/.test(value)), `Vox: seção sem descrição ${match[1]}`);
        }
        if (row) {
            const values = cells(line);
            requireCondition(values.length === 4 && values[2] && values[3], `Vox: descrição inválida na linha ${firstLine + offset}`);
        }
        result.push({ id: match[1].padStart(3, '0'), name: match[2].trim(), sourceLine: firstLine + offset,
            sourceKind: heading ? 'section' : 'table', gates: gates() });
    }
    uniqueById(result, 'Descrição Vox');
    return result;
}

export function reconcileVox(index, descriptions) {
    const byId = uniqueById(descriptions, 'Descrição Vox');
    uniqueById(index, 'Índice Vox');
    requireCondition(index.length === descriptions.length, 'Vox: contagem de índice e descrições diverge');
    return index.map(entry => {
        const description = byId.get(entry.id);
        requireCondition(description, `Vox: descrição ausente ${entry.id}`);
        requireCondition(entry.name.normalize('NFC') === description.name.normalize('NFC'), `Vox: nome divergente ${entry.id}`);
        return { ...description, degree: entry.degree, indexLine: entry.indexLine };
    });
}

export function inventory(historyText, indexText) {
    const source = lines(historyText);
    requireCondition(source[47508]?.startsWith('# 05B — Árvore Marcial 2.0') && source[51011]?.startsWith('# 06F — Catálogo mecânico dos Vox'), 'Histórico: âncoras C47509/C51012 não correspondem à edição recuperada');
    const talents = readTalentRows(source.slice(47508, 48277), 47509);
    requireCondition(talents.length === 195, `Esperados 195 talentos; encontrados ${talents.length}`);
    for (const [prefix, count] of Object.entries(expectedTalentCounts)) {
        for (let number = 1; number <= count; number++) {
            const id = prefix + String(number).padStart(2, '0');
            requireCondition(talents.some(entry => entry.id === id), `Talento: ID esperado ausente ${id}`);
        }
    }
    const vox = reconcileVox(readVoxIndex(indexText), readVoxRows(source.slice(51011, 51564), 51012));
    requireCondition(vox.length === 107, `Esperados 107 Vox; encontrados ${vox.length}`);
    for (let number = 1; number <= 107; number++) {
        const id = String(number).padStart(3, '0');
        requireCondition(vox.some(entry => entry.id === id), `Vox: ID esperado ausente ${id}`);
    }
    for (const [degree, count] of expectedVoxCounts.entries()) {
        requireCondition(vox.filter(entry => entry.degree === degree).length === count, `Vox: contagem divergente no grau ${degree}`);
    }
    return { schemaVersion: 1, purpose: 'private_documentary_inventory_only',
        summary: { talents: talents.length, vox: vox.length, talentsWithOtherPrerequisites: talents.filter(entry => entry.otherPrerequisites.length).length,
            automaticUseAuthorized: 0, automaticGenerationAuthorized: 0 }, talents, vox };
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
    try {
        requireCondition(process.argv.length === 4, 'Uso: node scripts/catalog-inventory.mjs <histórico C> <04_CATALOGO_E_IMPORTACAO.md>');
        const history = readFileSync(process.argv[2]);
        const index = readFileSync(process.argv[3]);
        const decoder = new TextDecoder('utf-8', { fatal: true });
        const report = inventory(decoder.decode(history), decoder.decode(index));
        report.sources = { historySha256: sha256(history), indexSha256: sha256(index) };
        process.stdout.write(JSON.stringify(report, null, 2) + '\n');
    } catch (error) {
        console.error(`Inventário recusado: ${error.message}`);
        process.exitCode = 1;
    }
}
