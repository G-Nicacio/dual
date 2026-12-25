import assert from 'node:assert/strict';
import test from 'node:test';
import { ensureLocalDatabases } from './local-postgres-databases.mjs';

function fixture(initial = {}) {
  const databases = new Map(Object.entries(initial));
  const writes = [];
  const client = { async query(sql, args) {
    if (sql.startsWith('SELECT ')) {
      const value = databases.get(args[0]);
      return { rows: value ? [{ encoding: value }] : [] };
    }
    const match = /^CREATE DATABASE (dualidade_dev|dualidade_test|dualidade_test_g09qa_utf8) WITH TEMPLATE template0 ENCODING 'UTF8' LOCALE_PROVIDER libc LC_COLLATE 'C' LC_CTYPE 'C'$/.exec(sql);
    assert.ok(match, `Unexpected SQL: ${sql}`);
    assert.ok(!databases.has(match[1]));
    writes.push(match[1]);
    databases.set(match[1], 'UTF8');
    return { rows: [] };
  } };
  return { client, databases, writes };
}

test('fresh local databases explicitly use UTF8 and template0', async () => {
  const f = fixture();
  assert.deepEqual(await ensureLocalDatabases(f.client), { devEncoding: 'UTF8', originalTestEncoding: 'UTF8', testDatabase: 'dualidade_test' });
  assert.deepEqual(f.writes, ['dualidade_dev', 'dualidade_test']);
});

test('legacy development and test databases are preserved; only alternate is created', async () => {
  const f = fixture({ dualidade_dev: 'WIN1252', dualidade_test: 'WIN1252' });
  assert.deepEqual(await ensureLocalDatabases(f.client), { devEncoding: 'WIN1252', originalTestEncoding: 'WIN1252', testDatabase: 'dualidade_test_g09qa_utf8' });
  assert.deepEqual(f.writes, ['dualidade_test_g09qa_utf8']);
  assert.equal(f.databases.get('dualidade_dev'), 'WIN1252');
  assert.equal(f.databases.get('dualidade_test'), 'WIN1252');
  await ensureLocalDatabases(f.client);
  assert.equal(f.writes.length, 1);
});

test('existing UTF8 databases are reused without writes', async () => {
  const f = fixture({ dualidade_dev: 'UTF8', dualidade_test: 'UTF8' });
  await ensureLocalDatabases(f.client);
  assert.deepEqual(f.writes, []);
});

test('incompatible alternate database is rejected without rewriting it', async () => {
  const f = fixture({ dualidade_dev: 'UTF8', dualidade_test: 'WIN1252', dualidade_test_g09qa_utf8: 'LATIN1' });
  await assert.rejects(ensureLocalDatabases(f.client), /not UTF8/);
  assert.deepEqual(f.writes, []);
});
