# G09-MEGA2 — Conhecimento inicial de Vox

## Recorte

O mestre escolhe explicitamente definições convencionais publicadas da campanha para os candidatos selecionados. O conjunto é comum à seleção, mas validado individualmente com a INT base e os slots reais de cada ficha. As origens confirmáveis continuam sendo humanos Marciais N1–N4 e híbridos Marciais nos estágios já suportados, sem Ascensão ativa. Nenhuma Inata, Relíquia, Vox 0 ou técnica racial é concedida. A seleção não habilita gates de geração automática.

O servidor usa a definição ativa (escopo vigente ou última revisão na ausência de escopo), exige `VoxLearningRules.Published`, aplica `RacialAccessRules.Inspect`, `VoxRules.LearningSlots` e `VoxRules.PrepareLearning`. Não interpreta descrição textual, não concede maestria nem altera HP, Energy ou os quatro orçamentos. Uma definição aprendível pode não ter adaptador de execução; quando houver adaptador, ainda são necessários os requisitos reais da conjuração. Sem escolha, o estado de conhecimento permanece não confirmado, e não se presume lista vazia.

A prévia integral mostra grau, INT mínima, slots e indicação de adaptador. A seleção é local à confirmação, não persistida no rascunho. A revisão da definição e seu fingerprint integram o selo da prévia integral. A confirmação repete a preparação sob lock; uma falha de qualquer candidato rejeita toda a seleção, inclusive equipamentos. O conhecimento é persistido na ficha canônica junto com os demais dados, sem ativação, custo ou evento de conjuração. O acesso de leitura segue a projeção existente.

## QA

Três novos testes puros: aprendizado e independência de ordem, revisão/publicação/escopo, acesso/INT/slots/duplicação. Um novo teste PostgreSQL cobre confirmação, sigilo, idempotência, orçamento, equipamentos e falhas de INT/revisão/selo sem mutação. Cenário Chromium N1 ampliado para importar uma definição sintética, selecioná-la e verificar o conhecimento na ficha criada. Não foi adicionada nenhuma definição real ao catálogo, não se declara homologação dos 107 Vox recuperados. Geração automática de capacidades, maestrias de Vox, classes sobrenaturais completas e avaliação autoritativa permanecem pendentes.
