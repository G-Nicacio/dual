import test from 'node:test';
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { URL } from 'node:url';

// No Windows, './Nome' também encontra 'nome.ts'. Todo import precisa chegar ao mesmo arquivo com ou sem distinção de caixa.
const extensions = ['', '.ts', '.tsx'];
const find = (files, name, key) => extensions.map(extension => files.find(file => key(file) === key(name + extension))).find(Boolean);
export function ambiguousImports(files, read) {
  return files.filter(file => /\.tsx?$/.test(file)).flatMap(file =>
    [...read(file).matchAll(/(?:from\s+|import\s*\(?\s*)['"]\.\/([^'"]+)['"]/g)].map(match => match[1])
      .filter(name => { const exact = find(files, name, value => value); return !exact || find(files, name, value => value.toLowerCase()) !== exact; })
      .map(name => `${file}: ./${name}`));
}

test('no import depends on a case sensitive file system', () => {
  const root = new URL('../src/', import.meta.url);
  const files = readdirSync(root, { recursive: true }).map(file => file.replaceAll('\\', '/')).filter(file => !file.includes('/'));
  assert.ok(files.includes('GenerationPanel.tsx'));
  assert.deepEqual(ambiguousImports(files, file => readFileSync(new URL(file, root), 'utf8')), []);
});
test('the check names the import that Windows would send to another file', () => {
  const files = ['Panel.tsx', 'Thing.tsx', 'thing.ts'];
  const check = source => ambiguousImports(files, file => file === 'Panel.tsx' ? source : '');
  assert.deepEqual(check("import { Thing } from './Thing';"), ['Panel.tsx: ./Thing']);
  assert.deepEqual(check("const x = import('./Thing');"), ['Panel.tsx: ./Thing']);
  assert.deepEqual(check("import { Thing } from './Thing.tsx'; import { thing } from './thing';"), []);
});
