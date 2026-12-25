# D09-041, D09-047 e D09-055: pesos e limites por atributo e perícia

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fontes: D09-041, "pesos personalizados por atributo; não limitar a dois por grupo", D09-047, "mínimos e máximos individuais opcionais; configurações avançadas recolhidas por padrão", e D09-055, "pesos, fixos, mínimos, máximos e exclusões opcionais".

- Em "Limites por atributo e perícia", recolhido por padrão, o mestre define mínimo e máximo de cada atributo e perícia, e pode excluir perícias.
- Atributo conta natural mais investido. Perícia conta os ranks comprados, de 0 a 10. Mínimo igual ao máximo fixa o valor.
- Os limites valem para todos os candidatos da geração. Regenerar, transferir, salvar, copiar, revalidar e confirmar continuam sob eles. O template os carrega; a prévia e a exportação os mostram.
- Cada perícia pode ter um peso inteiro, de 1 a 1.000.000. Ele orienta o sorteio dos pontos, sem garantir ranks. Vazio é 1; a prioridade equivale a 4, e as duas formas não se combinam na mesma perícia. O teto do peso é operacional.
- Cada atributo também pode ter um peso inteiro, na mesma faixa. Vazio é 1, e quantos atributos forem podem ter o mesmo peso. Ele orienta a divisão dos pontos; a variabilidade da receita continua agindo sobre ele.
- Especialização e peso por atributo são modos alternativos de escrever a mesma receita, por isso não se combinam: a especialização já define os seis pesos, e nenhuma fonte diz como somar. É um critério do gerador, não regra de jogo. Os pesos 65, 25 e 10 escritos à mão dão o mesmo resultado da especialização de 75%.
- O orçamento é gasto por inteiro. Se os limites não couberem, ou um valor fixado os contrariar, nada é gerado e a tela diz isso. Nenhum limite é afrouxado.
- Um máximo abaixo do natural convencional reduz o natural, como o motor já fazia. Natural concedido por exceção não é reduzido.
- São recusados, por não terem leitura única: limite vazio, repetido ou invertido, excluir e limitar a mesma perícia, excluir uma perícia prioritária.
- Sem limites, sorteio e JSON são idênticos aos anteriores. Rascunhos e templates antigos continuam valendo.

**Limites desta fatia.** Maestrias não ganharam limites. Os limites são da receita, não regra da ficha.
