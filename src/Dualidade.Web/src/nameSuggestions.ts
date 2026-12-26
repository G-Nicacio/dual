// D09-198 e parecer de 26/12/2026, 6.1: nomes montados aqui mesmo, por sílabas e pela semente. Nada sai para serviço externo.
// Os estilos são só de som. Nenhum pertence a raça, povo ou cultura, e o sistema não associa nenhum deles a um NPC.
type Style = { label: string; starts: string[]; middles: string[]; ends: string[] };
export const nameStyles = {
  soft: { label: 'Suave', starts: ['Ae', 'Eli', 'Ila', 'Lae', 'Lio', 'Mae', 'Mire', 'Nae', 'Noe', 'Oli', 'Sae', 'Sele', 'Vale', 'Yle'],
    middles: ['la', 'li', 'mi', 'na', 'ne', 'ra', 're', 'ri', 'sa', 'the', 'vi'], ends: ['a', 'el', 'en', 'ia', 'iel', 'il', 'in', 'is', 'ora', 'yn'] },
  firm: { label: 'Firme', starts: ['Bar', 'Bran', 'Dar', 'Dro', 'Gar', 'Gor', 'Hal', 'Kar', 'Kor', 'Mor', 'Rag', 'Tor', 'Var', 'Vor'],
    middles: ['da', 'dra', 'ga', 'gra', 'ka', 'ma', 'na', 'ro', 'ta', 'tha', 'va'], ends: ['ck', 'd', 'dan', 'gar', 'k', 'mar', 'n', 'r', 'th', 'thor'] },
  sharp: { label: 'Cortante', starts: ['Ash', 'Eska', 'Ish', 'Iska', 'Kae', 'Kes', 'Kiri', 'Sha', 'Ska', 'Syl', 'Tis', 'Xan', 'Zer', 'Zi'],
    middles: ['ka', 'ki', 'ri', 'sha', 'ta', 'ti', 've', 'xa', 'za', 'ze'], ends: ['kan', 'kir', 'ra', 'ris', 'sh', 'ska', 'tis', 'x', 'z'] },
  solemn: { label: 'Solene', starts: ['Ada', 'Alde', 'Ama', 'Anse', 'Augu', 'Bene', 'Cassi', 'Corvi', 'Domi', 'Evan', 'Hono', 'Lucre', 'Octa', 'Vale'],
    middles: ['de', 'di', 'li', 'lia', 'ma', 'ne', 'ra', 'ri', 'ro', 'ti', 'vi'], ends: ['cius', 'dor', 'lia', 'mar', 'na', 'nor', 'ra', 'rio', 'ro', 'rus'] },
} as const satisfies Record<string, Style>;
export type NameStyle = keyof typeof nameStyles;
export const maximumSuggestions = 100;

// FNV-1a para a semente e SplitMix64 para a sequência: a mesma entrada dá a mesma lista em qualquer navegador.
const word = (1n << 64n) - 1n;
function draws(seed: string) {
  let state = 0xcbf29ce484222325n;
  for (const byte of new TextEncoder().encode(seed)) state = ((state ^ BigInt(byte)) * 0x100000001b3n) & word;
  return (count: number) => {
    state = (state + 0x9e3779b97f4a7c15n) & word;
    let value = state;
    value = ((value ^ (value >> 30n)) * 0xbf58476d1ce4e5b9n) & word;
    value = ((value ^ (value >> 27n)) * 0x94d049bb133111ebn) & word;
    return Number(((value ^ (value >> 31n)) * BigInt(count)) >> 64n);
  };
}

// Dois nomes iguais, ou um que já está na lista, são sorteados de novo. Aumentar a quantidade conserva os primeiros.
export function suggestNames(style: NameStyle, quantity: number, seed: string, taken: string[] = []): string[] {
  if (!Number.isInteger(quantity) || quantity < 1 || quantity > maximumSuggestions) return [];
  const { starts, middles, ends } = nameStyles[style], draw = draws(`names-v1/${style}/${seed}`), used = new Set(taken.map(name => name.toUpperCase())), names: string[] = [];
  const pick = (parts: readonly string[]) => parts[draw(parts.length)];
  for (let tries = 0; names.length < quantity && tries < quantity * 50; tries++) {
    const name = pick(starts) + (draw(2) === 0 ? '' : pick(middles)) + pick(ends);
    // Só som: três letras iguais, três vogais ou quatro consoantes seguidas e nome curto não servem.
    if (name.length < 4 || /(.)\1\1/iu.test(name) || /[aeiouy]{3}/iu.test(name) || /[^aeiouy]{4}/iu.test(name) || used.has(name.toUpperCase())) continue;
    used.add(name.toUpperCase()); names.push(name);
  }
  return names;
}
