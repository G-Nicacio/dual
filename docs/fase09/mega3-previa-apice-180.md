# Prévia do ápice para o mestre

Decisão D09-180: a prévia pura não consome oportunidade, recursos, sorteio ou relógio. O cálculo já existia em `ResurgencePeakPreview`; este recorte o leva à ficha, só para leitura.

## O que o mestre faz

Na ficha, em "Ressurgimento Instintivo (reservado)", o mestre digita um peso inteiro, de 0 a 1.000.000, para cada um dos seis atributos e confirma que o personagem nunca usou o Ressurgimento nesta campanha. Os pontos de atributo do nível temporário se dividem na proporção dos pesos. Nenhum peso é suposto: em branco não vale zero, e tudo zero é recusado.

A tela mostra, lado a lado, o valor atual e o do ápice: nível, atributos, modificadores e HP máximo. Mostra também a Energy máxima do ápice com a parte protegida e a integridade inicial experimental. HP e Energy são máximos, não valores restaurados.

## O que ela não faz

- Não ativa, não concede, não cura, não gasta a oportunidade e não grava nada. Não há comando, evento, revisão nova nem histórico. O caminho de ativação continua bloqueado.
- Não calcula dano estrutural. A fórmula veio depois e está em [mega3-mascara-aureola-185.md](mega3-mascara-aureola-185.md).
- Não avalia arsenal, limite de vazão nem Índice de Poder do ápice, e diz isso na tela. Por isso não afirma que a distribuição é a melhor. A busca com avaliador (D09-174) e o índice (D09-179) seguem só no núcleo.
- Não muda naturais, perícias, maestrias, talentos ou classe.

## Quando recusa

- **Uso anterior desconhecido.** O sistema não sabe o que aconteceu fora dele. Sem a confirmação do mestre, a prévia não sai. Se o sistema registrou um uso, a confirmação não o apaga.
- **Origem.** Vale para híbrido demoníaco ou divino em Conflito, Coexistência ou Aceitação, com identidade e classe confirmadas.
- **Saúde não registrada ou efeito em aberto.** Imposição, Liberação de Relíquia, Ascensão, modificador temporário, alocação passiva e semelhantes precisam ser encerrados antes. É limite técnico da leitura, não inelegibilidade do personagem.
- **Campo ausente no pedido.** Revisão, confirmação, pesos, atributo e peso são obrigatórios. Só o zero escrito vale zero.

## Sigilo

Quem não é mestre recebe "não encontrado", mesmo controlando o personagem e mesmo com valores inválidos, antes de qualquer outra conferência. JSON malformado ou incompleto é recusado antes disso, pelo leitor, com a mesma resposta para qualquer ficha, exista ou não. O retrato integral da ficha original, que o núcleo guarda para uma futura restauração, não sai do servidor.

O resultado some da tela quando um peso, a confirmação ou a revisão da campanha muda.

## Testes

- `ResurgencePeakReadingTests`: correspondência campo a campo com o núcleo, leitura repetível sem mudar o estado, sigilo, recusas, pesos e campos obrigatórios.
- `resurgencePeak.test.mjs`: leitura dos pesos digitados e conferência da resposta.
- `sheets.spec.ts`, "Ressurgimento: prévia do ápice…": API e tela reais, com a visão completa do mestre e o registro de eventos idênticos antes e depois.
