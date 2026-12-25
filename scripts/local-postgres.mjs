// Ferramenta opcional de desenvolvimento; não importada pela aplicação.
import { existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import process from 'node:process';
import { ensureLocalDatabases } from './local-postgres-databases.mjs';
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
    const databases = await ensureLocalDatabases(client);
    console.log('Banco descartavel UTF8:', databases.testDatabase);
    if (databases.devEncoding !== 'UTF8') {
      console.warn('dualidade_dev nao usa UTF8. Preservado sem alteracoes; requer migracao planejada antes de usar a API.');
    }
    if (databases.originalTestEncoding !== 'UTF8') {
      console.warn('dualidade_test legado preservado; use o banco descartavel UTF8 informado acima.');
    }
  } finally { await client.end(); }
  console.log('PostgreSQL fictício pronto em 127.0.0.1:54329. Ctrl+C para encerrar.');
  await new Promise(resolve => process.once('SIGINT', resolve));
} finally { await pg.stop(); }
