# Protocolo de operação e retomada — quota curta do Codex

**G09-00 externo, sem autorização funcional.** Este protocolo é proposta técnica para executar o planejamento já aprovado sem dependência do contexto do Codex. Gustavo informou ~25% semanal restante, não é garantia de capacidade. O pacote deve ser revisado antes de qualquer GO de implementação. Fonte de verdade: arquivos versionados do repo, código, testes, decisões e handoff, não lembrança do agente.

## 1. Instalação documental por Gustavo/Leo, sem gastar Codex

Descompactar o ZIP em uma pasta temporária. Conferir `MANIFEST.sha256` no pacote; ele lista os arquivos de conteúdo, não a si próprio. No repo Windows `C:\Users\Gustavo\Desktop\dual`, confirmar HEAD, formato SHA-256, branch, status e ausência de merge/rebase em andamento. Não fazer checkout/reset/pull automático se houver alterações. A integração é SOMENTE documental, após revisão; o destino proposto é `docs/fase09/`. Exemplo PowerShell abaixo assume que `$pkg` aponta para a pasta extraída que contém `docs` e `README.md`. Não executar se destino já existir: revisar diferenças primeiro.

```powershell
Set-Location 'C:\Users\Gustavo\Desktop\dual'
git rev-parse HEAD
git rev-parse --show-object-format
git status --short --branch
# Comparar com HEAD 9f12a43e8a805dfb5c1e74c8d81d88bb532af1d795089b2c8219b3249c0abc06
# Se houver divergência ou mudanças não reconhecidas, PARAR e revisar.
$pkg = 'C:\CAMINHO\Dualidade_Fase09_G09-00' # substituir pelo caminho real
if (Test-Path '.\docs\fase09') { throw 'Destino existente: revisar manualmente; não sobrescrever.' }
Copy-Item -LiteralPath (Join-Path $pkg 'docs\fase09') -Destination '.\docs\fase09' -Recurse
git status --short
git diff --check
```

`git diff --check` não abrange arquivos não rastreados; conferir conteúdo/manifesto também. Não substituir os documentos antigos; acrescentar referência ao pacote em `docs/planejamento-fase-09.md`, `AGENTS.md` e/ou handoff somente no recorte documental aprovado, preservando histórico e aviso de GO pendente. Caso Gustavo aprove consolidar documentos, commit local seletivo em português e checkpoint `git archive HEAD` conforme protocolo existente; não stage/commit/push sem aceite específico. O pacote externo não afirma ter alterado o repo.

## 2. Escolha da próxima e possivelmente última sessão Codex

Recomendação: **sessão nova e curta**, somente G09-01a depois de G09-00 revisado/integrado e GO específico. Nível de raciocínio médio para o microrecorte puro; selecionar modelo de coding de maior qualidade disponível dentro da quota (não pressupor nomes/entitlements atuais). Subir esforço apenas se necessário e ainda houver margem. Não mandar chat gigante, 233 decisões em prompt mais histórico inteiro; apontar arquivos, recorte, testes e stop condition. A sessão não tem de usar toda quota restante. Prompt pronto no arquivo `05-prompt-codex-G09-01a.md`; NÃO executar até autorização.

Se houver dúvida sobre um contrato, registrar e parar apenas na parte afetada. O Codex não deve consumir uma sessão inteira revisando conteúdo reservado, propondo novas regras ou criando UI/DB. Não fazer commit automático, nem alterações de pipeline para esconder falhas.

## 3. Handoff obrigatório escrito desde o início

Antes de alterar código, criar um registro local `docs/fase09/execucao/G09-01a-handoff.md` (ou caminho equivalente aprovado), com:

```text
Lote autorizado / microstep:
Autorização do diretor (referência, data, escopo):
HEAD completo / branch / object format / status inicial:
Documentos e decisões relevantes:
Limites do recorte e arquivos planejados:
Testes planejados e ambiente:
Último estado verificável: nenhum código alterado
Próxima ação concreta:
Pendências / perguntas / riscos:
```

Atualizar **antes de cada alteração estrutural e depois de cada microstep concluído**, não somente ao final. Cada atualização deve registrar arquivos criados/alterados (incluindo untracked), motivo, contratos atendidos, comandos/testes reais + exit codes e caminhos de logs, estado compilável ou não, falhas conhecidas, último ponto verde, trabalho restante e próximo comando/arquivo. Estado não testado deve ser explicitamente marcado. Se sessão interromper no meio, o último checkpoint continua útil; os arquivos locais posteriores são trabalho parcial a investigar. Nunca presumir que um relato em chat prova que código foi salvo.

## 4. Checkpoint durável sem depender de commit

A cada microstep coerente, gerar snapshot externo em `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\F09\` com identificador de lote e sequência. Preferir pacote de arquivos alterados + manifesto; preservar bytes exatos e todos os novos arquivos, relação de exclusões/renames quando autorizados, diff binário tracked, HEAD base e status. `git diff` por si só **não inclui untracked**; `git archive HEAD` por si só **não inclui candidato não commitado**. Nunca apresentar um archive de HEAD como candidato com mudanças não commitadas. Se houver arquivos de usuário anteriores, não incluí-los automaticamente nem apagar: distinguir escopo do lote no status inicial.

O snapshot deve conter `handoff.md`, manifesto (caminho relativo, SHA256, tamanho, operação create/modify/delete), patch tracked quando útil, arquivos novos/modificados e evidência de testes sanitizada. Verificar por extração temporária e hashes, sem aplicar sobre repo ativo automaticamente. Não incluir `.env`, credenciais, DB, `.git`, `.tools`, bin/obj/node_modules, histórico privado, catálogo reservado ou logs com segredo; nunca executar limpeza destrutiva para criar snapshot. Se impossível empacotar antes do limite, salvar handoff e arquivos e registrar a falta; não afirmar verificação inexistente. Checkpoint final de commit local após aceite explícito usa `git archive` e manifesto do HEAD; candidato não commitado tem etiqueta diferente.

## 5. Retomada por Leo/Gustavo (sem Codex)

1. Conferir status/HEAD real, ler handoff e comparar com último snapshot, inclusive untracked. Não resetar working tree ou sobrescrever trabalho parcial. Se houver divergência, preservar cópia e reconciliar.
2. Identificar último microstep realmente testado e alterações posteriores não verificadas. Reexecutar testes focados e reproduzir falhas; não assumir que a última mensagem do Codex é o estado real.
3. Ler arquivos reais (repo local compartilhado via anexos/ZIP ou trechos/diff fornecidos pelo usuário). Leo nesta conversa não tem acesso ao disco Windows remoto; pode editar cópia no ambiente atual e devolver patch/arquivos para aplicar, Gustavo executa comandos/valida no PC. Não prometer executar no PC sem ferramenta disponível.
4. Completar apenas o microstep autorizado. Registrar diff, testes, limitações, nova versão do handoff e manifesto. Se surgir decisão autoral, parar, perguntar ao diretor; não esperar quota voltar para continuar engenharia independente.
5. Dot/Leo audita contrato, fontes, invariantes e evidência, Gustavo aprova. Commit local e archive apenas se autorizado. Próximo lote exige GO novo. Se precisar voltar ao último verde, usar snapshot para comparar/restaurar seletivamente após autorização, não `reset --hard`.

## 6. Regra de parada objetiva para a sessão

G09-01a: entregar contratos mínimos, RNG de geração estável e derivação de sub-seeds, distribuição fixa/categórica, validação de pesos e testes puros. Nada mais. Se não couber, parar após último microstep coerente, com handoff e evidências, mesmo que não haja implementação completa. Não tentar compensar quota reduzindo testes, pulando gates, misturando lotes ou lançando um segundo agente sem autorização. Se limite interromper antes de resposta, o registro local e snapshot anterior permitem retomada.

Estado inicial deste pacote: G09-00 externo preparado; código F09 não alterado; G09-01a não iniciado; 1309 testes são baseline histórica, não teste deste pacote. Nenhum stage/commit/push/deploy realizado aqui.
