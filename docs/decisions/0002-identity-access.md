# ADR 0002 — Identidade, campanhas e projeções por destinatário

Data: 15/12/2026. Status: implementado localmente, aguardando aceite da fase 01. Fase 00 aprovada pelo diretor nesta conversa.

## Contexto e escopo

Não havia provedor de identidade, usuários, campanhas ou mecanismo de permissão existente. Manter a stack e a fundação aprovadas. Fase 01 exige sessão, mestre e dois jogadores, convites, atribuição/revogação, conhecimento separado de controle, projeções seguras e reconexão. Não antecipar ficha mecânica ou combate.

Alterações recentes do autor em regras, catálogo, fases 05/08 e matriz R015–R027 foram lidas e preservadas: Hartowanie permanece para as fases autorizadas correspondentes. Não executar esses testes antecipadamente nem declarar seus resultados aprovados.

## Identidade

Usar Cookie Authentication, Antiforgery, Data Protection, Rate Limiting e PasswordHasher do ASP.NET Core, sem novo serviço pago ou provedor externo. A aplicação atualmente atende navegadores. Sem cadastro público: conta é provisionada pelo operador; convite vinculado ao e-mail concede apenas participação como jogador. Criar campanha concede mestria apenas nessa campanha, sem papel administrativo global.

Cookie carrega um identificador de sessão protegido; o banco guarda seu hash SHA-256, usuário e expiração. Principal é reconstruído pela sessão atual em cada requisição. Logout remove a sessão no servidor e encerra suas assinaturas; replay do cookie não reabre acesso. Cookies HttpOnly/SameSite Strict e Secure fora de Development, sem localStorage. Sessão de 8h, sem sliding expiration. Senhas com hash/salt versionados pelo framework, bloqueio de um minuto após cinco falhas e limite de 30 tentativas por IP/minuto.

POSTs da API exigem antiforgery, inclusive login/logout. Handshake de hub é autenticação + origem permitida; suas únicas operações são leitura/assinatura, não mutações. Chaves Data Protection persistem fora do frontend em `.keys`, ignoradas pelo Git. Em desenvolvimento a proteção em repouso depende das permissões locais; estratégia de chaves/HTTPS/hospedagem é parte do posterior processo de publicação, sem produção nesta entrega.

Referências: [Cookie Authentication](https://learn.microsoft.com/aspnet/core/security/authentication/cookie), [Antiforgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery), [autorização SignalR](https://learn.microsoft.com/en-us/aspnet/core/signalr/authn-and-authz?view=aspnetcore-10.0). SignalR não revalida automaticamente alterações de grants num principal conectado; por isso cada envio verifica dados atuais.

## Dados e autorização

Migração 002 adiciona usuários, sessões, snapshots de campanhas, recibos, eventos append-only e outbox. A migração 001 foi preservada; o runner aplica versões ordenadas com checksum e transação. O snapshot de campanha contém Membership, CharacterAccess, VisibilityGrant, Knowledge, Notification e AuditEntry tipados. JSONB é a persistência inicial do agregado sob lock de campanha, sem motor de regras dependente de DB.

`AccessPolicy` é a única projeção allowlist usada por consultas, busca, exportação, notificações, ajuda e hub. Controle de ficha permite notas do controlador; não concede notas de mestre ou conhecimento arbitrário. Recursos públicos são públicos somente aos membros da campanha. Mestre administra apenas campanhas das quais é mestre. Bots não receberam identidade/papel especial ou bypass; delegação por encontro só será implementada quando houver encontros/controladores.

Recursos secretos/inexistentes e campanhas não autorizadas devolvem o mesmo 404 JSON. Recurso conhecido sem permissão de mutação devolve 403. Visão do jogador não contém auditoria, membros/convites, revisão global, IDs/atalhos ocultos, notas do mestre ou totais de segredos. Revisões de fichas em leitura são constantes; alteração em campo privado não funciona como contador lateral. Notificações por destinatário são novamente filtradas conforme a visibilidade atual.

Registros protegidos têm categorias para catálogo, mapa, histórico, dados, ajuda e relatório. São conteúdo textual com conhecimento individual/visibilidade de campanha, sem implementar os motores dessas fases. Conteúdo nunca vira HTML/script executável. Fichas são identidades independentes com notas e atalhos, sem HP/Energy inventados. Abrir atalho não emite comando, copia estado ou restaura recurso.

## Comandos e entrega

Ator exclusivamente da sessão. Todo comando mutável verifica campanha, ação, objeto, campos e destinatário; alterações administrativas exigem mestre. Jogador controla apenas notas de ficha atribuída. Convites randômicos de 256 bits, hash no registro, expiração de 48h, uso único e revogação. Recibo guarda código protegido por Data Protection para permitir repetir a resposta original sem persistir token em claro. Link usa fragmento, não query.

Comandos de campanha serializados sob lock; snapshot/evento/recibo/outbox são gravados juntos. Criação de campanha também tem chave idempotente, nome original e evento causal. Replay de recibo exige autorização atual. UI preserva chave, parâmetros e revisão após falha de rede, mesmo recebendo revisão posterior pelo hub; erro de revisão explícito permite nova confirmação com dados atuais.

Sem broadcast de payload bruto para grupos. Hub calcula cada projeção lendo o estado sob o lock de campanha e envia **fora** dele, em ordem por conexão e com prazo de 5 segundos (revisto em 25/12/2026, [ADR 0033](0033-operacao-minima.md); antes o envio segurava o lock e uma conexão lenta parava a mesa). Uma projeção lida antes da revogação ainda pode chegar logo depois dela; nenhuma leitura posterior inclui o conteúdo. Frames já enviados anteriormente não podem ser retirados da rede ou da memória de quem tinha acesso legítimo. Após revogação, novos envios não incluem o conteúdo; UI apaga a visão antiga. Projeções idênticas não geram mensagens por mudanças apenas secretas. Reconexão consulta estado/permissão atuais, sem replay de payload antigo.

Outbox durável processada localmente com entrega pelo menos uma vez e comparação de projeções por conexão. Notificações privadas são retomáveis pelo snapshot. Auditoria guarda sequência, commandId, versão técnica `identity-1`, tempo de jogo sem avanço nesta fase, ator, ação, objeto e destinatário. Não há undo arbitrário ou reconstrução completa de conteúdo passado; a fase 07 definirá correções de cena e os contratos de replay correspondentes.

## Limites

- Sem OAuth, cadastro público, e-mail automático, recuperação/troca de senha ou administração global. O provisionamento preserva contas existentes; fixtures nunca devem virar contas de produção.
- Sem importação canônica, cálculos de atributos/HP/Energy, cópia de recursos, múltiplas almas, bots ou arena. Casos S005 usam registros anônimos.
- Snapshot JSONB com lock por campanha prioriza consistência e simplicidade local. Indexação e particionamento de agregados ficam para carga real demonstrada, sem antecipar microserviços.
- CI remoto configurado; apenas execução local pode ser afirmada até observar o workflow no GitHub.
