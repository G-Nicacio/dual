# ADR 0018 — Revisão das salvas (18/12/2026)

Complementa ADR0016 e ADR0017. O diretor confirmou C2a e respondeu: "1. acho q pode ser" à proposta de continuar os impactos contra moribundos, e "2. acho bom deixar 1,5x mesmo, senao vale MUITO mais a pena usar splitter doq salven" à homologação numérica do Splitter.

- Salven: referência marginal 5000, dano 800, crescimento ×1,5. Splitter: referência marginal 4500, dano 400, crescimento ×1,5 (substitui ×1,2). Interpretação da resposta: manter 400/4500, alterando apenas o multiplicador. Nenhum cadastro autoral criado.
- Feixes já comprometidos continuam contra moribundo, com consequências de sobrevivência pelo motor comum. Depois de morte definitiva, os restantes não geram novos efeitos mecânicos nem devolvem Energy. Nesta implementação, feixes contra morto não consomem RNG; ficam registrados como sem consequência.
- Uma reação afeta somente um feixe; capacidade normal de reação permanece a autoridade. A sequência preserva a ordem da seleção. Se a reação pré-selecionada não puder ser realizada após impacto anterior (queda ou perda de equipamento), usa defesa passiva naquele feixe sem debitar reação indisponível. Esta última é uma decisão técnica deste candidato, não regra universal nova de reação.
- Uma ativação, uma ação principal, uma sobrecarga individual e, opcionalmente, um uso de DM04 por salva. DM02 excluído; DM01/DM03/DM04 e Expert aplicáveis. Mestre reativo somente convencional. Variantes não utilizam HP ou Eco.

A implantação de janelas persistentes, autorização por espectador, transporte e publicação continua separada. A fonte autoral ignorada do repositório não é alterada pelo patch; ADR prevalece sobre propostas históricas.
