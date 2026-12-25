# MEGA2 — DF13 Riposte

Baseline AvatarDefensiveWear HF1 homologada: 1913 testes, 250 caminhos, evidencias-20261223-034028210.zip. Fonte C SHA256 c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a, C47909: **DF13 Riposte — Contra-ataques provenientes de Aparo recebem +3 no acerto.** Requisito DF11; custo 1 (C47880).

Executor experimental `g09-riposte-1`. O único produtor de `ActionPlan.Counter = true` é o contra-ataque interno após Aparo na resolução de ataque; nenhum novo parâmetro de rede. Aplica +3 à soma convencional de acerto exclusivamente nesse caminho, com aquisições exatas e autorização operacional atual de DF11 e DF13. Não muda dado natural, críticos, ações, reações, dano, critérios de Aparo, ou acerto de ataques comuns/oportunidades. A rolagem fixada existente conserva o total já calculado. O efeito não concede contra-ataques novos. DF14 fica de fora: o dado adicional de dano depende de fronteira própria de definição/execução, sem presumir faces ou seleção de dados.

A definição pode ser importada e autorizada explicitamente; não entra no catálogo instalado ou na política de geração. Nenhum dos 24 talentos padrão foi alterado. A fila inicial de 16 candidatos é uma prioridade, não uma restrição autoral: DF13 foi escolhido fora dela por possuir um caminho de execução inequívoco. DF07, MB06–10, EN06–09, MT01–05 continuam com as lacunas documentadas na entrega anterior. Não se presume regra nova. N7–N10 continuam bloqueados.

QA: 11 casos C# (acerto, seis gates, duas fronteiras de ataque, natural 1, definição e não promoção). 90 Node no container; C#, formato e Chromium dependem do DEV.
