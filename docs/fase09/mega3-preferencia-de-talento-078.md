# D09-078: preferência por talento na ficha integral

Na confirmação integral do gerador, em "Preferências de talento", o mestre diz o que quer de cada um dos 24 talentos que o gerador distribui. Vale para todos os candidatos selecionados daquela preparação. Sem preferência nenhuma, o pedido, o sorteio e o selo são os mesmos de antes.

## Os cinco modos

| Modo | O que faz |
|---|---|
| Automático | Nada. É o modo inicial de todos, e não vai no pedido |
| Obrigatório | Todo pacote sorteado tem o talento e os pré-requisitos dele |
| Preferido | O talento pesa o número de vezes que o mestre digitar |
| Desfavorecido | O contrário: pesa esse número de vezes menos, mas ainda pode sair |
| Excluído | Nunca entra, nem quem depende dele |

- **O fator é sempre digitado**, de 2 a 1.000. Não existe valor padrão; em branco, a tela não prepara. O teto de 1.000 é técnico, não é regra de RPG.
- **O fator pesa o pacote, não a chance final.** Preferido em 2 não dobra a porcentagem: o talento disputa espaço com os outros, e pré-requisitos ocupam pontos.
- **A lista da tela é provável, não é a autoridade.** Ela segue a versão e a autorização escritas no catálogo. O servidor confere o conteúdo exato na preparação, e a ficha diz o nome do que ficou de fora.
- **Escolha nunca some calada.** Se um talento escolhido perde a autorização antes da confirmação, a tela diz o nome, o modo e o fator, e não prepara nada até o mestre retirar a escolha, uma a uma ou todas. Se a autorização voltar, a escolha continua lá.
- **Por categoria:** um atalho muda todos os talentos de Defesa, Mobilidade, Mental, Energética ou Conjuração. É só um jeito de preencher; o pedido leva talento por talento.

## O sorteio

Todo pacote gasta o orçamento inteiro (4 por nível) e traz os próprios pré-requisitos. O peso do pacote é o produto dos fatores: preferido presente multiplica, desfavorecido ausente multiplica. O servidor conta todos os pacotes possíveis com números inteiros e sorteia um, sem aproximação. O mesmo rascunho com a mesma preferência dá sempre o mesmo resultado.

A ficha integral mostra a **chance** de cada talento para aquele candidato, já com pré-requisitos e orçamento. A contagem é exata; a porcentagem é a aproximação dela, arredondada na tela. **0% é só do impossível e 100% é só do garantido:** o que fica perto disso aparece como "menos de 0,01%" ou "mais de 99,99%".

## Preferências guardadas

O mestre dá um nome à escolha e a guarda na campanha, para usar em outra preparação ou depois de reabrir o rascunho.

- **Usar troca a escolha inteira.** O que o conjunto não cita volta para automático. Nada é misturado calado.
- **Usar só preenche a tela.** Nenhum talento é dado: a preparação confere tudo de novo e a confirmação continua explícita. O pedido e o selo saem iguais aos da mesma escolha digitada.
- **Salvar cria versão nova** e guarda as anteriores, que continuam podendo ser abertas e usadas. Fichas que já existem não mudam.
- **Só se guarda o que pode ser preparado.** Fator em branco, talento desconhecido ou sem autorização é recusado na hora.
- **Talento que perde a autorização depois** não some do conjunto. Ele aparece com o motivo e não pode ser usado até a autorização voltar.
- **Só o mestre da campanha** vê e salva. É o mesmo cofre privado dos conjuntos de equipamento, com formato próprio e sem migração.
- **A preferência guarda o talento, não a versão dele**, como o pedido da preparação já faz.

## O que é recusado

- Obrigatório que um dos selecionados não pode ter.
- Conjunto que não deixa nenhum pacote gastar todos os pontos. Nada é relaxado, e a tela não aponta um culpado, porque a causa costuma ser a soma das escolhas.
- Talento que está no catálogo com conteúdo alterado ou sem autorização de uso. A recusa diz isso, e nada é liberado.
- Talento desconhecido ou repetido, fator onde não cabe ou fora da faixa.

A recusa vale para a preparação inteira; nenhuma ficha é criada.

## Limites

D09-078 fica **parcial**: cobre os 24 talentos que o gerador distribui, não o catálogo todo, e a preferência não vai sozinha no rascunho nem no template. Quem reabre o rascunho escolhe de novo ou usa um conjunto guardado. A ficha não registra de qual conjunto a escolha veio. Obrigatório e excluído funcionam como trava de talento (D09-162); trava de arma segue no caminho do equipamento.

Os outros talentos do catálogo continuam fora do gerador até terem revisão própria. Nenhum arquétipo nem peso inicial foi criado (D09-029 a 031).

## Testes

- `StarterTalentPreferencesTests`: chances e sorteio conferidos contra todos os pacotes contados à mão, recusas, formato do pedido e integração com selo, confirmação e ausência de preferência.
- `talentPreferences.test.mjs`: leitura do formulário e conferência da resposta.
- `generation-real.spec.ts`, "talento obrigatório, preferido e excluído": tela, recusa, chances e fichas criadas.
- `GenerationTalentSetTests`: versões, isolamento entre bibliotecas e campanhas, recusas, conteúdo estragado, autorização retirada e a mesma prévia da escolha digitada.
- `generation-real.spec.ts`, "preferências de talento guardadas": guardar, recarregar, usar, versão nova e talento sem autorização.

## Profundidade ou amplitude (D09-072)

Um único controle na mesma seção, de -100 a 100. Para cima, talentos que têm pré-requisito pesam mais: poucas linhas, levadas longe. Para baixo, pesam mais os que não têm: várias linhas, começadas.

- *peso = arredonda(1 + 9 × |valor| ÷ 100)*, de 1 a 10 vezes por talento. A tela oferece 100, 50, -50 e -100.
- Soma-se ao que cada preferência já pesa: um talento preferido 2 vezes e empurrado 10 pesa 20.
- **Não é cota.** Nenhum pacote passa a ser obrigatório ou proibido por isto. Orçamento, requisitos, obrigatórios e excluídos continuam valendo, e a chance exata de cada talento aparece na ficha.
- Automático não vai no pedido e reproduz a ficha de antes. Zero escrito é recusado, para não haver dois jeitos de dizer a mesma coisa.
