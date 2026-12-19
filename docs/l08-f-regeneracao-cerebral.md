## Atualização L08-QA FINAL

O aceite DEV informado pelo diretor de 1049 .NET/PostgreSQL + 10 Node + 66 Chromium superou o estado histórico de DEV pendente registrado neste pacote. A auditoria atual, suas correções e modalidades delimitadas constam em [relatório L08](l08-qa-relatorio.md). O texto incremental abaixo permanece como histórico; não autoriza L09, commit, push ou deploy.

# L08-F — recuperação cerebral especializada

Base DEV D1/E-HF1: 1044 .NET/PostgreSQL + 10 Node, zero falhas/pulos, build/formato/lint/bundle aprovado (309,02 kB). 55 caminhos pendentes, sem Chromium integrado. O único ajuste do HF1 foi o ator correto em uma fixture de fim de turno.

## Contrato e recorte

- Recuperação seletiva de Mestre (rank 5) na ação bônus deliberada de Regeneração Demoníaca, com vínculo de catálogo válido, acesso racial, corpo/ação aptos, HP vivo, fronteira segura e pagamento autoritativo. Não conceder habilidade por diagnóstico ou pelo payload. Não é recuperação automática, vital ou Expert; não é cura genérica de HP nem operação administrativa que modifica contador.
- Recupera somente a lesão neurológica produzida por Imposição, vinculada pelo ID exato no estado cerebral, e remove o cooldown. Também admite recuperação do cérebro exausto durante cooldown sem lesão registrada; não inventa dano, ferimento ou HP recuperado. Não tratar outras lesões neurológicas por inferência. Não encerrar uma Imposição ativa para contornar seu ciclo.
- **Preservar Attempts e LastAttempt**. Descanso longo aprovado reseta Attempts, nunca a lesão. A passagem do tempo remove somente o impedimento temporal quando vence o prazo. Relíquias, vínculo, maestria e consentimento permanecem independentes.
- Ação e pagamento: candidato reutiliza taxa anatômica existente de órgão vital (40% Eref, metade em Mestre = 20% Eref antes de Controle/sobrecarga), com Limite e saldo próprios. O diretor confirmou explicitamente a equivalência de custo para recuperação cerebral/exaustão em 19/12/2026, inclusive sem lesão. Sem HP obrigatório, sem pagamento parcial da taxa fixa, sem sacrifício, sem Eco. A cura de HP eventualmente selecionada continua obedecendo ao ledger e limites existentes.
- Comando existente de regeneração recebe opção explícita `cerebral`; campos nulos omitidos no JSON legado. UI autorizada oferece checkbox de recuperação cerebral especializada e prévia da cobrança. A descrição pública do Mestre fica intacta; nenhuma tabela de risco, contador ou detalhe reservado novo é exposto na projeção de outros jogadores.

## Regressões preparadas

1. Segunda tentativa (5%) lesionada por RNG determinístico, fim de turno; recuperação remove lesão/CD, mantém tentativa 2; nova tentativa real = 3 (10%) com dado 6–10 que produz nova lesão. O teste usa histórico sintético com uma tentativa já registrada, sem forjar a segunda ou terceira.
2. Descanso longo após a segunda tentativa zera contador mas mantém a lesão e o bloqueio, inclusive quando o cooldown já decorreu.
3. Rank inferior, automática, Expert, taxa insuficiente, tentativa de curar a lesão pela lista anatômica normal e repetição são recusados; recuperação preserva outra lesão neurológica.
4. Recuperação do cooldown sem lesão após primeira abertura/fim reais, sem inventar ferimento ou reiniciar contador.
5. PostgreSQL: estado inicial sintético produzido pelo motor após segunda tentativa lesionada; prévia/recusa sem mutação, projeção autorizada, falha tardia de outbox, confirmação concorrente/replay, terceira tentativa pelo serviço real e revogação de acesso antes de recibo.

DEV F: 1048/1049 .NET/PostgreSQL. As quatro regressões unitárias passaram; a transacional parou na primeira recusa de autorização porque a fixture privada esperava `forbidden` em vez de `not_found`. HF1 mantém a política existente de sigilo e testa separadamente ficha oculta e ficha visível sem controle, além da revogação antes do recibo. Não altera código de produção. A sequência transacional posterior à falha e Chromium ainda exigem homologação.

Suíte integral .NET/PostgreSQL esperada: 1049; Node: 10; Chromium existente: 66. O script cria bancos separados e descartáveis, não toca na campanha real. HF1 não executado neste ambiente; validação DEV pendente. Nenhum stage, commit, push ou deploy.

## Handoff ao Codex (depois do aceite do diretor)

Auditar L08 completo e distinguir contratos entregues e casos ainda não adaptados, sem esconder limitações. Em especial: pacto Thalya/Cronos requer identidades autorais estáveis, nunca nomes de exibição; não inventar IDs/políticas/poderes. Efeitos temporizados complexos, múltiplas manutenções e outros relógios, custos especiais e Imposição sob arbitragem, controle direto da Imposição e colisões de regeneração permanecem no recorte pendente. Resolver somente as partes autorizadas, manter o restante documentado/isolado. Adicionar E2E específicos da nova interface e fronteiras de privacidade, além da regressão existente. Revisar recibo DEV, preparar relatório e pedir aceite explícito antes de consolidar localmente em português e exportar ZIP do HEAD; L09 exige GO separado. Sem push/deploy.
