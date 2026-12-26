import type { Talent } from './mesa';
import { ReusableSetPanel } from './ReusableSetPanel';
import { checkTalentSet, preferenceText, type TalentRecipe } from './talentPreferences';

export function TalentSetPanel({ catalog, ...rest }: {
  campaign: string; revision: number; disabled: boolean; catalog: Talent[]; recipe: TalentRecipe | null; onUse: (recipe: TalentRecipe) => void;
}) {
  return <ReusableSetPanel {...rest} library="talent-sets" title="Conjuntos de preferências de talento" heading="Preferências reutilizáveis" check={checkTalentSet}
    intro="Preferências guardadas nesta campanha, só para o mestre. Usar um conjunto troca todas as escolhas acima: o que ele não cita volta para automático. Salvar cria versão nova e guarda as anteriores."
    used="Nenhum talento foi dado: prepare as fichas e confirme."
    describe={recipe => <ul>{recipe.preferences.map(row => <li key={row.id}>{preferenceText(row, catalog)}</li>)}</ul>} />;
}
