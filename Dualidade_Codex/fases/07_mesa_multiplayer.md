# Fase 07 — Mesa multiplayer e ferramentas do mestre

**Dependências:** 01–06.


## Escopo
Unir fichas, regras e arena em sessão jogável. O mestre mantém autoridade, não precisa editar banco para arbitrar.

## Funcionalidades
- Criar encontro, escolher mapa e participantes, facções/alianças, posição e iniciativa, início/fim, pausa, turno extra autorizado, seleção de controladores e regras fixadas por encontro. Templates de encontros podem vir depois; não copiar estado secreto entre campanhas.
- HUD jogador: HP/Energy, ações restantes, iniciativa e movimento, manifestações autorizadas, inventário, condições, histórico de eventos, defesa/reação via popup persistente. Confirmações antes de gasto/rolagem; prévia não garante dano futuro. Dados físicos inseridos só por fluxo autorizado. Animação não bloqueia estado do servidor indefinidamente.
- Mestre: editar/consultar ficha, conceder aprendizagem de maestria, subir nível por marco (+1 com motivo/prévia), talentos, itens, conhecimento, primeiro Eco, consentimento de Liberação, condições, cura/dano e recursos; alterar posições, terreno e entidades; pressão energética narrativa (usar testes/condições/dano manual existentes). Overrides exigem motivo e confirmação, eventos auditados. Controle de versão excepcional em combate com prévia de migração.
- Descanso coletivo com configurações por jogador conforme fase 03; popup individual. Trocas de ficha independentes sem recarga; mestre confirma estado transferido quando pertinente. Ajuda contextual e glossário em todos os fluxos novos.
- Sincronização: snapshot autorizado + eventos em sequência, detectar lacunas, reconnect/ressincronizar, revogação e pausa. Comandos com chave idempotente e revisão; broadcast após commit. Janelas de reação e planos sobrevivem reconnect. Não cronometre regra de jogo pela latência. Visibilidade por participante em cada evento.
- Desfazer/corrigir: fronteira segura, mestre vê prévia dos efeitos dependentes, confirma; projeções e estatísticas futuras refletem correção. Não reverter eventos de terceiros silenciosamente.

## Aceite
Teste E2E com mestre+2 jogadores em abas distintas: entrar, iniciar, planejar, confirmar movimento/ataque, reagir, dano, fim de turno, corrigir ação e descansar. Duplo clique não duplica; desconexão durante reação não perde janela; duas confirmações concorrentes não gastam duas vezes; tela de jogador não revela informação oculta. Entregar primeira versão jogável manual, sem depender dos bots.

## Reconciliação retroativa — 15/12/2026

Classe histórica/acesso/teto, acúmulos por manifestação e prova de uso comum por vínculo devem participar do snapshot, correção segura e invalidação de confirmações. Reconexão/reenvio não reinicia contador nem duplica prova de uso/custo. Projeções só mostram políticas/custos/contadores conhecidos; contexto secreto e legado privado não vazam por nomes, erro, sequência ou fingerprint. Permissões atuais e cursor RNG não retrocedem ao corrigir estado. Legado exige resolução explícita autorizada e auditada, nunca preenchimento silencioso. Ver RC-X01 e casosA–C na matriz; não constitui execução/aceite deles nem GO08.
