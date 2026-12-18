import { readdirSync, readFileSync } from 'node:fs';
import { fileURLToPath, URL } from 'node:url';
import { join } from 'node:path';
import { gzipSync } from 'node:zlib';
import process from 'node:process';
import console from 'node:console';

// Same decimal kB threshold as the existing Vite warning, before compression.
const limit = 500_000;
const directory = fileURLToPath(new URL('../dist/assets/', import.meta.url));
const chunks = readdirSync(directory, { withFileTypes: true })
  .filter(entry => entry.isFile() && entry.name.endsWith('.js'))
  .map(entry => {
    const bytes = readFileSync(join(directory, entry.name));
    return { name: entry.name, size: bytes.length, gzip: gzipSync(bytes).length };
  })
  .sort((a, b) => b.size - a.size);
if (chunks.length === 0) throw new Error('Nenhum chunk JavaScript foi produzido.');
for (const chunk of chunks) {
  console.log(`${chunk.name}: ${(chunk.size / 1000).toFixed(2)} kB | gzip ${(chunk.gzip / 1000).toFixed(2)} kB`);
}
const total = chunks.reduce((sum, chunk) => sum + chunk.size, 0);
console.log(`Total JS: ${(total / 1000).toFixed(2)} kB | maior chunk: ${(chunks[0].size / 1000).toFixed(2)} kB`);
if (chunks.some(chunk => chunk.size > limit)) {
  console.error('Orçamento excedido: algum chunk JavaScript tem mais de 500 kB. Divida o código; não aumente o limite para esconder o aviso.');
  process.exitCode = 1;
} else {
  console.log('Orçamento aprovado: nenhum chunk JavaScript acima de 500 kB.');
}
