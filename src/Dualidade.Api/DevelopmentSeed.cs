using Dualidade.Application;
using Dualidade.Infrastructure;

namespace Dualidade.Api;

public static class DevelopmentSeed
{
    public static async Task Run(IServiceProvider services, IConfiguration configuration)
    {
        var password = configuration["Development:SeedPassword"] ?? throw new InvalidOperationException("Defina Development__SeedPassword com uma senha fictícia de pelo menos 12 caracteres.");
        var accounts = services.GetRequiredService<AccountStore>(); var store = services.GetRequiredService<CampaignStore>();
        var service = services.GetRequiredService<CampaignService>(); var codes = services.GetRequiredService<IInviteCodec>();
        var gm = await accounts.Provision("gm@dualidade.test", "Mestre de teste", password);
        var a = await accounts.Provision("a@dualidade.test", "Jogador A", password);
        var b = await accounts.Provision("b@dualidade.test", "Jogador B", password);
        var campaign = await store.Create(gm.Id, Guid.Parse("00000000-0000-4000-8000-000000000100"), "Mesa fictícia", default);
        for (var index = 0; index < 2; index++)
        {
            var player = index == 0 ? a : b;
            // Convites de fixture estáveis e sem alterar acessos em seeds posteriores.
            var id = Guid.Parse($"00000000-0000-4000-8000-{101 + index:000000000000}");
            var command = new CampaignCommand(id, 0, CampaignAction.CreateInvite, Email: player.Email);
            var receipt = await service.Execute(campaign, gm, command with { ExpectedRevision = index * 2 });
            if (!receipt.IsSuccess) continue;
            var code = codes.Unprotect(receipt.Value!.ProtectedInviteCode!);
            await service.Execute(campaign, player, new(Guid.Parse($"00000000-0000-4000-8000-{201 + index:000000000000}"), 0, CampaignAction.AcceptInvite, InviteCode: code));
        }
    }
}
