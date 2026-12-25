// Local embedded PostgreSQL only. Never drop, rename, or rewrite existing databases.
const known = new Set(['dualidade_dev', 'dualidade_test', 'dualidade_test_g09qa_utf8']);

async function encoding(client, name) {
  if (!known.has(name)) throw new Error('Unexpected local database name');
  return (await client.query('SELECT pg_encoding_to_char(encoding) AS encoding FROM pg_database WHERE datname=$1', [name])).rows[0]?.encoding;
}

async function ensure(client, name) {
  let current = await encoding(client, name);
  if (!current) {
    // Only fixed allowlisted identifiers; locale/encoding must not inherit template1.
    await client.query(`CREATE DATABASE ${name} WITH TEMPLATE template0 ENCODING 'UTF8' LOCALE_PROVIDER libc LC_COLLATE 'C' LC_CTYPE 'C'`);
    current = await encoding(client, name);
    if (current !== 'UTF8') throw new Error(`Unexpected encoding after creation: ${name}`);
  }
  return current;
}

export async function ensureLocalDatabases(client) {
  const devEncoding = await ensure(client, 'dualidade_dev');
  const originalTestEncoding = await ensure(client, 'dualidade_test');
  const testDatabase = originalTestEncoding === 'UTF8' ? 'dualidade_test' : 'dualidade_test_g09qa_utf8';
  if (testDatabase !== 'dualidade_test' && await ensure(client, testDatabase) !== 'UTF8') {
    throw new Error('Alternate disposable database is not UTF8; existing databases preserved');
  }
  return { devEncoding, originalTestEncoding, testDatabase };
}
