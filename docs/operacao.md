# Operação: migração, backup, restauração e diagnóstico

## Comandos do servidor

Todos usam `ConnectionStrings__Dualidade` e terminam sem abrir porta.

| Comando | Efeito | Ambiente |
|---|---|---|
| `--migrate` | Aplica as migrações que faltam, em uma transação | Qualquer |
| `--seed-dev` | Migra e cria as contas fictícias | Só Development |
| `--backup <arquivo.zip>` | Copia todas as tabelas de um único instante, com a mesa aberta | Qualquer |
| `--restore <arquivo.zip>` | Restaura somente em banco vazio e confere as contagens | Qualquer |

Exemplo: `dotnet run --project src/Dualidade.Api -- --backup D:/backups/mesa.zip`. No Windows de desenvolvimento, `./scripts/dev.ps1 backup` grava em `.tools/backups`.

`/health/ready` só responde pronto quando o banco tem exatamente as migrações deste executável. A migração nunca volta sozinha: para voltar de versão, restaure o backup feito antes em um banco novo e aponte o executável anterior para ele.

**Guarde junto a pasta de chaves (`.keys`).** Sem ela os dados voltam, mas sessões abertas e códigos de convite já emitidos deixam de ser lidos. O arquivo de backup contém segredos do mestre e hashes de senha: trate como privado e nunca o coloque no repositório.

## Quanto a campanha guarda

- O documento vivo mantém os últimos 200 eventos de um combate aberto (turno atual inteiro) e 40 de um encerrado. Os anteriores vão para `campaign_combat_events` e aparecem em **Eventos anteriores**, com o mesmo sigilo.
- A auditoria completa fica em `campaign_events`; o documento vivo guarda só o que a correção do mestre ainda precisa consultar.
- São mantidos os 50 pontos de correção mais recentes por campanha. Os mais antigos são apagados.
- O documento tem versão. Um servidor mais antigo recusa um documento mais novo com `campaign_schema_unsupported`, em vez de lê-lo pela metade.

## Quando algo falha

Toda falha interna registra tipo, código e pilha com um identificador, sem o texto da mensagem, que poderia conter segredo da campanha. Quem está na tela continua vendo uma mensagem genérica.
