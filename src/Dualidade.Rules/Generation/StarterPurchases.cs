using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Pedido explícito do mestre: as peças do candidato saem do estoque destes mercados, pagas com o dinheiro inicial que ele der a cada um.
public sealed record StarterPurchaseRecipe([property: JsonRequired] string[] Markets, [property: JsonRequired] long Budget);
public sealed record StarterPurchaseLine(string ModelId, string Version, string Name, string MarketId, string Market, int Quantity, long Total);
// Com Problem, a ficha não pode ser confirmada desse jeito; as linhas mostram até onde a compra chegou.
public sealed record StarterPurchasePlan(StarterPurchaseLine[] Lines, long Total, long Left, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Problem = null);

// ECO-18. A prévia faz a compra de verdade numa cópia descartada da campanha; a confirmação repete a mesma conta na gravação. Sem o pedido, confirmar uma ficha nunca compra nada.
public static class StarterPurchases
{
    public const string Reason = "Geração: compra do equipamento inicial confirmada pelo mestre";
    public sealed record Outcome(CampaignState State, StarterPurchasePlan Plan, IReadOnlyDictionary<Guid, string> Implants);

    public static string? Error(CampaignState state, StarterPurchaseRecipe? recipe) => recipe is null ? null
        : recipe.Budget is < 0 or > 1_000_000_000_000 || recipe.Markets is not { Length: > 0 and <= 200 } || recipe.Markets.Any(id => id is null) || recipe.Markets.Distinct(StringComparer.Ordinal).Count() != recipe.Markets.Length ? "generation_purchase_invalid"
        : state.Economy is null ? "economy_not_enabled" : recipe.Markets.Any(id => state.Economy.Markets?.Any(m => m.Id == id) != true) ? "economy_market_unknown" : null;

    // O personagem já existe em state. Devolve as cópias compradas no inventário dele, o dinheiro que sobrou na carteira e o estoque reduzido.
    public static Outcome Buy(CampaignState state, Guid character, StarterPurchaseRecipe recipe, ManualEquipmentRow[] equipment, CandidateCyberPlan? cybernetics)
    {
        var lines = new List<StarterPurchaseLine>(); var implants = new Dictionary<Guid, string>(); var left = recipe.Budget;
        Outcome End(string? problem = null) => new(state, new([.. lines], recipe.Budget - left, left, problem), implants);
        if (recipe.Budget > 0)
        {
            var paid = EconomyEngine.Apply(state, Guid.NewGuid(), new(EconomyAction.AdjustWallet, Reason: "Geração: dinheiro inicial", CharacterId: character, Digital: recipe.Budget));
            if (!paid.IsSuccess) return End(paid.Error);
            state = paid.Value!;
        }
        // Primeiro o que cabe no bolso e está na prateleira; entre os que servem, o mais barato.
        (string? Item, string? Problem) Take(string model, string version, string name, int quantity)
        {
            var sold = (state.Economy!.Products ?? []).Where(p => p.ModelId == model && p.ModelVersion == version).Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            var offers = recipe.Markets.Select(id => state.Economy.Markets!.First(m => m.Id == id)).Where(m => sold.Contains(m.ProductId) && m.Stock.Amount >= quantity)
                .Select(m => (Market: m, Quote: EconomyEngine.Price(state, new(EconomyAction.Buy, Reason: Reason, MarketId: m.Id, Quantity: quantity)))).Where(o => o.Quote.IsSuccess)
                .OrderBy(o => o.Quote.Value!.Total).ThenBy(o => o.Market.Id, StringComparer.Ordinal).ToArray();
            string? refusal = null;
            foreach (var (market, quote) in offers)
            {
                var command = Guid.NewGuid(); var total = quote.Value!.Total;
                var bought = EconomyEngine.Apply(state, command, new(EconomyAction.Buy, Reason: Reason, CharacterId: character, Digital: total, Quantity: quantity, MarketId: market.Id, ExpectedTotal: total));
                if (!bought.IsSuccess) { refusal ??= bought.Error; continue; }
                state = bought.Value!; left -= total; lines.Add(new(model, version, name, market.Id, market.Name, quantity, total));
                return ($"compra-{command:N}", null);
            }
            return (null, refusal == "economy_funds_short" ? "generation_purchase_over_budget" : refusal == "economy_trade_forbidden" ? refusal : "generation_purchase_unavailable");
        }
        foreach (var row in equipment)
        {
            // Loja vende peça nova: uma que já começa gasta não veio do estoque.
            if (row.MaximumIntegrity is not null) return End("generation_purchase_new_only");
            var (item, problem) = Take(row.ModelId, row.Version, row.Name, row.Quantity); if (item is null) return End(problem);
            state = state with { Assets = state.Assets! with { Items = [.. state.Assets.Items!.Select(i => i.Id == item ? ManualCandidateEquipment.Instance(row, character, item, Reason) : i)] } };
        }
        foreach (var piece in cybernetics is null ? [] : cybernetics.Implants.Prepend(cybernetics.System))
        {
            var model = (state.Cybernetics?.Catalog.Models ?? []).FirstOrDefault(m => m.Id == piece.ModelId && m.Version == piece.Version);
            if ((model?.Items ?? []).FirstOrDefault(i => i.Rarity == piece.Rarity) is not { } trade) return End("generation_purchase_unavailable");
            var (item, problem) = Take(trade.ModelId, trade.Version, piece.Name, 1); if (item is null) return End(problem);
            implants[piece.Installation] = item;
        }
        return End();
    }
}
