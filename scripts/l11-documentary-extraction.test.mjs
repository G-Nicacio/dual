import test from 'node:test';
import assert from 'node:assert/strict';
import { extractDocumentary, applyPrecedence, revisionIdentity } from './l11-documentary-extraction.mjs';
import { readTalentRows } from './catalog-inventory.mjs';
import { assess } from './l11-author-inventory.mjs';

test('ação, disputa, alvo, magnitude e duração explícitos não dependem de executor', () => {
    const text = 'Fixture: ação bônus. Disputa Enganação contra Intuição; +3 no próximo ataque contra o alvo naquele turno.';
    const fields = extractDocumentary(text, 'fixture:4');
    for (const key of ['action', 'dispute', 'target', 'magnitude', 'duration']) {
        assert.equal(fields[key].state, 'recovered_text_requires_adaptation', key);
        assert(fields[key].evidence.every(e => e.reference === 'fixture:4' && text.includes(e.excerpt)));
    }
    assert.equal(fields.cost.state, 'unknown');
    assert.equal(fields.origin.state, 'unknown');
});
test('ausência permanece desconhecida; não inventa custo, ação ou duração', () => {
    const fields = extractDocumentary('Fixture meramente narrativa.', 'fixture:1');
    for (const key of ['cost', 'duration', 'action', 'range', 'useLimit', 'recharge']) assert.equal(fields[key].state, 'unknown');
});
test('inaplicabilidade precisa de declaração estrutural explícita', () => {
    assert.equal(extractDocumentary('| Recarga | não se aplica. |', 'fixture:7').recharge.state, 'proven_not_applicable');
    assert.equal(extractDocumentary('Sem custo adicional.', 'fixture:8').cost.state, 'recovered_text_requires_adaptation');
});
test('alternativas não são achatadas numa única ação', () => {
    assert.equal(extractDocumentary('Fixture: ação bônus ou ação principal.', 'fixture:9').action.state, 'ambiguous');
});
test('limites, recarga, alcance e gatilhos conservam a fonte', () => {
    const fields = extractDocumentary('Uma vez por descanso curto, quando atingir um alvo a até 3 m, recebe +2.', 'fixture:10');
    for (const key of ['useLimit', 'recharge', 'range', 'trigger', 'magnitude']) assert.notEqual(fields[key].state, 'unknown');
});
test('precedência guarda texto superado e decisão posterior separadamente', () => {
    const before = extractDocumentary('Fixture: reduz custo vital em20%.', 'fixture:old');
    const after = applyPrecedence(before, 'DM03', ['fixture:decision', 'Bônus por proximidade, sem desconto vital.']);
    assert.equal(after.effect.state, 'superseded');
    assert.equal(after.effect.laterDecision.state, 'confirmed_later_decision');
    assert.equal(after.effect.evidence[0].reference, 'fixture:old');
    assert.equal(before.effect.state, 'recovered_text_requires_adaptation');
});
test('extração documental não confirma nenhum dos oito gates de uso', () => {
    const [talent] = readTalentRows(['| ZZ01 | Fixture | Ação bônus; +3 naquele turno. | — |'], 1);
    extractDocumentary('Ação bônus; +3 naquele turno.', 'fixture:1');
    assert.equal(Object.keys(talent.gates).length, 8);
    assert.equal(talent.gates.authorRule, 'not_evaluated');
    assert.equal(talent.gates.automaticUse, 'not_authorized');
    assert.equal(talent.gates.automaticGeneration, 'not_authorized');
});
test('edição documental diferente é recusada e não ganha revisão autoral', () => {
    assert.throws(() => assess(Buffer.from('Fixture sem identidade original'), ''), /Edição original divergente/);
});

test('identidade documental não inventa uma edição autoral', () => {
    const unknown = revisionIdentity('fixture-hash');
    assert.equal(unknown.revision, 'documentary-source-sha256:fixture-hash');
    assert.equal(unknown.authorRevision.state, 'unknown');
    const recovered = revisionIdentity('fixture-hash', 'Edição experimental fixture', 'fixture:2');
    assert.equal(recovered.revision, unknown.revision);
    assert.equal(recovered.authorRevision.evidence[0].reference, 'fixture:2');
    assert.equal(recovered.authorRevision.evidence[0].state, 'historical_unapproved');
});

test('precedência de DM04 marca limite antigo sem apagar recarga recuperada', () => {
    const fields = extractDocumentary('Uma vez por descanso curto, recebe +50% de dano.', 'fixture:old');
    const result = applyPrecedence(fields, 'DM04', ['fixture:later', 'Duas utilizações por descanso curto.']);
    assert.equal(result.useLimit.state, 'superseded');
    assert.equal(result.recharge.state, 'recovered_text_requires_adaptation');
    assert.equal(result.useLimit.evidence[0].reference, 'fixture:old');
});
