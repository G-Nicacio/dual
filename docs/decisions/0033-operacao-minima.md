# 0033: consertos da auditoria e operação mínima

Data: 25/12/2026. Autorização do Gustavo: etapas 1 e 2 do roadmap, com liberdade de arquitetura. As regras de jogo abaixo são decisões dele.

## Regras de jogo

- **Proteção anatômica:** o defensor escolhe o membro a cada golpe. Só membro funcional; cabeça e tronco nunca. No empate, a proteção vence. Substitui a escolha automática da primeira região do ADR 0007. Contrato: `CombatAction.ResolveAnatomyProtection` (40).
- O HP é aplicado antes da escolha e nunca muda por causa dela. Recusar não rola dado. Quem morreu no golpe não escolhe. Durante Trwanie, o ferimento escolhido entra no impacto adiado. Se o golpe abre a regeneração de último instante, o ferimento espera a resposta: primeiro o HP é liquidado, depois vem a escolha, e quem morreu ao recusar fica com o ferimento onde acertou.
- **Experiência:** encerrar combate não distribui XP. Pedidos antigos com esse campo são recusados com `combat_experience_retired`.

## Arquitetura

- **Entrega:** o lock da campanha cobre só a leitura, incluindo a do arquivo de eventos: autorização e página de histórico saem do mesmo instante, e uma revogação não deixa passar evento criado depois dela. Cada conexão recebe em ordem, em paralelo com as demais, com prazo de 5 segundos; quem estoura é desconectado e ressincroniza.
- **Correção do mestre:** editar notas, ficha descritiva, registros, convites e nome da campanha não impede mais desfazer. Essas mudanças são mantidas, e a prévia diz quais.
- **Retenção:** `CampaignRetention` decide, em função pura, o que fica no documento vivo. Nada de auditoria ou combate é apagado; só pontos de correção além de 50.
- **Repetição de comando:** uma reação já aplicada devolve o próprio recibo se o envio for repetido, enquanto a pessoa ainda controlar quem agiu.
- **Tela:** a queda de conexão oculta a visão antiga sem desmontar formulários. O gerador mantém nomes e escolhas quando a mesa muda; antes de salvar, confere na revisão atual que os candidatos continuam idênticos.

## Limites conhecidos

- Os pontos de correção continuam cópias completas do estado.
- O método principal de comandos continua grande; não foi dividido nesta entrega.
- Atualizar para a migração 011 não reduz campanhas antigas na hora: cada uma encolhe no próximo comando.
