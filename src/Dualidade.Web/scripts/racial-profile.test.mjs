import assert from 'node:assert/strict';
import test from 'node:test';
import { racialProfile } from '../src/racialAbilities.ts';

const revision = (id, targeting, energyPolicyIds = [`${id}-ativar`], maintenancePolicyIds = []) => ({ id, version: 'f09-1', verified: true, category: 2, targeting, energyPolicyIds, maintenancePolicyIds });
const policy = (id, manifestationId) => ({ id, manifestationId });
const strahl = revision('racial-strahl', { resolution: 1, attribute: 5 }), regeneration = revision('racial-regeneration', { regeneration: true }, []), voo = revision('racial-voo', { racial: { kind: 1 } }, []);
const bastion = revision('racial-bastion', { racial: { kind: 8 } }), hartowanie = revision('racial-hartowanie', { hartowanie: true }, ['h-a'], ['h-m']);
const all = [strahl, regeneration, voo, bastion, hartowanie];
const sheet = (origin, racialKnowledge, masteries = []) => ({ masteries, private: { racialIdentity: { origin, nature: null, stage: null, source: '' }, racialKnowledge } });

test('o rascunho do encontro só recebe o que a pessoa conhece e já tem preço registrado', () => {
  const demon = racialProfile(sheet(2, [0]), [policy('racial-strahl-ativar', 'racial-strahl')], all);
  assert.deepEqual(demon.attacks.map(item => item.strahl), [{ id: 'racial-strahl', version: 'f09-1' }]);
  assert.deepEqual([demon.regeneration?.id, demon.racialCapabilities, demon.anatomy], ['racial-regeneration', undefined, undefined]);
  const prices = [policy('racial-bastion-ativar', 'racial-bastion'), policy('h-a', 'racial-hartowanie'), policy('h-m', 'racial-hartowanie')];
  const goddess = racialProfile(sheet(3, [13, 8]), prices, all);
  assert.deepEqual([goddess.attacks, goddess.regeneration, goddess.hartowanie?.id], [[], undefined, 'racial-hartowanie']);
  assert.deepEqual(goddess.racialCapabilities.map(item => item.id), ['racial-voo', 'racial-bastion']); assert.equal(goddess.anatomy[0].id, 'wings');
  // Sem um dos preços, com preço de outra manifestação, sem conhecimento ou sem natureza, não entra.
  assert.equal(racialProfile(sheet(3, [8]), prices.slice(0, 2), all).hartowanie, undefined);
  assert.deepEqual(racialProfile(sheet(2, [0]), [policy('racial-strahl-ativar', 'outra')], all).attacks, []);
  assert.deepEqual(racialProfile(sheet(2, []), [policy('racial-strahl-ativar', 'racial-strahl')], all).attacks, []);
  assert.equal(racialProfile(sheet(2, [], [{ groupId: 'racial-strahl', rank: 1 }]), [policy('racial-strahl-ativar', 'racial-strahl')], all).attacks.length, 1);
  assert.deepEqual(racialProfile(sheet(0, []), prices, all), { attacks: [] });
});
