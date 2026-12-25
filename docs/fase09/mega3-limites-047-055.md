# D09-047 e D09-055: limites por atributo e perícia

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fontes: D09-047, "mínimos e máximos individuais opcionais; configurações avançadas recolhidas por padrão", e D09-055, "pesos, fixos, mínimos, máximos e exclusões opcionais".

- Em "Limites por atributo e perícia", recolhido por padrão, o mestre define mínimo e máximo de cada atributo e perícia, e pode excluir perícias.
- Atributo conta natural mais investido. Perícia conta os ranks comprados, de 0 a 10. Mínimo igual ao máximo fixa o valor.
- Os limites valem para todos os candidatos da geração. Regenerar, transferir, salvar, copiar, revalidar e confirmar continuam sob eles. O template os carrega; a prévia e a exportação os mostram.
- Cada perícia pode ter um peso inteiro, de 1 a 1.000.000. Ele orienta o sorteio dos pontos, sem garantir ranks. Vazio é 1; a prioridade equivale a 4, e as duas formas não se combinam na mesma perícia. O teto do peso é operacional.
- O orçamento é gasto por inteiro. Se os limites não couberem, ou um valor fixado os contrariar, nada é gerado e a tela diz isso. Nenhum limite é afrouxado.
- Um máximo abaixo do natural convencional reduz o natural, como o motor já fazia. Natural concedido por exceção não é reduzido.
- São recusados, por não terem leitura única: limite vazio, repetido ou invertido, excluir e limitar a mesma perícia, excluir uma perícia prioritária.
- Sem limites, sorteio e JSON são idênticos aos anteriores. Rascunhos e templates antigos continuam valendo.

**Limites desta fatia.** Maestrias não ganharam limites. Os limites são da receita, não regra da ficha.
