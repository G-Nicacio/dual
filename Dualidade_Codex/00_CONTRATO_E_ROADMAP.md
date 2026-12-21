# Fase 08 — encerramento definitivo aprovado

Gustavo (diretor/CEO) aprovou expressamente L11-QA-HF1 após auditoria independente de Leonardo (CTO), sem defeito bloqueante ou necessidade de HF2. **Fase08 tecnicamente encerrada:1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0,510,79s.** Os388 hashes funcionais homologados permanecem preservados. Consolidação local, push da branch de desenvolvimento, integração e push da main e checkpoint definitivo autorizados; sem deploy manual, force push, exclusão de branches ou implementação da Fase09.

[Encerramento e pendências](../docs/fase-08-encerramento.md) é a referência atual. Os registros abaixo são históricos; suas restrições operacionais incompatíveis foram superadas por este aceite. Conteúdo reservado continua excluído. Fase09 aguarda GO de implementação do diretor; sua preparação documental está autorizada após a consolidação integral da08.

## Registros históricos preservados

## L09-QA-HF1 — precedência em 20/12/2026

As quatro decisões complementares do diretor, em **20/12/2026**, são: (1) Bastion convencional → Fortaleza persistente → mitigações pessoais; (2) absorção proporcional por componente elegível em cada camada; (3) Klatka resolve o corpo completo dentro ou fora, com arbitragem persistente quando não houver posição válida; (4) queda sem Derrubado automático, com eventual Atletismo arbitrado pelo mestre, sem altura mínima ou CD universal inventadas. A decisão anterior de iniciativa permanece vigente e foi integrada às janelas antigas de ataque, manobra e Strahl, com revalidação entre participantes.

[Relatório atual](../docs/l09-qa-hf1-relatorio.md) · [ADR0026](../docs/decisions/0026-l09-qa-hf1.md). Candidato homologado, aguardando auditoria e aceite do diretor, sem stage/commit/push/deploy/L10/L11. Registros anteriores incompatíveis são históricos. Cronos/Thalya seguem discussão autoral, sem cadastro do pacto antigo.

## Decisões L09-QA FINAL — aprovadas pelo diretor em20/12/2026

Precedem as propostas/perguntas históricas incompatíveis. Cisza dura2 turnos normais próprios posteriores, Expert3, sem ativação/extras; Klatka é cubo fechado6×6×6m internos, resistência d20+Reflexos vs11+MOD(VON)+rank, manutenção no fim da próxima rodada global completa; Fortaleza Mestre principal/ref1600/capacidade2×, persistente no protegido; Bastion antes de mitigações pessoais; Rozbicie Mestre mundano tem referência/CD/alvo/integridade/fonte/motivo arbitrados pelo GM, sucesso destrói/falha25%; Doskonałość reduz residual de Kotwica pela metade, Hartowanie+10p.p., Expert/Mestre bônus opcional, Voo gratuito+50% racial, parâmetros individuais com fonte; queda floor(max(0,h−3)×HPmax/100) após a causa, geometria autoritativa; reações simultâneas seguem iniciativa fixada, salvo prioridade específica.

Não cadastrar o antigo pacto Cronos/Thalya: rework ainda em discussão como acordo voluntário, sem conteúdo particular autorizado. Preservar a infraestrutura genérica de incompatibilidade. [Implementação e limites atuais](../docs/l09-qa-final-relatorio.md); [ADR0025](../docs/decisions/0025-l09-qa-final.md). L09 candidato sem stage/commit; sem push/deploy/L10/L11.

## Registro anterior preservado (histórico)

# Contrato geral de arquitetura e roadmap

## Operação L09 — recorte autorizado

Diretor autorizou consolidar/exportar L08 após integridade e implementar/homologar os arsenais raciais suficientemente definidos de L09, incluindo Instinto e Voo no macrobloco A. Reutilizar Manifestation, Energy única, relógio/RNG/combate/arena/inventário/transação/projeção existentes. [Relatório L09](../docs/l09-relatorio.md) delimita o candidato; [inventário](../docs/l09-inventario.md) separa fixture de conteúdo e modos indisponíveis. L09 sem stage/commit até novo aceite; L10 apenas planejado, sem L10/L11/push/deploy. Nenhuma proposta experimental vira cânone automaticamente.

## Produto

Uma mesa digital para a campanha real, com fichas independentes, arena 2D com geometria espacial 3D, ações orientadas por dados, interface administrativa, controle de NPCs, geração de fichas, relatórios e laboratório isolado. A ambição visual é grande, mas a entrega inicial é web. Sem obrigação de reproduzir Expedition 33. O mestre arbitra conceitos narrativos não automatizáveis.

## Arquitetura recomendada (proposta)

Monólito modular ASP.NET Core/C# + PostgreSQL; frontend React/TypeScript; REST para consultas/comandos e WebSocket/SignalR para sincronização. Phaser ou PixiJS é escolha ainda aberta para a arena: validar licença, performance, interação e integração antes de fixar. Usar versões estáveis compatíveis com o ambiente real; não assumir infraestrutura existente. Não há necessidade de pesquisar ou contratar serviços pagos para começar.

```
src/
  Dualidade.Domain/           # tipos, invariantes, cálculos puros
  Dualidade.Rules/            # resolução, políticas, efeitos, RNG injetável
  Dualidade.Application/      # comandos, autorização, projeções, orquestração
  Dualidade.Infrastructure/   # PostgreSQL, persistência, migrações, outbox
  Dualidade.Api/              # REST, hubs, autenticação, composição
  Dualidade.Web/              # React, UI, mapa e tutoriais
  Dualidade.Simulation/       # runner headless, sem campanha real
  Dualidade.Tests/            # unidade, integração, replay, contratos
content/                      # catálogos versionados, não segredos públicos
docs/                         # especificações e ADRs
```

Dependência de negócio para dentro. O motor recebe estado + comando + versão de regras + RNG e devolve resultado/eventos ou falha, sem acessar banco, rede, UI ou relógio real. Aplicação valida ator, versão e janela do comando, persiste transacionalmente. Infraestrutura não decide regras. Bot e simulador consultam motor, não escrevem HP diretamente. Não é necessário adotar event sourcing integral: snapshot persistente + log de eventos estruturado e reproduzível é suficiente se os contratos de replay e auditoria forem preservados.

## Contratos comuns

- IDs opacos; campanha e recurso sempre delimitam o acesso. Instâncias e definições de catálogo separadas. Revisão imutável de regras/catálogo por encontro; alterações ordinárias valem no próximo combate. Mudança excepcional imediata exige prévia, escopo, confirmação e evento de migração; não reescrever dados passados.
- `Command`: idempotency key, ator autenticado, campanha/encontro, ação, parâmetros, expectedRevision, contexto de reação se aplicável. `Event`: id, sequência crescente por encontro, causalId/actionId, versão, tempo de jogo, origem/alvo, payload tipado, projeção autorizada. `Result`: estado/efeitos conhecidos, erros seguros, nova revisão. Nomes são propostas.
- Prévia sem mutação e sem rolar dados. Confirmação revalida a revisão, recursos, permissões, alvo, geometria e janela. Comando inválido não consome ação/energia/RNG. Repetição retorna resultado já confirmado; concorrência não duplica gastos. Comando e eventos/outbox persistidos juntos.
- Separar estado narrativo (tempo de jogo), relógio real (timeout técnico) e animação (não governa regras). Reações e escolhas pendentes são estados persistentes reconectáveis. Não exigir que pessoa real recite em voz alta dentro de timeout real do navegador.
- Rollback do mestre: registrar correção/undo auditável, invalidar ou reconciliar descendentes dependentes, recalcular projeções/estatísticas, não deixar efeito duplicado. Estratégia de undo simples por snapshot em fronteira segura é aceitável no MVP; evitar promessa de reversão arbitrária de causalidade.
- Todo cálculo usa números finitos e política de arredondamento comum. Use decimal/racional quando útil para recursos e tempo; log2/sqrt com testes de fronteira; overflow detectado. Dados de 2 milhões são válidos, não limite superior artificial.
- Segurança por padrão: deny by default, checagem de objeto/campo/ação em toda entrada; eventos/projeções específicas do destinatário. Recursos secretos 404 indistinguível de inexistente; 403 para conhecidos. Não empacotar catálogo secreto em assets públicos.

## Marcos de entrega

**M1 (00–04):** repositório funcional, login e campanha, ficha válida, catálogo e inventário, descanso calculável. **M2 (05–07):** duelo manual completo sincronizado entre mestre e jogadores, arena com pathfinding e interrupções. **M3 (08):** capacidades raciais e sobrenaturais parametrizadas, exceções e controle manual. **M4 (09–10):** lotes de NPCs e combate automatizado. **M5 (11–12):** relatórios, simulações reproduzíveis, onboarding, hardening e publicação controlada.

Não bloquear M1 com fichas definitivas de Brigitte, Noressa ou Myrka; usar fixtures anônimas. Não bloquear M2 com partículas cinematográficas. M3 pode importar conteúdo em lotes validados. Preservar registro de eventos desde M1 e interface de controlador desde M2 para não refatorar tudo ao chegar no bot.

## Definição de pronto comum

Código e migrações versionados; contrato e ajuda atualizados; testes de regressão executados; falhas/pendências explicitadas; autorização em backend; nenhuma mudança involuntária de cânone; instalação e execução reproduzíveis. A fase entrega algo verificável, não apenas stubs ou telas decorativas. O mestre aprova antes da próxima fase.

## Reconciliação confirmada — 15/12/2026

Classe histórica permanente, acesso atual e teto natural separados. Custos/sobrecarga associados à identidade persistente da manifestação; revisão ou interface não reinicia contador. Conhecimento/uso comum de Relíquia por portador no vínculo difere de consentimento de cada Liberação. Definições e instâncias continuam imutáveis/reconectáveis, com projeção autorizada e restauração em fronteira segura. Campos legados não reconstruíveis exigem decisão explícita, preservando valor e evidência; não inferir classe histórica ou distribuir sobrecarga global entre poderes.

Extensões futuras da08 devem distinguir tipo/natureza/origem de dano (Radiante não implica divino), pré-requisitos de talento não-ID, gatilhos/ações e custos compostos, impacto/residual/custo vital, agendas de turno/rodada/segundos, dependências e encerramentos persistidos. Esses contratos não autorizam executar ou importar poderes. Prioridade autoral e critérios de maturidade conforme normas §9 e catálogo §9. Fase08 e09–12 sem autorização, sem push/deploy.

Reconciliação R16(16/12/2026): nível por marcoGM, sem XP geral ativo; preserva histórico e teto natural4/6 ou6/10 ao perder acesso. Controle discreto0–4, primeiro Eco+1 único; consentimento retirado não encerra Liberação ativa. Demais decisões e alcance em normas§10/ADR0011. Nenhum lote08, inclusiveL00/L01, nemAnalytics está autorizado.
