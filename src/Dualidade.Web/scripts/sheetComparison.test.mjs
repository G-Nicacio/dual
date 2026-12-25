import test from 'node:test';
import assert from 'node:assert/strict';
import { comparePrepared, preparedLimit } from '../src/sheetComparison.ts';

const talent = (id, version = '1') => ({ id, name: `Talento ${id}`, version });
const item = (changes = {}) => ({ modelId: 'sword', version: '1', name: 'Espada', placement: 1, quantity: 1, integrity: 10, ...changes });
const plan = (items = [], changes = {}) => ({ items, weightKg: 2, comfortableKg: 10, transportKg: 20, totalPrice: 5, handsUsed: 1, ...changes });
const sheet = (slot, changes = {}) => ({ slot, name: `N${slot}`, hp: 20, energy: 1000, spent: { attributes: 120, skills: 18, masteries: 2, talents: 4 }, talents: [], ...changes });
const cells = (rows, label) => rows.find(row => row.label === label)?.cells;

test('de 2 a 6 fichas que existem, na ordem dos candidatos e sem repetir', () => {
  const all = Array.from({ length: 8 }, (_, slot) => sheet(slot));
  for (const bad of [[], [1], [1, 1], [0, 99], [0, 1, 2, 3, 4, 5, 6]]) assert.equal(comparePrepared(all, bad, 1), null, JSON.stringify(bad));
  assert.deepEqual(comparePrepared(all, [5, 0, 3], 1).slots, [0, 3, 5]);
  assert.equal(comparePrepared(all, [0, 1, 2, 3, 4, 5], 1).slots.length, preparedLimit);
  const mixed = comparePrepared([sheet(3, { hp: 7 }), sheet(1, { hp: 9 })], [3, 1], 1);
  assert.deepEqual([mixed.slots, cells(mixed.sheet, 'HP atual')], [[1, 3], ['9', '7']]);
});
test('ausente é desconhecido, zero é zero, e desconhecido nunca some como igual', () => {
  const { sheet: rows } = comparePrepared([sheet(0, { hp: null, energy: 0 }), sheet(1, { hp: null, energy: 0 })], [0, 1], 3);
  assert.deepEqual(rows.find(row => row.key === 'hp'), { key: 'hp', label: 'HP atual', cells: ['desconhecido', 'desconhecido'], differs: true });
  assert.deepEqual(rows.find(row => row.key === 'energy'), { key: 'energy', label: 'Energy atual', cells: ['0', '0'], differs: false });
  assert.deepEqual(cells(rows, 'Nível'), ['3', '3']);
  const drawn = comparePrepared([sheet(0, { level: 5, genetics: { potential: 1.5, energyStock: 12000 } }), sheet(1)], [0, 1], 3);
  assert.deepEqual(cells(drawn.sheet, 'Nível'), ['5', '3']);
  // Estoque verdadeiro nunca divide tabela com a Energy acessível.
  assert.ok(!JSON.stringify(drawn).match(/Estoque|12\.000/));
});
test('cada gasto fica na sua linha', () => {
  const rows = comparePrepared([sheet(0, { spent: { attributes: 1, skills: 2, masteries: 3, talents: 4 } }), sheet(1, { spent: { attributes: 5, skills: 6, masteries: 7, talents: 8 } })], [0, 1], 1).sheet;
  assert.deepEqual(['atributos', 'perícias', 'maestrias', 'talentos'].map(name => cells(rows, `Pontos gastos em ${name}`)), [['1', '5'], ['2', '6'], ['3', '7'], ['4', '8']]);
});
test('déficit inicial aparece só quando alguém tem, separado de HP e Energy', () => {
  assert.ok(!comparePrepared([sheet(0), sheet(1, { initialState: {} })], [0, 1], 1).sheet.some(row => row.key.startsWith('deficit')));
  const rows = comparePrepared([sheet(0), sheet(1, { initialState: { hp: { amount: 3.5 } } })], [0, 1], 1).sheet;
  assert.deepEqual(cells(rows, 'Déficit inicial de HP'), ['nenhum', '3,5']); assert.equal(cells(rows, 'Déficit inicial de Energy'), undefined); assert.equal(cells(rows, 'Lesões iniciais'), undefined);
  const hurt = comparePrepared([sheet(0), sheet(1, { initialState: { injuries: [{ region: 'braço', condition: 'fratura antiga' }, { region: 'olho', condition: 'cego', source: 'segredo' }] } })], [0, 1], 1);
  assert.deepEqual(cells(hurt.sheet, 'Lesões iniciais'), ['nenhuma', 'braço: fratura antiga; olho: cego']); assert.ok(!JSON.stringify(hurt).includes('segredo'));
  // Neurológica fica fora da regeneração comum: a mesma descrição com outra classificação não é igual.
  const nerve = neurological => ({ initialState: { injuries: [{ region: 'nuca', condition: 'trauma', ...(neurological !== undefined && { neurological }) }] } });
  const pair = (left, right) => comparePrepared([sheet(0, nerve(left)), sheet(1, nerve(right))], [0, 1], 1).sheet.find(row => row.key === 'injuries');
  assert.deepEqual(pair(undefined, true), { key: 'injuries', label: 'Lesões iniciais', cells: ['nuca: trauma', 'nuca: trauma (neurológica)'], differs: true }); assert.equal(pair(undefined, false).differs, false); assert.equal(pair(true, true).differs, false);
});
test('talento de outra versão é outra linha, e lista vazia é não ter', () => {
  const { talents } = comparePrepared([sheet(0, { talents: [talent('A'), talent('B')] }), sheet(1, { talents: [talent('A'), talent('B', '2')] }), sheet(2)], [0, 1, 2], 1);
  assert.deepEqual(talents.map(row => [row.label, row.cells, row.differs]), [['Talento A (1)', ['tem', 'tem', 'não tem'], true], ['Talento B (1)', ['tem', 'não tem', 'não tem'], true], ['Talento B (2)', ['não tem', 'tem', 'não tem'], true]]);
  assert.equal(comparePrepared([sheet(0, { talents: [talent('A')] }), sheet(1, { talents: [talent('A')] })], [0, 1], 1).talents[0].differs, false);
});
test('equipamento separa posição, quantidade e integridade, e ficha sem plano não vira mochila vazia', () => {
  assert.equal(comparePrepared([sheet(0), sheet(1)], [0, 1], 1).equipment, null);
  const rows = comparePrepared([sheet(0, { equipment: plan([item(), item({ placement: 0, quantity: 3 })], { weightKg: 11, totalPrice: null }) }), sheet(1, { equipment: plan([item({ integrity: 4 })], { handsUsed: 2 }) }), sheet(2)], [0, 1, 2], 1).equipment;
  assert.deepEqual(rows.map(row => [row.label, row.cells]), [
    ['Espada (1), Mão principal', ['1 un., Integridade 10', '1 un., Integridade 4', 'desconhecido']], ['Espada (1), Mochila', ['3 un., Integridade 10', 'não tem', 'desconhecido']],
    ['Carga', ['11 de 20 kg, acima da confortável', '2 de 20 kg', 'desconhecido']], ['Mãos ocupadas', ['1', '2', 'desconhecido']], ['Preço de referência', ['desconhecido', '5', 'desconhecido']]]);
  assert.ok(rows.every(row => row.differs));
});
test('Vox segue a mesma regra, e concessão especial só é apontada', () => {
  const vox = (...ids) => ({ learned: ids.map(id => ({ pin: { id, version: '1' }, name: `Vox ${id}`, grade: 1 })) });
  const made = comparePrepared([sheet(0, { vox: vox('x'), avatarAcquisition: { moment: 'segredo' }, initialNaturals: [] }), sheet(1, { vox: vox(), initialNaturals: [{}], immortality: null }), sheet(2)], [0, 1, 2], 1);
  assert.deepEqual(made.vox.map(row => [row.label, row.cells]), [['Vox x, Grau 1', ['aprendido', 'não tem', 'desconhecido']]]);
  assert.deepEqual(made.outside, [['Avatar'], ['atributo natural extraordinário'], []]); assert.ok(!JSON.stringify(made).includes('segredo'));
  assert.equal(comparePrepared([sheet(0), sheet(1)], [0, 1], 1).vox, null); assert.deepEqual(comparePrepared([sheet(0, { vox: vox() }), sheet(1, { vox: vox() })], [0, 1], 1).vox, []);
});
test('integridades diferentes nunca parecem iguais, por menor que seja a diferença', () => {
  const pair = (left, right) => comparePrepared([sheet(0, { equipment: plan([item({ integrity: left })]) }), sheet(1, { equipment: plan([item({ integrity: right })]) })], [0, 1], 1).equipment.find(row => row.label.startsWith('Espada'));
  assert.deepEqual(pair(.00001, .00002).cells, ['1 un., Integridade 0,00001', '1 un., Integridade 0,00002']);
  for (const [left, right] of [[.00001, .00002], [99.99999, 100], [12.3456789012345, 12.3456789012344]]) assert.ok(pair(left, right).differs);
  assert.equal(pair(.00001, .00001).differs, false);
});
test('sem preparo de Vox é desconhecido, mesmo ao lado de quem foi preparado e não aprendeu nenhum', () => {
  const none = { vox: { learned: [] } };
  assert.deepEqual(comparePrepared([sheet(0, none), sheet(1)], [0, 1], 1).vox, [{ key: 'vox', label: 'Vox aprendidos', cells: ['nenhum', 'desconhecido'], differs: true }]);
});
