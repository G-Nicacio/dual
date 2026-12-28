# D09-159, D09-160 e D09-172: biblioteca de templates da campanha

O mestre salva a receita de uma prévia com um nome, usa de novo, duplica, ajusta e publica versões novas. Cada campanha tem a sua biblioteca, e só o mestre chega até ela.

## Como funciona

- **Versões não mudam.** Publicar só acrescenta uma versão. Ficha, rascunho, template filho e versão anterior ficam como estavam.
- **Herança por versão fixa.** Um template pode citar até 8 bases, cada uma com a versão exata. O que for igual à base é herdado; o que for diferente é definido por ele. Nove partes são herdadas inteiras: origem, nível, Potencial, estoque, variabilidade, especialização, perícias prioritárias, maestrias prioritárias e limites.
- **Base nova só entra a pedido.** A tela avisa que existe versão mais nova da base, mostra o que mudaria e só grava uma versão nova se o mestre aceitar.
- **Bases que divergem não são resolvidas sozinhas.** O template precisa definir o valor; a tela diz quais são.
- **Editar é publicar.** "Levar para o formulário" preenche a receita; o mestre ajusta, gera e salva como versão nova ou como template novo.
- **Salvar por cima não perde a herança calado.** O destino só muda depois que todas as bases dele abriram. Se uma falhar, a tela fica como estava. Tirar uma base é possível, desde que o mestre desmarque. Atualizar a lista não troca a versão já escolhida.
- **Versões antigas abrem pelo número.** A tela pede o número, de 1 até a anterior à atual, e mostra uma por vez.
- **Duplicar corta o vínculo.** A cópia leva todos os valores e nenhuma base.

## O que é recusado, sem gravar nada

| Situação | Resposta |
|---|---|
| Bases divergem numa parte que o template não define | `template_inheritance_conflict` |
| Uma base deriva do próprio template, em qualquer versão dele | `template_inheritance_cycle` |
| Valor herdado diferente do que o mestre viu | `template_part_differs_from_parent` |
| Base inexistente ou de outra campanha | `template_revision_unavailable` |
| Base ilegível, ou que é um rascunho | `template_revision_unreadable` |
| Versão nova sobre uma versão atual que não abre, ou cuja base não abre | `template_revision_unreadable` |
| Versão nova sobre uma versão atual cuja base não existe mais | `template_revision_unavailable` |
| Versão do template ou da campanha já mudou | `stale_generation_template_revision`, `stale_revision` |
| Nada mudou | `template_unchanged` |
| Cadeia com mais de 64 ancestrais | `template_resolution_limit` |

Repetir o mesmo pedido devolve a mesma versão, sem criar outra. Um template que não pode ser usado continua na lista, com o motivo.

Uma versão atual feita com receita antiga **aceita** versão nova. O nome e as bases dela continuam legíveis, e publicar com a receita atual é o caminho para recuperar o template. A versão antiga fica como estava.

**O ciclo é barrado pelo template, não pela versão.** Citar uma base que deriva de uma versão antiga do próprio template não formaria um laço infinito, porque as versões são fixas. A recusa é uma guarda técnica conservadora, não uma regra de RPG.

## Conteúdo gravado que não confere

O selo prova que o texto não mudou depois de gravado, não que o conteúdo tem a forma certa. Por isso, a leitura confere também a forma de cada parte e passa a receita final pela mesma validação de quem salva. O que falha fica na lista como ilegível, sem derrubar os outros itens e sem ser alterado. O nome de uma base só aparece se o registro dela conferir.

A lista escolhe primeiro a última versão de cada ID e só depois olha a família. Se a última versão for de outro formato, o ID conta como ilegível; uma versão antiga nunca reaparece no lugar dela.

## O que nunca entra num template

Seed, quantidade, travas, candidatos, nomes, talentos, equipamento, Relíquia, Inata, Profano, Avatar, Primeiro Eco, Imortalidade e atributo extraordinário. O formato não tem campo para eles, e um campo desconhecido derruba o pedido inteiro.

## Onde fica gravado

Na tabela `generation_draft_revisions`, da migração 009, com versão de formato própria (1001). **Não há migração nova.** O mesmo ID nunca serve às duas famílias: ler ou gravar um rascunho como template, ou o contrário, é recusado. As listas são separadas, e o backup existente já cobre a tabela.

A alternativa era uma tabela própria. Ela exigiria a migração 012 no banco do Gustavo, que depende de autorização dele, e não traria garantia a mais. Se um dia fizer falta, os documentos podem ser copiados sem perda.

Rotas, todas do mestre: `POST` e `GET /api/campaigns/{campanha}/generation/templates`, e `GET …/templates/{template}/revisions/{versão}`.

## Limites

- Os 15 templates iniciais foram aprovados depois, no parecer nº 03, e estão em [mega3-templates-iniciais-159.md](mega3-templates-iniciais-159.md).
- Na época, arquétipo e conjunto de equipamento não existiam como definição. A D09-158 foi concluída depois, em [arquétipos próprios e kit](mega3-arquetipos-proprios-e-kit-035-158.md). A herança do núcleo (`CandidateTemplateLibrary`) e a da biblioteca usam o mesmo resolvedor.
- O rascunho guarda a receita inteira, mas não de qual template ela veio.
- Não há arquivar nem apagar, como nos rascunhos.
- Nomes repetidos são aceitos.
- 8 bases, 64 ancestrais e 80 letras no nome são limites da tela, não regras de RPG.
- Se uma parte é definida pelo template, salvar versão nova sobre ele a mantém definida, mesmo que fique igual à base.
