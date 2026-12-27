# D09-141 e D09-192: alternativas do mesmo candidato

25/12/2026. Fontes: D09-141, "múltiplas alternativas do mesmo indivíduo, mantendo identidade e propriedades preservadas, sem duplicar vínculos"; D09-192, "painel comparativo de alternativas, sem impor maior IP como escolha".

- O mestre escolhe um candidato ativo e pede de 2 a 4 alternativas. A versão atual e as alternativas aparecem lado a lado.
- O sorteio é o mesmo da regeneração seletiva, com as categorias e travas já marcadas na tela. A primeira alternativa usa a seed digitada e as demais usam as seguintes, então a comparação pode ser refeita.
- Genética, valores naturais, origem, planos já escolhidos e travas têm de ser iguais em todas, e os outros candidatos não podem mudar. Se uma resposta quebrar isso, nada é mostrado.
- As colunas seguem a ordem das seeds. Não há soma, nota, destaque, ordenação nem recomendação, e nenhuma alternativa vem marcada.
- Valor ausente aparece como "desconhecido", sem diferença calculada. Zero só aparece quando é conhecido.
- Alternativa que sai igual à atual ou a outra é avisada, não descartada.
- Comparar não muda a prévia. Escolher cria uma nova prévia local, que pode ser desfeita e mantém nome, descrição, seleção e déficit inicial. O rascunho salvo continua intacto.
- O teto de 4 é operacional: cada alternativa é uma consulta de prévia.

**Limites desta fatia.** Compara investimentos, perícias, maestrias e recursos da prévia rápida. Talentos, equipamento, Vox, ficha integral e Índice de Poder não entram. A comparação não é salva. Com planos autorais já salvos no rascunho, ela fica indisponível, como a regeneração. As duas decisões pedem versões do mesmo indivíduo, sem duplicar vínculo, e um painel para compará-las sem impor a maior nota. É o que existe aqui; comparar fichas integrais de alternativas não faz parte do texto delas.

## Nomes de arquivo no Windows

`GenerationAlternatives.tsx` e `generationAlternatives.ts` só diferem na caixa. No Windows, `./GenerationAlternatives` sem extensão chegava ao arquivo errado e a tela não compilava. O import agora traz a extensão, e `import-casing.test.mjs` recusa qualquer import do código da tela que dependa de o sistema distinguir maiúsculas.
