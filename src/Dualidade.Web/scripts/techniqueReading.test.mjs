import test from 'node:test';
import assert from 'node:assert/strict';
import { parseReading, readingText, relicReading } from '../src/techniqueReading.ts';

const parse = (levels, notes = {}) => parseReading('t', ' Mesa ', axis => levels[axis] ?? '', axis => notes[axis] ?? '');
test('em branco é não avaliado, e não contribui é uma avaliação', () => {
  assert.deepEqual(parse({ 0: '3', 2: '0' }, { 0: ' perto ' }), { techniqueId: 't', source: 'Mesa', axes: [{ axis: 0, level: 3, note: 'perto' }, { axis: 2, level: 0 }] });
  assert.match(parse({}), /pelo menos um/); assert.match(parse({ 0: '1' }, { 1: 'x' }), /sem avaliação/);
  assert.match(readingText(parse({ 2: '0' })), /1 de 5 itens: Energy, não contribui\. Não avaliado: Ataque, Resistência/); assert.match(readingText(undefined), /ainda não avaliou/);
});
test('a Relíquia mostra a avaliação da técnica da alma original dela', () => {
  const readings = [parse({ 0: '1' })], relics = [{ id: 'r', originalSoulId: 's' }], ownership = [{ techniqueId: 't', soulId: 's' }];
  assert.equal(relicReading('r', relics, ownership, readings), readings[0]); assert.equal(relicReading('x', relics, ownership, readings), undefined); assert.equal(relicReading('r', relics, [], readings), undefined);
});
