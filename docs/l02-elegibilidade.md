# L02.2 — Elegibilidade racial reservada

Fontes: R16/D02, D03, D12; `Dualidade_Codex/01_REGRAS_NORMATIVAS.md` §9–10, `04_CATALOGO_E_IMPORTACAO.md` §Vox e §7; `planejamento-fase-08.md` Q08-05/22, X08-14–15.

- Diagnóstico puro com três resultados: desconhecido, elegível, inelegível. Elegível comprova somente o requisito racial considerado, não conhecimento, concessão, execução, custo, classe ou permissão. Desconhecido não autoriza. Não expor diagnóstico ao jogador, não interpretar texto legado nem confiar em campo enviado pelo cliente. Nenhum comando novo e nenhum vínculo automático com gates ainda.
- Avatar: origem mortal humana/híbrida (inclusive assimilada) elegível, deusa/demônio puros e Profano inelegíveis. Imortal é condição, não substitui origem mortal; preservar origem comprovada, não inferir elegibilidade de título. Sem alteração de flag legado, teto, nível, estoque, atributos, recursos ou aspecto. Registro da aquisição e concessões/visibilidade ficam para sublotes próprios (Q08-22).
- Vox convencional: humano/deusa pura satisfazem o requisito racial, demônio puro não. Híbrido em estágio anterior à Assimilação, com evidência explícita de ausência de Máscara, satisfaz; usando Máscara não satisfaz. A natureza registrada não substitui evidência de forma atual. Não deduzir ausência de Máscara de null, não confundir Assimilação com retorno à forma humana. Casos excepcionais (Profano, Assimilação sem evidência suficiente, identidade/forma ambígua) permanecem desconhecidos neste diagnóstico. A política autoral de Vox não está sendo modificada; integração com estado real e definições específicas ainda necessária. Nenhum Vox, Strahl ou Hartowanie executável novo.
- Seis fatos preparados: origens elegíveis e estágios, origens excluídas, legado/identidade inválida, não concessão de Avatar, Vox puro e reavaliação da Máscara híbrida. Compilação, lint e execução .NET pendentes no Windows. Não iniciar L03.

## Validação reportada

Dot informou formatação e diff aprovados, 83 testes focados, zero falhas/pulos, commit anterior `890c94c`; L02.2 sem commit naquele momento.

## L02.8 — Requisitos de Ressurgimento Instintivo

D03 A/R16 D03.1–3, F08-02: somente morte verdadeira de híbrido em Conflito, Coexistência ou Aceitação satisfaz este requisito. `InstinctiveResurgence` consulta o estado de vida registrado, não infere morte a partir de HP zero. Identidade/vida desconhecida, estado inválido ou congelado sem arbitragem não autorizam; esta última restrição é técnica, não decisão sobre Trwanie. O diagnóstico não é concessão, evento ou ressurreição, não restaura HP/Energy nem rodadas e não modifica projeções. Três fatos puros preparados. Ainda exige concessão/segredo GM, proveniência do episódio de morte, política de integração e testes antes da restauração efetiva; não decide colisões nem concede acesso por esgotamento do orçamento. L03 bloqueado.

## L02.10 — Requisitos raciais de fraqueza (D03/D06)

D03/R16 D03.1–3 e D06: Assimilação exclui fraquezas solar e corrosão da forma parcial; demônio puro e deusa pura têm as respectivas suscetibilidades. Diagnóstico reservado de origem/estágio e natureza efetiva comprovada pelo futuro adaptador, não natureza registrada. Sem evidência de forma, o híbrido parcial fica indeterminado; Profano e identidade incompleta não são classificados por suposição. Não autoriza dano, não aplica resistência a tipos de dano, não cura feridas antigas, não define agenda, exposição ou coeficientes. L07 continua bloqueado. Quatro fatos preparados; .NET pendente no Windows.

## L02.19 — Preparação reservada de Ressurgimento (ADR 0014)

A preparação exige evidência explícita de que o personagem ainda não utilizou Ressurgimento nesta campanha; ausência de evidência bloqueia. Natureza demoníaca/divina precisa estar confirmada para identificar Máscara/Auréola. Integridade experimental 100 × nível, com valor positivo explicitamente arbitrado pelo mestre como alternativa. Alvos de restauração: HP máximo e reserva de Energy utilizável (não estoque protegido). CD pós-Ressurgimento 30. O candidato não ressuscita, não consome concessão e não altera ficha, condições ou projeção. O futuro executor reservado precisa verificar autoridade, campanha/personagem e histórico sob lock, consumir concessão atomicamente, reconciliar parcelas/lesões e controle, preservar morte verdadeira e tratar rollback/correção antes de habilitar. Não presumir política de colisão com outros efeitos. Quatro fatos preparados; execução C# pendente no Windows.
