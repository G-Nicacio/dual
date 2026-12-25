import test from 'node:test';
import assert from 'node:assert/strict';
import { energyReason, equipmentReason, hpReason, matchesSheetExplanation, talentReason } from '../src/sheetFacts.ts';

const talent = (id, present, origin, chance, extra = {}) => ({ id, name: `Talento ${id}`, present, origin, chance, requiredBy: [], ...extra });
const talents = [talent('A', true, 0, 1, { preference: { id: 'A', mode: 1 } }), talent('B', true, 1, 1, { requiredBy: ['A'] }), talent('C', true, 2, .25, { preference: { id: 'C', mode: 2, factor: 7 } }),
  talent('D', false, 2, .75), talent('E', false, 1, 0), talent('F', false, 0, 0, { preference: { id: 'F', mode: 4 } })];
const hp = { fromLevel: 90, constitution: 21, fromConstitution: 63, other: 0, maximum: 153, deficit: 7.5, current: 145.5 };
const energy = { stock: 10000, protected: 500, reserve: 2050, deficit: 0, current: 2050 };
const sword = { modelId: 'sword', version: '1', placement: 1, name: 'Espada' }, pack = { modelId: 'pack', version: '1', placement: 0, name: 'Mochila' };
const equipment = [{ placement: 0, origin: 0, modelId: 'pack', version: '1' }, { placement: 1, origin: 2, modelId: 'sword', version: '1', chance: .5 }, { placement: 4, origin: 1, chance: 1 }];
const sheet = { slot: 2, name: 'Vigia', hp: 145.5, energy: 2050, talents: [{ id: 'C' }, { id: 'A' }, { id: 'B' }], equipment: { items: [sword, pack] } };
const answer = (changes = {}) => ({ seal: 's', candidates: [{ slot: 2, talents, hp, energy, equipment, ...changes }] });
const matches = (changes, other = sheet) => matchesSheetExplanation(answer(changes), 's', [other]);

test('a explicação só vale para exatamente estas fichas', () => {
  assert.ok(matches()); assert.equal(matchesSheetExplanation(answer(), 'outro', [sheet]), false); assert.equal(matchesSheetExplanation(answer(), 's', [sheet, sheet]), false);
  assert.equal(matches({ slot: 1 }), false);
  assert.equal(matches({}, { ...sheet, talents: [{ id: 'A' }, { id: 'B' }] }), false); assert.equal(matches({ talents: [...talents, talents[3]] }), false);
  assert.equal(matches({}, { ...sheet, equipment: { items: [sword] } }), false); assert.equal(matches({}, { ...sheet, equipment: undefined }), false);
  assert.equal(matches({ equipment: undefined }), false); assert.ok(matches({ equipment: undefined }, { ...sheet, equipment: undefined }));
  assert.equal(matches({ equipment: [{ ...equipment[0], placement: 1 }, equipment[1]] }), false);
});
test('chance, origem e pré-requisito impossíveis são recusados', () => {
  const change = (index, part) => ({ talents: talents.map((item, i) => i === index ? { ...item, ...part } : item) });
  for (const [index, part] of [[2, { chance: 0 }], [3, { chance: 1 }], [2, { chance: 1.1 }], [2, { chance: NaN }], [2, { origin: 3 }], [1, { requiredBy: ['D'] }]]) assert.equal(matches(change(index, part)), false, JSON.stringify(part));
  for (const [index, part] of [[0, { chance: 1 }], [1, { chance: undefined }], [1, { chance: 2 }], [1, { origin: 9 }], [2, { placement: 9 }]])
    assert.equal(matches({ equipment: equipment.map((item, i) => i === index ? { ...item, ...part } : item) }), false, JSON.stringify(part));
});
test('as contas de HP e Energy precisam fechar com a ficha', () => {
  for (const part of [{ fromLevel: 91 }, { deficit: 0 }, { current: 145 }, { maximum: 154 }, { other: 1 }, { deficit: 8.5, current: 144.5 }]) assert.equal(matches({ hp: { ...hp, ...part } }), false, JSON.stringify(part));
  for (const part of [{ reserve: 2051 }, { deficit: 1 }, { current: 2000 }]) assert.equal(matches({ energy: { ...energy, ...part } }), false, JSON.stringify(part));
  assert.equal(matches({ energy: undefined }), false); assert.ok(matches({ energy: undefined }, { ...sheet, energy: null })); assert.equal(matches({}, { ...sheet, energy: null }), false);
});
test('cada texto diz o pedido, a falta de alternativa ou o sorteio, sem inventar motivo', () => {
  assert.equal(talentReason(talents[0], talents), 'Pedido do mestre: obrigatório.');
  assert.equal(talentReason(talents[1], talents), 'Sem alternativa. Pré-requisito de Talento A, que também está na ficha.');
  assert.equal(talentReason({ ...talents[1], requiredBy: ['A', 'C'] }, talents), 'Sem alternativa. Pré-requisito de Talento A, Talento C, que também estão na ficha.');
  assert.equal(talentReason(talents[2], talents), 'Sorteado, com chance de 25%. Seu pedido: preferido, 7 vezes.');
  assert.equal(talentReason(talent('G', true, 2, 1e-9), talents), 'Sorteado, com chance de menos de 0,01%.');
  assert.equal(hpReason(hp), '90 do nível + 63 da CON (3 vezes 21) = máximo de 153, menos 7,5 do déficit que você digitou = 145,5.');
  assert.equal(hpReason({ ...hp, other: 4, maximum: 157, deficit: 0, current: 157 }), '90 do nível + 63 da CON (3 vezes 21) + 4 de outras regras = máximo de 157. Começa cheio.');
  assert.equal(energyReason(energy), 'Do estoque verdadeiro de 10.000, 500 são protegidos e o personagem acessa 2.050, conforme nível, Manipulação e VON. Começa com tudo o que acessa.');
  assert.match(energyReason({ ...energy, deficit: 50, current: 2000 }), /menos 50 do déficit que você digitou = 2\.000\.$/);
  assert.deepEqual(equipment.map(item => equipmentReason(item, sheet.equipment.items)), ['Mochila: Mochila, pedido do mestre.', 'Mão principal: Espada, sorteado entre as alternativas indicadas, com chance de 50%.', 'Armadura: nada, sem alternativa.']);
});
