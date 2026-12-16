# Contrato geral de arquitetura e roadmap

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
