import { checkSet, equipmentPositions, integrityText, modelName, occasionalText, profileText, rarityName, type EquipmentRecipe } from './equipmentSets';
import { ReusableSetPanel } from './ReusableSetPanel';

// Guardar e usar conjuntos. Nenhum item existe antes de o mestre confirmar as fichas.
export function EquipmentSetPanel({ models, ...rest }: {
  campaign: string; revision: number; disabled: boolean; models: { id: string; version: string; name: string; rarity: number }[];
  recipe: EquipmentRecipe | null; onUse: (recipe: EquipmentRecipe) => void;
}) {
  return <ReusableSetPanel {...rest} library="equipment-sets" title="Conjuntos de equipamento" heading="Conjuntos reutilizáveis" check={checkSet}
    intro="Escolhas guardadas nesta campanha, só para o mestre. Um conjunto não é um item: usar um só preenche a escolha acima. Salvar cria versão nova e guarda as anteriores."
    used="Nada foi entregue: prepare as fichas e confirme."
    describe={recipe => <><p>{recipe.assisted ? 'Alternativas para sortear por NPC; a mochila vai para todos.' : 'O mesmo conjunto para todos.'}</p>
      <ul>{recipe.items.map((row, index) => <li key={JSON.stringify([index, row.modelId, row.version, row.placement])}>{modelName(row, models)} · {equipmentPositions[row.placement]} · {row.quantity} un.{integrityText(row)}{occasionalText(row)}{profileText(row)}</li>)}</ul>
      {recipe.rarityWeights && <p className="muted">Pesos digitados: {recipe.rarityWeights.map(row => `${rarityName(row.rarity)} peso ${row.weight}`).join(', ')}</p>}
      {recipe.legendary && <p className="muted">Peça lendária: {recipe.legendary.percent.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}% por NPC{recipe.legendary.maximumPrice === undefined ? '' : `, com o conjunto da lendária até ${recipe.legendary.maximumPrice.toLocaleString('pt-BR')}`}</p>}</>} />;
}
