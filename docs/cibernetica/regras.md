# Cibernética: sistemas operacionais, implantes, Quickhacks e mentes digitais

O motor é orientado a dados. O repositório traz as regras e fixtures sintéticas; o catálogo da campanha é privado e entra por importação. Nada aqui ativa Ressurgimento, cria perícia nova ou depende da Fase 10.

## Corpo

- Um sistema por pessoa. Sem sistema não há implante. Origem pura demoníaca ou divina e técnica inata ativa são recusadas; origem híbrida ou profana pede autorização explícita do mestre.
- A mesma conferência vale depois da cirurgia. Se a ficha deixar de ser compatível, ou se a origem nova precisar de autorização que ninguém deu, sistema e implantes param de responder. Nada é removido: carga, defeitos e peças ficam, e a matéria (`structural`) continua valendo. Voltando a compatibilidade, ou autorizada a origem com `ApproveOrigin`, tudo volta. Ficha híbrida ou profana instalada antes desta regra espera essa autorização.
- Peça vinda da mochila é achada por `items`: modelo, revisão e raridade exatos do comércio. A instalação consome uma unidade e deixa registro.
- Capacidade de integração e carga são recursos diferentes. Escala por raridade: 1, 1,05, 1,10, 1,20 e 1,35 sobre a base do modelo.
- Dois implantes do mesmo modelo, ou que declarem o mesmo lugar em `occupies`, não coexistem.
- Trocar de sistema leva os implantes e a carga existentes. Se não couberem, a troca é recusada inteira.
- Cirurgia e ajustes do mestre esperam o fim do combate.
- Integridade máxima: a do modelo, dobrada a cada raridade. Zero desliga a peça.
- Defeito nasce oculto. Quem controla a ficha só o vê depois que o mestre revela, mas sente o efeito, sem o nome dele.
- Integridade exata, condição e procedência são do mestre. Quem joga vê a faixa (intacto, desgastado, danificado, grave, crítico, destruído). A integridade da mente digital aparece só para o mestre e para quem controla a ficha, porque é a vida dela e não o estado de uma peça. Terceiros não recebem nada do corpo alheio. É uma interpretação de interface, que o CCO pode mudar.

## Carga e maestria

- `operating-systems` é a família única. Desconto por rank: 0, 5, 10, 15, 20 e 20%. Descontos de fontes diferentes multiplicam: 20% e 30% deixam 56% do custo.
- Carga é decimal exato, sem arredondar. Mestre pode pagar tudo em Energy (100 por ponto, calibrável); arredonda para cima, respeita vazão e não devolve carga. Não há pagamento misto.
- Em combate ou sustentando algo, a carga não volta. Fora, volta 10% do máximo por minuto do relógio da campanha.

## Tempo

- A ativação cobre a rodada global em que acontece. Cada rodada seguinte é paga quando começa; sem carga, a capacidade termina.
- A recarga conta rodadas globais inteiras depois da última rodada usada.
- `AfterEnd` vale o resto da rodada em que terminou e a seguinte. `AfterFull` vale só para quem chegou à duração máxima.
- Ações a mais somam ao orçamento do turno. Não devolvem o que já foi gasto, não criam segundo turno e não repetem gatilhos.
- Responder com cibernética gasta uma reação, à parte da reação de defesa.

## Efeitos

- Bônus de atributo não altera a base. CON é aceita: muda o HP máximo, e o atual acompanha pela mesma reconciliação do restante do sistema, uma vez por comando. Durante a Trwanie o máximo muda na hora e o HP fica congelado; ao encerrar, o teto é acertado antes de a dívida entrar. Cada fonte respeita o próprio teto.
- Duas Trwanies podem segurar perdas diferentes ao mesmo tempo. Cada uma segura o teto por cima do que a anterior já segurava, e a peça que volta é descontada uma vez só. Devolver uma parte nunca baixa o teto, não cura e não fere; com tudo de volta, vale o teto natural. Peça que volta e sai de novo dentro da mesma Trwanie não encerra o vínculo anterior.
- Redução de dano corta o que sobrou das defesas, só na parcela física direta. Fontes multiplicam.
- Crítico garantido exige acerto e não muda o resultado natural.
- A Integração amplia apenas propriedades marcadas com `amplifiable`, uma vez, com o teto junto. Não amplia ações, integridade, capacidade, custo ou duração.
- `structural` marca matéria: continua valendo com o sistema desligado.
- `Narrative` não resolve nada sozinho. O texto aparece e o mestre aplica.

## Quickhacks

- Intrusão é d20 + INT + bônus do sistema (3, 6 e 10 para raro, épico e lendário). Defesa é d20 + INT + proteção (0, 2, 4, 6 e 10). Empate defende. O custo é pago mesmo na falha.
- Alcance de 30, 100 e 300 m. Alvo sem sistema não pode ser invadido.
- A biblioteca é sorteada uma vez, na instalação, com semente derivada da campanha e da peça. Acervo insuficiente é recusado.
- Uma operação não se repete no mesmo alvo enquanto vigora nem na rodada seguinte.
- Contra-intrusão e reflexo são uma nova disputa. O que volta não abre outra janela.
- Drenagem só alcança carga. Dano tecnológico é fração do HP máximo, sem bloqueio nem crítico.

## Mentes digitais

Ficha à parte: INT, PRE, VON, integridade e carga próprias. Uma ação e uma reação digitais por rodada, na iniciativa do hospedeiro. Não usa a maestria nem a Energy dele. Mente contida não guarda nem executa operação `restricted`.

## Formato

`CyberCatalog` tem `models`, `defects` e `quickhacks`. Enums são números na ordem de `Domain/Cybernetics.cs`. A revisão `(id, version)` publicada é imutável. Peça que traz uma operação guarda também a revisão dela em `quickhackVersion`; se o pacote não disser qual e trouxer mais de uma, a importação é recusada. Modelo com `verified: false` não instala; operação com `verified: false` não entra em sorteio nem em biblioteca.

## Gerador de NPCs

- A receita é opcional. Sem ela, pedido, linha e selo continuam idênticos aos de antes.
- Arquitetura e raridade de cada vaga saem antes da busca. A qualidade (0 a 100) compara mais conjuntos dentro delas e nunca deixa o conjunto mais raro, mais caro ou maior. O resultado é o melhor encontrado, não um ótimo provado.
- Um sistema por ficha, sempre antes dos implantes. Capacidade, lugar do corpo, teto de preço e limite de lendárias (uma por padrão, contando o sistema; o mestre muda na receita, de 0 a 61) valem em todas as tentativas. Vaga sem peça que caiba fica vazia.
- O preço é o de tabela com o fator de raridade uma vez. `maximumPrice` limita a combinação de cada NPC: não é orçamento, reserva nem compra. O teto é separado do equipamento e do dinheiro da ficha, e a cirurgia fica fora.
- O mestre pode escolher o sistema operacional e a raridade dele. Os outros limites da receita continuam valendo para a peça escolhida.
- A prévia instala numa cópia descartada, pelas mesmas recusas da cirurgia. A confirmação repete a preparação, confere o selo e grava o lote inteiro ou nada. Não compra, não debita e não tira peça de estoque.
- Origem incompatível ou técnica inata ativa: a ficha nasce sem cibernética e a prévia diz por quê. Híbrido e Profano dependem de autorização na receita.
- Operações vêm da mesma biblioteca sorteada na instalação, em sorteio uniforme, que é o ponto de partida experimental e ainda não o sorteio ponderado por modelo e corporação, e a prévia as mostra com ID e versão. A confirmação instala exatamente essas ou recusa. A tela separa quantos NPCs foram sorteados, quantos receberam e quantos foram recusados, com o motivo. Mente digital não é criada pelo gerador.
- O que a busca não sabe medir aparece como não avaliado. O Índice de Poder conta o que a cibernética dá o tempo todo, sem o que precisa ser ligado.

## O que ainda não executa

- Contra-intrusão em defesa de aliado, desgaste extra de peças por defeito estrutural e perks de sistema ou implante.
- Voo assistido, visão especial, braços auxiliares, controle de veículo ou drone: narrativos.
- Fora de combate, usar uma capacidade cobra a carga e o mestre conduz o efeito.
