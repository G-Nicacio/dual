// Conjuntos guardados pelo mestre: o mesmo envelope para equipamento e para preferências de talento.
export type SetPin = { setId: string; revision: number };
export type ReusableSet<Recipe> = SetPin & { latestRevision: number; name?: string; recipe?: Recipe; problem?: string };
export type SetPage<Recipe> = { currentCampaignRevision: number; items: ReusableSet<Recipe>[]; unreadable: number; next: string | null };

// Com receita há nome; sem receita há o motivo. O conteúdo da receita é conferido por quem a conhece.
export function checkEnvelope<Recipe>(value: ReusableSet<Recipe>, validRecipe: (recipe: Recipe) => boolean, library: string): ReusableSet<Recipe> {
  if (typeof value.setId !== 'string' || !Number.isInteger(value.revision) || value.revision < 1 || value.latestRevision < value.revision || (!value.recipe && !value.problem)
    || (value.recipe && (typeof value.name !== 'string' || !validRecipe(value.recipe))))
    throw new Error(`A resposta da biblioteca de ${library} não tem o formato esperado. Nada foi alterado.`);
  return value;
}
