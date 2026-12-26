import { checkEnvelope, type ReusableSet } from './reusableSets.ts';

// D09-198: nomes, idade, altura e peso da preparação, só com o que o mestre digitou. As mesmas recusas do servidor, ditas antes de enviar.
export type Range = { minimum: number; maximum: number };
export type BodyRange = { age?: Range; heightMetres?: Range; weightKg?: Range; weightPerSquareMetre?: Range };
export type NarrativeRecipe = { names?: string[]; uniqueNames?: boolean; bodies?: BodyRange[] };
export type NarrativeBody = { age?: number; heightMetres?: number; weightKg?: number };
type Field = keyof BodyRange;
export type Band = Record<Field, [string, string]>;
export type NarrativeForm = { names: string; unique: boolean; bands: Band[] };

export const maximumBands = 10;
export const emptyBand = (): Band => ({ age: ['', ''], heightMetres: ['', ''], weightKg: ['', ''], weightPerSquareMetre: ['', ''] });
export const emptyNarrative = (): NarrativeForm => ({ names: '', unique: false, bands: [emptyBand()] });
export const fields: { key: Field; label: string; unit: string; places: number; least: number; most: number }[] = [
  { key: 'age', label: 'Idade', unit: 'anos', places: 0, least: 0, most: 100_000 },
  { key: 'heightMetres', label: 'Altura', unit: 'm', places: 2, least: .01, most: 100 },
  { key: 'weightKg', label: 'Peso', unit: 'kg', places: 1, least: .1, most: 1_000_000 },
  { key: 'weightPerSquareMetre', label: 'Peso ÷ altura²', unit: 'kg/m²', places: 2, least: .01, most: 100_000 },
];
const same = (left: string, right: string) => left.toUpperCase() === right.toUpperCase();
const validName = (name: unknown): name is string => typeof name === 'string' && name.length > 0 && name.length <= 100 && name === name.trim() && !/\p{Cc}/u.test(name);

const validRange = (range: Range | undefined, { places, least, most }: { places: number; least: number; most: number }) => range === undefined
  || [range.minimum, range.maximum].every(value => typeof value === 'number' && value >= least && value <= most && Number(value.toFixed(places)) === value) && range.minimum <= range.maximum;

// Texto do motivo, ou vazio quando a receita pode ser enviada. Se algum peso cabe em cada faixa, quem confere é o servidor.
export function narrativeProblem({ names, uniqueNames, bodies }: NarrativeRecipe): string {
  if (!names && !bodies || uniqueNames && !names) return 'Digite uma lista de nomes ou ao menos uma faixa.';
  if (names && (names.length < 1 || names.length > 500 || !names.every(validName))) return 'A lista aceita de 1 a 500 nomes, um por linha, com até 100 caracteres cada.';
  const repeated = names?.find((name, index) => names.findIndex(other => same(name, other)) !== index);
  if (repeated) return `“${repeated}” aparece mais de uma vez na lista de nomes.`;
  if (!bodies) return '';
  if (bodies.length < 1 || bodies.length > maximumBands) return `Use de 1 a ${maximumBands} faixas.`;
  for (const [index, body] of bodies.entries()) {
    const wrong = fields.find(field => !validRange(body[field.key], field));
    if (wrong) return `Confira ${wrong.label.toLowerCase()} na faixa ${index + 1}: mínimo e máximo, de ${wrong.least.toLocaleString('pt-BR')} a ${wrong.most.toLocaleString('pt-BR')}, com ${wrong.places === 0 ? 'número inteiro' : `até ${wrong.places} casa${wrong.places > 1 ? 's' : ''}`}.`;
    if (!body.age && !body.heightMetres && !body.weightKg) return `A faixa ${index + 1} está sem idade, altura e peso.`;
    if (!!body.weightPerSquareMetre !== !!(body.heightMetres && body.weightKg)) return `Na faixa ${index + 1}, altura e peso juntos pedem também a relação entre os dois, e ela só vale com os dois. O sistema não supõe esse limite.`;
  }
  if (bodies.length > 1) {
    if (bodies.some(body => !body.age)) return 'Com mais de uma faixa, todas precisam de idade.';
    if (bodies.some(body => !body.heightMetres !== !bodies[0].heightMetres || !body.weightKg !== !bodies[0].weightKg)) return 'Todas as faixas precisam ter os mesmos campos preenchidos.';
    const ages = bodies.map(body => body.age!).sort((left, right) => left.minimum - right.minimum);
    if (ages.some((age, index) => index > 0 && age.minimum <= ages[index - 1].maximum)) return 'As idades de duas faixas se cruzam. Cada idade só pode estar em uma.';
  }
  return '';
}

// Tudo em branco é sem sorteio. Meio par, texto ou número fora do formato é recusado, nunca completado.
export function parseNarrative(form: NarrativeForm): { recipe?: NarrativeRecipe; problem?: string } {
  const names = form.names.split('\n').map(name => name.trim()).filter(Boolean);
  const bodies: BodyRange[] = [];
  for (const [index, band] of form.bands.entries()) {
    const body: BodyRange = {};
    for (const { key, label } of fields) {
      const texts = band[key].map(text => text.trim().replace(',', '.'));
      if (texts.every(text => text === '')) continue;
      if (!texts.every(text => /^\d{1,7}(\.\d{1,4})?$/.test(text))) return { problem: `Preencha o mínimo e o máximo de ${label.toLowerCase()} na faixa ${index + 1}, só com números.` };
      body[key] = { minimum: Number(texts[0]), maximum: Number(texts[1]) };
    }
    if (Object.keys(body).length || form.bands.length > 1) bodies.push(body);
  }
  if (!names.length && !bodies.length) return form.unique ? { problem: 'Para não repetir nomes, digite a lista.' } : {};
  const recipe: NarrativeRecipe = { ...(names.length && { names }), ...(form.unique && { uniqueNames: true }), ...(bodies.length && { bodies }) };
  const problem = narrativeProblem(recipe);
  return problem ? { problem } : { recipe };
}
const typed = (value: number) => String(value).replace('.', ',');
export function narrativeForm(recipe: NarrativeRecipe): NarrativeForm {
  return { names: (recipe.names ?? []).join('\n'), unique: recipe.uniqueNames === true, bands: recipe.bodies ? recipe.bodies.map(body => {
    const band = emptyBand();
    for (const { key } of fields) if (body[key]) band[key] = [typed(body[key].minimum), typed(body[key].maximum)];
    return band;
  }) : [emptyBand()] };
}

const number = (value: number, places = 2) => value.toLocaleString('pt-BR', { maximumFractionDigits: places });
export const bodyRangeText = (body: BodyRange) => fields.filter(({ key }) => body[key]).map(({ key, label, unit }) => {
  const { minimum, maximum } = body[key]!;
  return `${label.toLowerCase()} ${minimum === maximum ? number(minimum) : `de ${number(minimum)} a ${number(maximum)}`} ${unit}`;
}).join(', ');
export const bodyText = ({ age, heightMetres, weightKg }: NarrativeBody) => [age !== undefined && `${number(age, 6)} ${age === 1 ? 'ano' : 'anos'}`,
  heightMetres !== undefined && `${heightMetres.toLocaleString('pt-BR', { minimumFractionDigits: 2 })} m`, weightKg !== undefined && `${number(weightKg)} kg`].filter(Boolean).join(' · ');

export const checkNarrativeSet = (value: ReusableSet<NarrativeRecipe>) => checkEnvelope(value, recipe => narrativeProblem(recipe) === '', 'nomes e características');

// Nome digitado precisa voltar igual; o sorteado, estar na lista; e idade, altura e peso, na mesma faixa. Idade congelada vem de fora e pode ser fracionada.
export function matchesNarrative(rows: { name: string; body?: NarrativeBody }[], typedNames: (string | null | undefined)[], recipe: NarrativeRecipe | undefined): boolean {
  if (rows.length !== typedNames.length) return false;
  const drawn = rows.filter((_, index) => !typedNames[index]?.trim()).map(row => row.name);
  if (rows.some((row, index) => typedNames[index]?.trim() && row.name !== typedNames[index]) || drawn.some(name => !recipe?.names?.includes(name))) return false;
  if (recipe?.uniqueNames && drawn.some((name, index) => drawn.indexOf(name) !== index || typedNames.some(other => other && same(other, name)))) return false;
  const inside = (value: number | undefined, range: Range | undefined) => range === undefined ? value === undefined : value !== undefined && value >= range.minimum && value <= range.maximum;
  return rows.every(({ body }) => !recipe?.bodies ? body === undefined : body !== undefined && recipe.bodies.some(band => inside(body.age, band.age)
    && inside(body.heightMetres, band.heightMetres) && inside(body.weightKg, band.weightKg)
    // A sobra de precisão do navegador não pode recusar um valor que está exatamente na borda.
    && (!band.weightPerSquareMetre || body.weightKg! / body.heightMetres! ** 2 >= band.weightPerSquareMetre.minimum - 1e-9 && body.weightKg! / body.heightMetres! ** 2 <= band.weightPerSquareMetre.maximum + 1e-9)));
}
