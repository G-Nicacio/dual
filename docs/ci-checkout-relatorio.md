# CI — checkout compatível com o formato Git do projeto

Recorte autorizado após o encerramento da08: corrigir checkout, confirmar no GitHub e atualizar relatório/checkpoint, preservando fonte homologada e sem implementação da09.

## Causa reproduzida

A execução50810038221 falhou em actions/checkout@v4 antes dos testes. O comando git fetch do commit affb4a979bf528a615fea0bca91fead53b805b340d7ae8c7a667004f74cb3acd retornou couldn't find remote ref, exit128. O remote e a árvore local usam objetos Git SHA-256. A inicialização padrão do checkout no runner produzia repositório SHA-1.

Dois repositórios descartáveis, mesmo remote/refspec/commit/protocolo/depth: inicialização SHA-1 reproduziu exit128; inicialização SHA-256 fez fetch com exit0 e referência exatamente igual ao commit esperado. Evidências locais em .tools/ci-checkout/reproduction.json e fetch-sha1.log/fetch-sha256.log. Nenhuma alteração no repositório original para fabricar a reprodução.

## Correção delimitada

.github/workflows/verify.yml define GIT_DEFAULT_HASH=sha256 somente no passo actions/checkout@v4. O checkout continua fixado ao commit do evento; não foi substituído por uma branch móvel. Um passo posterior exige formato sha256 e HEAD igual a github.sha. O token e as permissões existentes não foram ampliados. Setup de SDK/Node, PostgreSQL e comando integral de verificação permanecem preservados.

A variável é o mecanismo estabelecido pelo [Git para inicialização](https://git-scm.com/docs/git-init#Documentation/git-init.txt-initdefaultObjectFormat). O [checkout](https://github.com/actions/checkout/blob/v4/src/git-source-provider.ts) inicializa o repositório e busca o commit do evento. A mudança alinha o formato local ao do remote; não converte histórico, reescreve commits ou muda o algoritmo do projeto.

## Preservação e aceite operacional

Fonte funcional/testes/scripts da homologação comparados à main anterior e ao manifesto HF1: sem alterações. Mantida homologação local de1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, sem falhas/pulos. Dois arquivos de testes Web conservam a equivalência CRLF/LF já aceita, sem alteração semântica. Nenhum conteúdo real, gerador, bot, deploy ou desenvolvimento da09.

A confirmação real do workflow no GitHub, HEAD publicado, URL/status/conclusão e contagens observadas são registradas no relatório externo atualizado de encerramento e no manifesto do novo checkpoint. Não se presume sucesso remoto a partir da reprodução local. O checkpoint final é git archive do HEAD da main efetivamente publicado, com conferência membro a membro e extração independente; checkpoints anteriores permanecem preservados.

## Compatibilidade do runner revelada após o checkout

Execução50812927854 confirmou checkout e conferência do HEAD aprovados. A etapa seguinte revelou outro problema de infraestrutura:ubuntu-latest selecionou Ubuntu26.04, não suportado pelo Playwright1.56.1 fixado no projeto; instalação de Chromium falhou antes dos testes. O workflow agora fixa ubuntu-24.04, plataforma suportada pela versão homologada, preservando package-lock, dependências e testes. Não se usa continue-on-error, exclusão de testes ou atualização de Playwright para obter verde. [Dependências oficiais da versão1.56.1](https://github.com/microsoft/playwright/blob/v1.56.1/packages/playwright-core/src/server/registry/nativeDeps.ts). A próxima execução real determina o resultado final.
