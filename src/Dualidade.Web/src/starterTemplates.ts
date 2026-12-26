import { applyArchetypes, archetypes, type ArchetypeId } from './archetypes.ts';
import { conventionalMasteries } from './generationReview.ts';
import { toQuickTemplate, type TemplateRecipe } from './templateLibrary.ts';

// D09-159: quinze templates iniciais, um por arquétipo aprovado. São só leitura e iguais em toda campanha; o mestre altera a cópia, não o inicial.
// Quem mudar um valor daqui sobe a versão: a mensagem do formulário diz qual versão foi usada.
export const starterVersion = 1;
export const starterIds = Object.keys(archetypes) as ArchetypeId[];
export const starterName = (id: ArchetypeId) => archetypes[id].label;

// Âncoras e focos só dizem como a escolha inteligente mede a ficha: não concedem nem exigem nada, então o inicial os troca, mas avisa quais.
export type StarterResult = { recipe: TemplateRecipe; kept: string[]; replaced: string[] } | { error: string };
function replacedEvaluation({ optimization }: TemplateRecipe, attributes: string[]): string[] {
  if (!optimization) return [];
  return [...(optimization.attribute === undefined ? [] : [`ataque medido com ${attributes[optimization.attribute]}`]),
    ...(optimization.mastery === undefined ? [] : [`maestria medida ${conventionalMasteries[optimization.mastery]}`]),
    ...(optimization.focus ? ['focos da avaliação'] : [])];
}

// Os números abaixo são ponto de partida experimental, não balanceamento definitivo (observação do CCO, 26/12/2026).
// O inicial traz as preferências do arquétipo, a variabilidade padrão da tela e a escolha inteligente “Boa”, sem ataque nem maestria obrigatórios.
// Nível, Potencial, estoque, origem, sorteios autorizados, mínimos, máximos e exclusões são do formulário e passam sem mudança.
export function starterRecipe(id: ArchetypeId, current: TemplateRecipe, skillIds: string[], masteryIds: string[], attributes: string[]): StarterResult {
  const result = applyArchetypes(current, [{ id, weight: 1 }], skillIds, masteryIds);
  if ('error' in result) return result;
  const recipe: TemplateRecipe = { ...result.recipe, variability: .25, variabilityOverrides: { skills: 1 }, optimization: { quality: 60, coherence: 50 } };
  // Cada valor do formulário pode ser válido sozinho e a soma não; o servidor recusaria depois, então a tela recusa antes.
  if (!toQuickTemplate(recipe)) return { error: 'O formulário da receita tem um valor que não vale para um template. Corrija-o antes; nada foi mudado.' };
  return { recipe, kept: result.kept, replaced: replacedEvaluation(current, attributes) };
}
