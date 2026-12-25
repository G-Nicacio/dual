# D09-167: receita a partir de um personagem existente

No gerador, em "Receita a partir de um personagem", o mestre escolhe uma ficha da campanha e diz, parte por parte, o que levar para o formulário da receita. Depois ajusta, gera a prévia e, se quiser, salva na [biblioteca de templates](mega3-biblioteca-templates-159-160-172.md).

## As quatro escolhas

| Escolha | O que faz | Vale para |
|---|---|---|
| Deixar como está no formulário | Nada. É a escolha inicial de tudo | Todas as partes |
| Fixar o valor da ficha | Repete o valor. Em atributo e perícia, vira mínimo igual ao máximo | Origem, nível, Potencial, estoque, cada atributo e cada perícia |
| Virar preferência | Usa os pontos gastos na ficha como peso; em maestria, vira prioridade | Atributo ou perícia com ponto gasto; maestria convencional comprada |
| Sortear livre | Apaga o limite, o peso e a prioridade daquele item | Cada atributo, cada perícia e maestrias |

- **O peso não é número novo.** São os pontos que o personagem já gastou. Como em toda a receita, item sem peso próprio vale 1, e a tela avisa.
- **Fixar atributo** usa o valor base, com natural e investimento, sem modificadores.
- Nível, Potencial e estoque sorteados não são oferecidos aqui: precisam de pesos ou limites que a ficha não tem. O mestre os digita no formulário.
- Fixar troca o sorteio daquela parte. As outras ficam.

## O que é recusado, com motivo

- **Origem ou classe não registrada.** Não vira Humano nem Marcial por falta de registro. A classe é a que o servidor já calculou para a ficha; Avatar, Primeiro Eco, nível e teto não a mudam.
- **Origem sem correspondência na receita:** Humano ou Híbrido Sobrenatural e Profano.
- **Preferência de atributo com especialização ligada.** A especialização já define os seis pesos; o mestre escolhe uma das duas.
- **Nível acima do que o template da origem aceita.** Nada é cortado.
- **Formulário com campo inválido.** Nada muda.

Fixar muitas partes pode não fechar com o orçamento do nível. Quem diz isso é a conferência de limites que já existe.

## O que nunca vai

Nome, textos, raça real escrita, talentos, equipamento, Relíquia, Inata, Vox, técnicas, Avatar, Primeiro Eco, Imortalidade, escolhas de Aceitação ou Assimilação, natural extraordinário, rank exato de maestria e estado atual de HP e Energy. A receita não tem campo para eles. Ela também não guarda de qual personagem veio.

## Sigilo e gravação

O painel fica no gerador, que só o mestre vê, e usa a ficha que o navegador do mestre já recebeu. **Não há rota nova nem gravação nova.** O que sai para o servidor é a receita, como em qualquer prévia, e o template salvo é privado do mestre.

## Limites

D09-167 fica **parcial**: maestria não pode ser fixada por rank, porque a receita só tem prioridade; talentos e equipamento têm o próprio caminho e não entram em template.

## Testes

- `characterRecipe.test.mjs`: cada escolha, o que não é oferecido, origem ausente, conflito com especialização e leitura do formulário.
- `generation-real.spec.ts`, "receita a partir de um personagem existente": ficha real, formulário, prévia, template salvo e campanha idêntica antes e depois.
