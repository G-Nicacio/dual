# Avaliação analítica, refinamento e IP experimental

Complemento do [contrato consolidado](02-contratos.md), §§5–6 e Q09-11. Os resultados são prévias puras. Não autorizam ações nem substituem a revisão da ficha.

## G09-06a — domínio mecânico coberto

| Interface | Cálculo | Cobertura condicionada |
| --- | --- | --- |
| CandidateMechanicalEvaluation.Attack | Total e acerto oficiais em 20 faces, distribuição de somas de dados, crítico, Eco explicitamente elegível, dano tipado e mitigação por impacto inteiro. | A arma usa a escolha ofensiva efetiva e a revisão preservada. O valor esperado e o teto pelo HP informado não executam impacto, recuperação nem morte. Strahl e rotas com arbitragem especial ficam sem cotação universal. |
| CandidateMechanicalEvaluation.Defense | Limiar passivo, esquiva, bloqueio e aparo, chance de evitar d20 de referência, HP, integridade, dano de referência, recuperação informada e movimento base. | Efeitos particulares, cobertura, deslocamento de arena, janelas, recuperação ausente, Hartowanie, Trwanie e barreiras não informadas não se convertem em HP efetivo. |
| CandidateMechanicalEvaluation.Sustainability | Saldo, reserva, controle, vazão e custo real por política; progressão dos marcadores de sobrecarga no calendário abstrato; custos de manutenção e quantidade de usos antes da primeira falha do plano. | O plano lista tentativas sequenciais e manutenção por rodada, sem recuperar recursos ou presumir custo variável, pagamento vital, janela legal ou efeitos simultâneos. Ausência de contador confirmado mantém a cobertura parcial. |

As referências têm ID, versão, contexto e horizonte. O chamador deve versionar mudanças nos valores e informar a quantidade de oportunidades compatíveis com o custo de ação. Distância e disponibilidade ausentes diminuem a cobertura. Hipóteses de exemplo são sintéticas. A distribuição de somas usa contagens inteiras; a expectativa usa representação decimal e o mesmo arredondamento do dano do motor em cada desfecho. O horizonte energético é um plano declarado, não um replay. Zero, não aplicável, desconhecido e parcial são estados separados.

LQA-14 registra atributo escolhido, permitidos, trava ou preferência e endereço da escolha. LQA-15 mantém diagnósticos de exclusão e contexto para auditoria, sem torná-los bloqueios automáticos. Os bloqueios explícitos são separados em `Diagnostics`.

## G09-06b — métricas, contrafactuais e busca

`DimensionMetric` e `MetricWeight` conectam dimensões expansíveis a endereços de métrica e referências. Pesos, unidade, normalização, escala de referência e cobertura são explícitos e versionados. Um grupo de benefício só pode aparecer uma vez num perfil. Por exemplo, a precisão continua explicável ao lado do dano esperado, mas ambos não devem receber o mesmo crédito de agregação. A comparação usa as mesmas métricas, unidades, fontes e cobertura. O retorno por custo exige uma unidade declarada; não combina orçamentos heterogêneos.

`CandidateRefinement.Search` recebe operadores puros de pacote que refazem a proposta pelos geradores existentes e um verificador confiável que representa as travas e requisitos da receita original que não viajam no resultado. A busca conserva identidade, genética, estoque, concessões, histórico, perfil sujeito a autorização e vínculos exclusivos. Não aceita prévia fabricada por um consumidor nem alternativa com bloqueio ativo. A fronteira é ordenada canonicamente; a temperatura escolhida controla a seleção probabilística ou o desempate determinístico. A busca preserva a melhor melhoria conhecida quando o orçamento acaba. Nenhum catálogo implícito de operadores, peso canônico por arquétipo ou ótimo global é prometido. Para novos operadores, montar a alternativa inteira com os mesmos pins, fatos e restrições. O reparo de potencial e pacotes transitivos continuam no G09-04b.

### LQA-16 — perda de cobertura não é melhoria

Uma média calculada somente sobre métricas medidas é provisória e deve ser exibida com sua cobertura; não equivale a um resultado global completo. A agregação existente permite calcular essa média quando o perfil admite cobertura parcial, mas a comparação exige o mesmo conjunto de métricas, referências, fontes e cobertura. Exemplo sintético: ofensiva 80 e defesa 20 resultam em 50 com cobertura total; ofensiva 80 com defesa desconhecida pode apresentar média provisória 80 com cobertura 50%, mas a comparação global é inconclusiva. O empate de ofensiva continua explícito, o delta defensivo e o agregado comparativo ficam indisponíveis. Não imputar zero nem ranquear as duas médias como equivalentes.

A busca não promove a alternativa incomparável. Quando não encontra melhoria comparável e descartou alternativas por avaliação incomparável, o resultado é `ComparisonInconclusive`, preservando o candidato válido anterior e os diagnósticos. Uma melhoria comparável já encontrada continua legítima, mesmo com outras alternativas inconclusivas; o limite de operações continua tendo precedência. Comparações entre conjuntos parciais equivalentes descrevem apenas o recorte coberto, não provam superioridade global. A futura UI e os filtros/top-N de G09-08 devem respeitar essa fronteira.

## G09-07 — mecanismo experimental

`CandidatePowerIndex` agrega métricas normalizadas em perfil separado da utilidade por arquétipo e do NA. A assinatura do perfil cobre o conjunto de referências, pesos, escala, versão, domínio convencional/Ressurgimento e requisitos de cobertura. A comparação requer a mesma assinatura, mesma revisão de campanha e cobertura completa equivalente. Não produz classificação definitiva. A divulgação exige evidência explícita do agregado ao destinatário; diagnósticos e componentes não são devolvidos pela projeção pública. A emissão dessas autorizações continua sendo responsabilidade do servidor.

Perfis iniciais propostos para testes futuros:

- **Pressão direta experimental.** Métricas de dano esperado e HP máximo com pesos iguais, normalização saturante e referências positivas definidas em fixtures versionadas. Compara capacidade de causar e suportar dano sem somar novamente acerto já refletido na expectativa.
- **Horizonte sustentado experimental.** Acrescentar usos completos em plano energético versionado e movimento sob cenário explícito. O peso de sustentabilidade pode ser maior no experimento para testar sensibilidade a manutenção e vazão. Utilizar grupo de benefício distinto e cobertura completa antes de comparar.

As escalas, pesos e referências das fixtures são propostas técnicas. Autoridade sobre si, terceiros, ambiente e regras, além de disrupção e confiabilidade, podem entrar como novas métricas quando forem definidas e comprovadas. NA, desempenho observado, habilidade tática e pontuação de utilidade não suprem métricas ausentes. O contexto de Ressurgimento é distinto e não ganhou ativação, escore oficial ou calibração.
