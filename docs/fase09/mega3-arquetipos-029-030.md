# D09-028, D09-029 e D09-030: arquétipos e mistura

26/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: "Parecer CCO/CEO sobre o Gerador de NPCs", 25/12/2026, seção 1, com VERDE documental da Dot informado pelo Gustavo. Pesos experimentais.

- **Arquétipo é preferência.** O painel preenche, no formulário da receita, os campos que já existiam: especialização, prioridades e pesos. Não concede nada, não é classe, não exclui item, não dispensa requisito e não garante valor. Orçamento, limites e legalidade continuam com o motor.
- **Os quinze presets** seguem a tabela aprovada. As forças de 50% e 75% usam os pesos que o motor já tinha: 55, 29 e 16; 65, 25 e 10. A curva não mudou. Personalizado é o próprio formulário, ajustado à mão.
- **Generalista** não tem grupo privilegiado: os seis atributos têm o mesmo peso.
- **Prioridade de perícia ou maestria** continua valendo peso 4. Onde a tabela pede ordem, a segunda opção vale 2: Contundentes no Tanque e Medicina no Protetor. O 2 é escolha técnica experimental, porque o parecer deu a ordem e não o número.
- **Peso de maestria** é novo na receita e fica junto dos limites, como o das perícias. É só peso: inteiro, de 1 a 1.000.000, e não se soma à prioridade da mesma família. Receita sem ele mantém formato e resultado.
- **Controlador, Conjurador, Suporte, Investigador e Social** não têm maestria preferida. No Artilheiro, as duas maestrias são da artilharia por armamentos, e a adaptação é manual: a tela avisa que o gerador não ajusta sozinho e que o mestre deve desmarcá-las se ela for sobrenatural.
- **Mistura:** até três arquétipos com peso de 1 a 100. As preferências são somadas em proporção e viram um peso por atributo, perícia e maestria. É um orçamento só. O teto de três e o de 100 são da tela.
- **O que o mestre limitou fica.** Mínimos, máximos e exclusões não mudam. Se o arquétipo prefere uma perícia excluída, ela continua excluída e a tela diz isso.
- **Nome só quando é verdade.** A prévia diz "Preferências do arquétipo Tanque" quando a receita é exatamente a do preset. Mistura ou ajuste à mão não recebem nome, e a receita não guarda rótulo.

## O que falta

Âncoras de construção (D09-031), escolha de talentos, equipamento e técnicas a partir do arquétipo e perfil otimizado continuam pendentes. Arquétipo personalizado pode ser guardado como template da biblioteca, que já é versionado, mas não aparece na lista de arquétipos nem entra em mistura (D09-035 parcial).
