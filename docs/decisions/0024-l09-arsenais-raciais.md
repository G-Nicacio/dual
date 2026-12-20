# ADR 0024 — L09: adaptadores raciais, proveniência e confirmação

Status: candidato para QA, autorizado pela Operação L09. L08 consolidado separadamente em `9dc6477`. L09 sem stage/commit; sem push/deploy. L10 apenas planejado.

## Decisão

Usar o discriminador tipado opcional `ManifestationTargeting.Racial`, revisão imutável e pins no perfil/encontro. Não criar um módulo por personagem, engine de Energy, relógio, RNG ou geometria paralelo. A identidade/formação racial abre elegibilidade; não concede conhecimento ou executor. A Aceitação exige mapeamento explícito da revisão para escolha narrativa válida e referência elegível.

Estado persistido do arsenal guarda ativação, fonte, maestria, expiração, alvo reservado, escolha exclusiva, uso de rerrolagem, construção e prova de materialização. Campos novos opcionais conservam leitura dos snapshots anteriores. Não há migração de banco: estado JSONB e a transação/outbox existentes são reutilizados.

Prévia valida custo/ação/modalidade e geometria percebida sem rolar, causar dano ou revelar rastreamento. Confirmação revalida estado real sob lock. Comandos concorrentes/replay usam recibos existentes; dados físicos só pelo mestre e somente faces consumidas. Não aceitar efeitos temporais genéricos ou configuração de recursos como atalho para criar/apagar estado do arsenal.

## Composição

Doskonałość é contribuição derivada, não crédito em Energy, atributo ou movimento. A abertura é paga com os parâmetros anteriores. Amplificação é uma matriz de parâmetros, não multiplicação de objetos. Revisões com números adicionais precisam de fonte explícita. Hartowanie conserva limiar estrito; Trwanie conserva fila/P07 e recebe somente a duração adicional conhecida. Estado Carmesim respeita o teto de Controle.

Construção usa raiz/painéis e uma autoridade de integridade vigente. Agenda de manutenção deriva da revisão aprovada, não da escolha arbitrária do cliente. Toda remoção desativa a geometria e agenda. Isolamento ambiental é derivado do recinto vigente; fonte ambiental não comprovada não é presumida interna. Seleção de alvo estrutural usa uma projeção autorizada própria, não expõe propriedades reservadas.

Reflexão persiste ataque/total/pagamento originais e mantém origem separada do refletor. Não cobra o ataque novamente nem abre cadeia de reflexão. Reação de movimento evitada conserva o compromisso ofensivo e não sorteia acerto impossível. Ruptura ao contato usa janela persistente e reação existente.

## Limites

Uma caixa sintética não fixa a geometria canônica da Klatka. Uma definição importada não resolve sua fuga inicial ou a forma persistente de Bastion. Parâmetros ausentes ficam indisponíveis; propostas descartadas não viram conteúdo. Não ampliar Expert de regeneração em área/trajetória, nem definir ordem simultânea ainda sem contrato. As lacunas técnicas são listadas separadamente das perguntas autorais no inventário/relatório.

## Evidência

`RacialArsenal*Tests.cs`, regressão de amplificação em `HartowanieLifecycleTests` no arquivo de fronteiras, testes próprios `tests/l09.spec.ts`, matriz L09 e logs locais do aceite integrado. Recibo concorrente, falha de outbox, reconexão, pausa, revogação, sigilo e restauração são exercitados no serviço e PostgreSQL real. O relatório final registra comandos, contagens e limitações efetivamente verificadas.
