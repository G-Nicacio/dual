using Dualidade.Domain;

namespace Dualidade.Rules;

// Diretriz de 27/12/2026, §4: só o que foi comprado volta para a mesa. Aprendizado natural, treino e concessão ficam onde estão, e
// registro antigo que não deixa separar uma coisa da outra é protegido até o mestre o corrigir.
public static class RebalanceProvenance
{
    // PurchasedPoints é a prova do pagamento. Maior que o posto, veio de uma política antiga de custo, em que ponto não era posto.
    public static bool Protected(MasteryProgress progress) => progress.PurchasedPoints > progress.Rank || progress.PurchasedPoints < 0;
    public static int Learned(MasteryProgress progress) => Protected(progress) ? progress.Rank : progress.Rank - progress.PurchasedPoints;

    // Comprado é o que custou exatamente o preço do cadastro que a ficha guarda. Outra versão, outro preço, cadastro ausente ou natural elevado
    // junto não deixam provar: concessão especial e registro antigo caem aqui e ficam protegidos.
    public static TalentDefinition? Purchased(CampaignState state, TalentAcquisition talent) => talent.BudgetPotential is null
        && (state.TalentCatalog ?? []).Where(definition => definition.Id == talent.DefinitionId).ToArray() is [{ } only] && only.Version == talent.Version && only.Cost == talent.Cost ? only : null;
}
