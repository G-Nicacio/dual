# G09-MEGA2 — equipamento inicial convencional

## Recorte

Integra o inventário canônico à confirmação integral já homologada dos humanos e híbridos Marciais suportados. O mestre escolhe explicitamente um conjunto de modelos existentes no catálogo da campanha. A escolha é aplicada a todos os candidatos selecionados, com cópias independentes; não reutiliza estoques existentes nem registra compra, preço pago, saldo ou propriedade de Relíquia.

O conjunto é uma opção local da confirmação, não uma alteração da receita rápida ou do rascunho. A ausência do conjunto conserva a rota antiga. O servidor consulta pins exatos, exige modelo verificado, integridade máxima positiva e peso conhecido, e limita o conjunto a 12 linhas e quantidades de 1 a 100 para itens empilháveis. Cada peça não empilhável tem quantidade um. Não há mais de um item por posição de equipamento, e a soma de mãos não pode superar duas. O peso é avaliado pelo motor para cada ficha final. Carga acima do confortável é exibida; acima do transportável rejeita toda a seleção. Preço ausente permanece desconhecido.

Armas em mãos exigem perfil simples e sem requisitos/efeitos textuais ou necessidade de munição; escudos/armaduras equipados exigem perfil sem restrições textuais. Objetos carregados não são declarados utilizáveis em combate. Munição carregada não implica vínculo a arma. O registro de perfil de combate, seus ataques, atributos ofensivos e defesas continua sujeito à validação existente. A seleção manual de modelos não concede os oito gates de geração automática.

## Integridade e transação

A prévia inclui os modelos versionados, fingerprint de cada definição integral, posição, quantidade, integridade, peso, preço de referência e capacidade de carga. O selo inclui essas linhas; o replay sob lock reconstrói cada ficha e conjunto, antes de qualquer gravação. Alterar a seleção ou qualquer definição relevante invalida o selo. A confirmação acrescenta as novas cópias e seu histórico CreateItem à mesma transação de personagens, auditoria e recibo de idempotência. Não executa ações de combate, não altera estoque prévio, não concede acesso a jogadores e não modifica o relógio. A projeção privada do inventário já existente continua responsável pelo sigilo.

## Verificação

Quatro testes puros cobrem pins, peso, integridade, preço desconhecido, ocupação, empilhamento, requisitos, carga, fingerprint e ausência de mutação. Um teste PostgreSQL cobre dois NPCs, cópias distintas, sigilo, rejeição de modelo inválido, selo modificado, concorrência e histórico. O cenário Chromium N1 existente foi estendido com escolha e persistência de equipamento sintético em banco descartável. Nenhuma definição fictícia é instalada na campanha real.

## Pendências

Catálogo real de armas/equipamentos com evidências automáticas, seleção ponderada por utilidade, diversidade e loadouts por indivíduo, vínculos de munição, persistência do plano e templates de equipamentos, capacidades sobrenaturais e perfil de combate automático. O presente recorte é uma escolha explícita de inventário, não homologação dessas funcionalidades. Limites 12/100 são proteções operacionais experimentais, não regras de mundo.
