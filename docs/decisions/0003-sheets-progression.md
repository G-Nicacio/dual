# ADR 0003 — Fichas e progressão da fase 02

15/12/2026. Implementado e verificado localmente; aguardando aceite. Autorização recebida via Dot, identificada como QA delegado pelo diretor, limitada à fase 02. Docker/CI remoto continuam não verificados. Sem push/deploy.

## Modelo e fronteira

`SheetState` opcional em cada `CharacterRecord` independente. Legados permanecem sem ficha mecânica até inicialização explícita do mestre. Perfil, atributos, perícias, maestrias, talentos, modificadores, XP, nível, pendência/janela de distribuição e snapshots de recursos são tipados. Dados reservados ficam em `SheetSecrets`; classe e teto derivam de acesso efetivo confirmado pelo mestre, sem inferir natureza por XP. Soul/técnica original e propriedades indisponíveis permanecem na fase 04.

Motor `SheetRules` puro, sem DB, rede, RNG, IDs novos ou relógio real. Aplicação faz autorização/transação e registra histórico/auditoria. Prévia usa o mesmo motor sob leitura autorizada, não cria recibo/evento/snapshot. Confirmação refaz validações, permissões e revisão. Operações de ficha e catálogo entram no pipeline existente, com evento `sheets-1`, recibo, snapshot e outbox no mesmo commit.

Migração 003 apenas adapta metadados de catálogos em JSONB. Não cria HP/saldo, stats ou fichas canônicas. Migrações anteriores/checksums preservados. Sem novas dependências ou serviços.

## Matemática e distribuição

Orçamento `roundAway(roundAway(120*1.5^(N-1))*potencial)`, preservando arredondamento do orçamento-base antes do potencial. N10=4613 e potencial1,5=6920. Perícias `18+3*(N-1)`, maestrias `3+2*(N-1)`, talentos `4*N`. Valor natural, custo natural e investimento são campos distintos; custo natural extraordinário zero é permitido somente por concessão do mestre. Gastos não incluem buffs/overrides.

Camadas: natural+investimento → aditivos permanentes → multiplicadores permanentes → override permanente prioritário → aditivos temporários → multiplicadores temporários → override temporário prioritário. Empate de prioridade relevante exige arbitragem, sem desempate inventado. Expirar desativa modificador, preserva investimento e restaura a camada vigente; nenhuma duração real de navegador governa regras.

Jogadores enviam apenas investimentos/compras permitidos, não valores naturais ou resultados derivados. Mínimos, orçamento, cap de 10 pontos comprados por perícia, rank 0–5 e duplicidade são revalidados. Distribuição normal é monotônica; devolução/reconstrução de investimentos não foi adicionada como respec gratuito. Bônus externos de perícia só por configuração do mestre.

Orçamentos são derivados do nível atual menos gasto persistido, sem conceder o total novamente a cada subida. Nível sobe automaticamente quando XP/cap permitem; valores atuais de recursos e usos não são alterados. Pendência mantém investimentos indisponíveis durante janela travada. Conclusão exige gastar/selecionar as reservas aprovadas; ressalva de mestre para elegibilidade de encontro exige motivo auditado. O motor real de combate ainda não existe: a fase 05 deve consultar essa elegibilidade antes de iniciar um novo encontro.

## Acesso, progressão e pendências

Classe Marcial/Sobrenatural vem de acesso efetivo a inata, Relíquia ou outro poder pertinente confirmado. Maestria Vox por si só não muda classe. Tetos naturais 4/6; desbloqueio por primeiro Eco/Avatar 6/10. Perder acesso preserva nível histórico, XP e maestrias, bloqueando novo avanço acima do teto. NA continua manual e independente. Não há buff automático de Avatar.

P14 não fecha retenção/excedentes no teto nem curva/conversão de XP de maestria. Não ressuscitar a regra histórica de descarte/preenchimento da barra. XP geral que dependa dessa decisão recusa a transação inteira; mestre pode conceder só XP de maestria em comando separado. Cada grupo relevante recebe o valor integral uma vez por comando, sem dividir entre grupos, inclusive no hardcap. Grupos repetidos no comando são inválidos. O registro não cria limiares de rank por XP.

Conversão de pontos em rank não foi deduzida: política da campanha inicialmente ausente, compra bloqueada até custos aprovados e fonte/motivo registrados pelo mestre. Testes usam custos sintéticos explicitamente rotulados. Compra de rank integral zera XP do grupo, sem carry. Concessão narrativa de rank é outra operação, exclusiva do mestre e justificada; não confundir treinamento/concessão com compra ou curva automática.

IDs estáveis representam grupos compartilhados; manifestações individuais usam IDs distintos aprovados/importados. Famílias convencionais e Vox vêm das referências atuais. Grupos adicionais exigem fonte e declaração de conteúdo público; não importar manifestação secreta automaticamente. Benefícios qualitativos/específicos não viram bônus universal de dados neste módulo.

## Talentos e recursos

Catálogo canônico vazio (P01); nenhuma tentativa de fabricar os 195 nós. Importação é operação do mestre com fonte, revisão e validação de IDs, custos, nível, dependências e ciclos. Nó público/verificado não pode apontar para dependência reservada/não verificada, evitando vazar IDs. Apenas nós públicos verificados entram em aquisição automatizada; rascunhos/segredos permanecem fora dela. Aquisições fixam versão, custo, efeito de potencial e limites de uso. Revisão verificada é imutável; catálogo não pode remover/reescrever aquisições existentes. Migração de versões de conteúdo será uma operação posterior explícita.

Efeitos tipados suportam descrição/manual e potencial de orçamento, sem scripts arbitrários ou antecipação de combate. Potencial altera apenas orçamento de atributos. Mais de uma fonte de potencial, ou combinação com potencial-base diferente de 1, depende de decisão de empilhamento e é recusada. Limites/usos restantes são persistidos; esta fase não implementa consumo, descanso ou restauração de usos.

HP máximo utiliza a fórmula normativa; HP/saldo atuais são snapshots persistidos, inicialmente não informados. Leitura, prévia e progressão não os curam/recarregam. Registro manual de snapshot é exclusivo do mestre e exige motivo/confirmacão. Edição que tornaria HP atual maior que o novo máximo é bloqueada para reconciliação explícita; não simular Trwanie, morte, ferimentos, cura, reserva/limite energético ou descanso da fase 03.

## Privacidade, histórico e validação

Somente controladores/mestre recebem `SheetView`; leitores comuns de ficha pública não recebem stats/HP/XP. Raça real, natureza, NA, estoque verdadeiro, potencial-base e fontes/custos naturais/modificadores ficam reservados ao mestre. Dados mecânicos pertinentes de controle são allowlist. Alteração apenas reservada não muda revisão/histórico/projeção do controlador. Dados numéricos efetivamente públicos à própria ficha podem mudar sua revisão; nada é derivado automaticamente como identidade ou NA.

Histórico da ficha registra operação, commandId, níveis antes/depois, XP concedido e data; fontes/motivos reservados estão na auditoria do mestre. Não prometer replay/undo arbitrário de conteúdo passado (fase 07). APIs, busca, exportação e hub reutilizam a projeção da fase 01. Revogação de controle remove os dados mecânicos de conexões abertas e da reconexão. Estado prévio legitimamente recebido não pode ser apagado da memória de um destinatário anterior.

Critérios A001–A009, dados maliciosos, prévia sem mutação, concorrência/idempotência, rollback injetado na outbox, campos secretos em frames, teclado e layout móvel foram exercitados; resultados em `docs/progress.md`. Testes de falha com constraints no mesmo schema estão serializados; concorrência de comandos permanece testada explicitamente.

P01/P14 e demais pendências continuam abertas. Hartowanie e R015–R027 preservados para fases 05/08. Parar antes da 03.
