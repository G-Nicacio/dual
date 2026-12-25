import test from 'node:test';
import assert from 'node:assert/strict';
import { inventory, readTalentRows, readVoxIndex, readVoxRows, reconcileVox } from './catalog-inventory.mjs';

const talent = (id, requirements = '—') => `| ${id} | Fixture ${id} | Descrição de teste | ${requirements} |`;
const vox = (id, name = 'Fixture') => `| ${id} | **${name}** | 1 m | Descrição de teste |`;
const index = (...rows) => `### Índice dos 107 Vox\n${rows.join('\n')}\n## Próxima seção`;

test('IDs e requisitos externos são separados sem inventar efeito ou aprovação', () => {
    const entries = readTalentRows([talent('D01'), talent('D02', 'D01, Capacidade aprendida')], 20);
    assert.deepEqual(entries[1].talentPrerequisites, ['D01']);
    assert.deepEqual(entries[1].otherPrerequisites, ['Capacidade aprendida']);
    assert.equal(entries[1].sourceLine, 21);
    assert.equal(entries[1].gates.automaticUse, 'not_authorized');
    assert.equal(entries[1].gates.automaticGeneration, 'not_authorized');
    assert.equal(entries[1].gates.authorRule, 'not_evaluated');
});
test('IDs duplicados são recusados', () => assert.throws(() => readTalentRows([talent('D01'), talent('D01')], 1), /duplicado/));
test('dependência ausente é recusada', () => assert.throws(() => readTalentRows([talent('D01', 'D02')], 1), /referência ausente/));
test('ciclo é recusado', () => assert.throws(() => readTalentRows([talent('D01', 'D02'), talent('D02', 'D01')], 1), /ciclo/));
test('campo obrigatório ausente ou delimitador faltante é recusado', () => {
    assert.throws(() => readTalentRows(['| D01 | Fixture | | — |'], 1), /linha inválida/);
    assert.throws(() => readTalentRows(['| D01 | Fixture | Descrição | —'], 1), /delimitador/);
});
test('índice ignora tabela de custos fora da seção', () => {
    const entries = readVoxIndex('|1|100|10|\n' + index('|0|100|Fixture|'));
    assert.equal(entries.length, 1);
    assert.equal(entries[0].degree, 0);
});
test('grau inválido e ID duplicado no índice são recusados', () => {
    assert.throws(() => readVoxIndex(index('|10|001|Fixture|')), /índice inválido/);
    assert.throws(() => readVoxIndex(index('|0|001|Fixture|', '|0|001|Fixture|')), /duplicado/);
});
test('descrição duplicada e seção vazia são recusadas', () => {
    assert.throws(() => readVoxRows([vox(1), vox(1)], 1), /duplicado/);
    assert.throws(() => readVoxRows(['## Vox nº 1 — Fixture'], 1), /sem descrição/);
});
test('reconciliação não aceita nome divergente ou descrição ausente', () => {
    const entries = readVoxIndex(index('|0|001|Fixture|'));
    assert.throws(() => reconcileVox(entries, readVoxRows([vox(1, 'Outro')], 1)), /nome divergente/);
    assert.throws(() => reconcileVox(entries, []), /contagem/);
    assert.throws(() => reconcileVox(entries, readVoxRows([vox(2)], 1)), /descrição ausente/);
});
test('edição diferente do histórico é recusada', () => assert.throws(() => inventory('outro arquivo', ''), /âncoras/));

// Historical audit checkpoint; no runtime gate or catalog is modified.
import { readAudit, validateAudit, verifySource } from './avatar-catalog-audit.mjs';

test('auditoria Avatar separa 24 revisados, 76 documentais e fila de 16', () => {
    assert.deepEqual(validateAudit(readAudit()), { total: 100, reviewedBaseline: 24, documentaryOnly: 76, priority: 16 });
});
test('auditoria Avatar não permite promover candidato documental ou acrescentar autorização', () => {
    const audit = readAudit();
    audit.rows.find(r => r.id === 'DF07').status = 'reviewed_baseline';
    assert.throws(() => validateAudit(audit), /Baseline revisada divergente/);
    const second = readAudit();
    second.rows.find(r => r.id === 'DF07').automaticGeneration = true;
    assert.throws(() => validateAudit(second), /Campo documental inesperado/);
});
test('auditoria Avatar recusa fila sem fechamento ou requisito omitido', () => {
    const audit = readAudit();
    const row = audit.rows.find(r => r.id === 'DF07');
    row.talentPrerequisites = ['DF20'];
    assert.throws(() => validateAudit(audit), /Fila sem fechamento/);
    const second = readAudit();
    second.rows.find(r => r.id === 'EN10').otherPrerequisites = [];
    assert.throws(() => validateAudit(second), /Requisitos documentais divergentes/);
});
test('auditoria Avatar recusa fonte diferente, sem atribuir revisão canônica', () => {
    assert.throws(() => verifySource(readAudit(), Buffer.from('Fonte C não é esta')), /Hash da Fonte C divergente/);
});
