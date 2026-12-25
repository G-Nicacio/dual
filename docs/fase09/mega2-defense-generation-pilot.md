# G09-MEGA2 — Piloto defensivo de expansão do catálogo

Baseline ImmortalUI HF1: 2204 testes, 300 caminhos, evidencias-20261223-092615483.zip. Delegação autoral de 23/12/2026: revisão dos talentos e balanceamento experimental por Leo, sujeitos a playtest; nenhuma regra estrutural ou alteração de cânone presumida.

## Primeira ampliação experimental isolada

| ID | Efeito já executado e testado | Requisito | Escopo |
|---|---|---|---|
| DF08 | 25% menos desgaste defensivo convencional | DF06 | escudo/armadura disponíveis, não armas ou destruição direta |
| DF13 | +3 no acerto de contra-ataque proveniente de Aparo | DF11 | não concede ação/reação; não se aplica a ataques de oportunidade |
| DF18 | +1 no limite de falhas de sobrevivência | DF16 | fronteiras já implementadas de resolução; não modifica dado natural ou cura |

Fontes C47904, C47909, C47914 e C47880 (custo unitário), SHA256 c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a. Revisões, executores e definições originais intactos; ver respectivas entregas DF08/13/18. O escopo experimental é precisamente o já testado, não toda forma imaginável de desgaste, ataque ou morte. Não inventar equipamentos, oportunidade de Aparo ou condição de sobrevivência. Elegibilidade não equivale a utilidade tática assegurada.

`ReviewedDefenseGenerationPilot.Policies` oferece os 24 talentos convencionais mais três revisões defensivas exatas, somente com autorização operacional explícita; o gate de elegibilidade continua resolvido para a ficha real e suas dependências. `ChooseRecipe` é um entrypoint separado para humano ordinário e Avatar humano N1–N6. Exclui histórico e conflitos externos (não é resolvedor geral), requer contexto resolvido e usa amostrador amplo com domínio de seed próprio. Cada resultado continua sujeito à geração canônica e aos quatro orçamentos. Nenhum novo endpoint, importação, autorização, seleção de produção, alteração da instalação padrão ou mudança de stream legado. Não altera rascunhos persistidos.

## Critério de QA

Dez casos C# escritos: conjunto padrão permanece 24, humano piloto potencialmente 27, Avatar Sobrenatural N6 usa 24 pontos entre 27 elegíveis, fechamento do grafo e replay, seis revogações de raiz ou folha, ausência de autorização e bloqueio de plano ausente/N7. Os testes de execução anteriores continuam integrais. O piloto ainda não oferece prova de elegibilidade universal, balanceamento em campanha, equipamento útil ou confirmação persistente. Nenhuma promoção padrão; não contar estes três como opções instaladas para o gerador de produção. EN16 tem escopo parcial; CJ01–05 exigem revisão dos gates de acesso/conhecimento e utilidade antes de inclusão em outro perfil. Imortalidade, híbridos e demais condições fora deste piloto. N7–N10 continuam bloqueados; orçamento 40 em N10 exige mais opções e autoridade, não apenas contar IDs.
