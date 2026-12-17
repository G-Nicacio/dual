// Ferramenta opcional de desenvolvimento; não importada pela aplicação.
import { existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import process from 'node:process';
const { default: EmbeddedPostgres } = await import('../.tools/postgres/node_modules/embedded-postgres/dist/index.js');
if (!process.env.POSTGRES_PASSWORD) throw new Error('Defina POSTGRES_PASSWORD para a instância fictícia local.');
const databaseDir = fileURLToPath(new URL('../.tools/pg-data', import.meta.url));
const pg = new EmbeddedPostgres({
  databaseDir, user: 'dualidade', password: process.env.POSTGRES_PASSWORD,
  port: 54329, persistent: true, autoRehydrateSymlinks: true,
  initdbFlags: ['--encoding=UTF8', '--locale=C'], postgresFlags: ['-h', '127.0.0.1'],
});
if (!existsSync(`${databaseDir}/PG_VERSION`)) await pg.initialise();
await pg.start();
try {
  const client = pg.getPgClient();
  await client.connect();
  try {
    for (const name of ['dualidade_dev', 'dualidade_test']) {
      const result = await client.query('SELECT 1 FROM pg_database WHERE datname=$1', [name]);
      if (result.rowCount === 0) await pg.createDatabase(name);
    }
  } finally { await client.end(); }
  console.log('PostgreSQL fictício pronto em 127.0.0.1:54329. Ctrl+C para encerrar.');
  await new Promise(resolve => process.once('SIGINT', resolve));
} finally { await pg.stop(); }
