# Testes completos no Windows

26/12/2026. Autorizados pelo Gustavo na seção 7 do parecer de 26/12/2026, só com banco separado do da campanha. Windows 11 Pro 10.0.26300, .NET SDK 10.0.405, Node 24.21.0, Git 2.56.1, PostgreSQL 18.7.

## Isolamento

- Clone próprio, sem `.env`, e cluster novo do PostgreSQL em pasta própria, porta 54471. O da campanha fica na 54329.
- Antes de criar tabelas, as duas conexões dos testes foram lidas no próprio servidor: porta, pasta de dados, codificação UTF8 e zero tabelas. A regra era parar se algo não batesse.
- O site do Gustavo estava aberto na porta 5173 e não foi fechado. O navegador rodou em portas próprias.
- Nenhum processo dele foi encerrado. O repositório principal ficou limpo e no mesmo commit.
- **Ressalva:** na segunda rodada, a leitura ao vivo das conexões de cada API saiu vazia porque foi cedo demais. Só uma das oito partes foi conferida ao vivo; nas outras, a prova é a conexão fixada na configuração e as gravações em cada banco de teste.

## Resultado

| Etapa | Rodada 1, `9202c008` | Rodada 2, `130f54eb` |
|---|---|---|
| Compilação | 0 avisos, 0 erros | 0 avisos, 0 erros |
| Formato C# | limpo | limpo |
| Servidor com PostgreSQL | 2817 de 2817 | 2817 de 2817 |
| Node | 28 e 240, todos | 28 e 240, todos |
| Lint e build do site | limpos | limpos |
| Navegador, primeira passada | 168 de 169 | 169 de 170 |
| Navegador, repetição só do que falhou | falhou igual | passou |

**Falha da rodada 1:** `full-stack.spec.ts`, "confirmação, projeção e entradas adulteradas". Um endpoint de diagnóstico comparava a origem com a porta 5173 escrita no código e recusou a porta alternativa. A conferência geral de origem já cobre esse caminho e usa a configuração, então a cópia foi retirada. Passou na rodada 2.

**Falha da rodada 2:** `combat.spec.ts`, "L06 D/E: ativação, reconstrução Mestre…", passou dos 30 s com oito partes rodando juntas. Sozinho levou 7,2 s; na rodada 1, 5,7 s. A causa provável é a carga, sem prova.

## O que isto não prova

Não é homologação do catálogo, não mediu volume grande de NPCs e não rodou em outro Windows.
