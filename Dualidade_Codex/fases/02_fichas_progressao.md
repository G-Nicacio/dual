# Fase 02 — Fichas, atributos, progressão, perícias e maestrias

**Dependências:** 00–01.


## Escopo
Ficha editável com valores derivados e histórico, distribuição de pontos validada, progressão e acesso inicial. Usar fórmulas de `01_REGRAS_NORMATIVAS.md`; não inventar ficha canônica.

## Modelo
`Character`: ID, nome, títulos, retrato, biografia, raça aparente/real, natureza, classe, nível, XP, NA, aspecto de Avatar quando pertinente, idade/altura/peso, estado e permissões. `AttributeAllocation`: tipo, naturalValue, naturalBudgetCost, investedPoints, modificadores permanentes/temporários. `SkillAllocation`, `MasteryGroup`, `MasteryProgress`, `TalentDefinition`, `TalentAcquisition`, `PendingLevelAllocation`. `Soul` e técnica original podem ser referenciadas na fase 04; não pressupor relação 1:1 rígida com ficha. NA independente de nível, atribuído/mantido pelo mestre; não criar cálculo automático.

## Fluxos
- Criar ficha por mestre; jogador distribui pontos permitidos, prévia e confirmação, servidor valida orçamento, mínimos e teto de perícia. Valor congênito pode ter custo zero; potencial altera orçamento, não Energy nem NA. Investimentos e overrides são distintos; não duplicar atributos.
- Camadas permanente/temporária, somar aditivos, multiplicar, override por prioridade; empate sem regra fica para o mestre. Integrar propriedade indisponível (fase 04). Atributo efetivo é derivado, HP/energia atuais não regeneram por leitura.
- XP de nível, hardcap, classe Marcial/Sobrenatural, concessões e primeiro Eco, Avatar; perda de Relíquia conserva classe histórica Sobrenatural, nível, investimentos e maestria independente; acesso vigente e teto circunstancial são distintos. Sem acesso válido, teto circunstancial6; outra fonte válida conserva teto aplicável; recuperar acesso restaura teto sem XP/refill retroativos. Distribuir diferenças de orçamento ao subir, não conceder total de novo. Nível sobe no combate sem refill; pontos após combate; bloquear novo combate se distribuição pendente conforme Documento Mestre, ressalvas do mestre auditadas.
- Maestrias 0–5, grupos compartilhados e individuais; compra de rank integral zera progresso do rank novo, sem carry; XP individual por uso relevante de combate conforme regra, inclusive hardcap de nível. Catálogo específico de benefícios, não efeito universal de +dados para todas as técnicas. Limite de nível não bloqueia treinamento narrativo.
- Talentos: árvore, pré-requisitos, custo, categoria, efeitos, visibilidade, aquisição e eventuais limites de uso. Importar nós verificados; não fabricar IDs/efeitos dos 195. Validador detecta ciclos e dependências inexistentes.

## Interface
Ficha com atributos, derivados, perícias, recursos, talentos, maestrias, equipamentos (fase 04), capacidades e abas autorizadas; edição mestre, alocação jogador, ajuda por campo e diferenças antes/depois. Mostre valores pertinentes, não estoque verdadeiro, natureza oculta ou propriedades metafísicas por padrão.

## Aceite
Orçamento N1=120, N10=4613; talento ×1,5 no N10=6920; VON congênita de 5000 sem débito; 45 perícias, 21 maestrias e 40 talentos no N10; edição maliciosa rejeitada. Genesis/override fixture sem duplo investimento, buff expirado restaura base. Subir de nível não restaura saldo. Testar perda de Relíquia acima do teto, visibilidade e pendência de distribuição. 195 descrições de talento recuperadas; recuperação não habilita importação/executor. Fixtures tipadas bastam ao motor isolado.

## Reconciliação retroativa autorizada — 15/12/2026

Fontes e critérios atualizados em normas §9 e matriz RC; não constitui GO da08. Preservar dados legados ambíguos e exigir resolução explícita; detalhes operacionais/execuções no relatório consolidado.
Classe não inferida do acesso atual para legados desconhecidos. Testar RC-A01–A03 e fonte alternativa, perda/destruição/Retomada/recuperação. P14 continua aberta. Pré-requisitos não-ID e efeitos de talentos permanecem extensão futura, sem nós fictícios.
