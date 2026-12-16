# ADR 0010 — Classe histórica, sobrecarga contextual e consentimento

Reconciliação autorizada pelo diretor em15/12/2026, a partir do relatório em `afa7efe` e das confirmações expressas no pedido atual. Não é início da Fase08. O plano em `3a2bb8a` continua no histórico Git. Fontes e diagnóstico: [revisão documental](../revisao-documental-historicos-recuperados.md).

## Classe e acesso

C19565–19570/C19880–19897: classe e desenvolvimento conquistados são permanentes; teto é circunstancial. `SheetState.HistoricalClass` é independente de `ManagedAccess`/flags de acesso atual. Configuração e sincronização de ativos preservam a classe antes e depois de trocar acesso. Outra fonte válida mantém acesso sobrenatural; perder a única fonte impede uso/progressão pertinente sem apagar nível, investimentos ou maestria própria.

Marcial tem teto4/6 conforme Eco ou Avatar. Sobrenatural tem teto6; acesso válido mais Eco/Avatar libera10. Sobrenatural que perde acesso conserva classe e nível, com teto circunstancial6. Recuperação de acesso não concede XP ou refill; P14 continua aberta. Não se implementou aquisição automática de Avatar ou acesso racial.

Nova ficha registra Marcial. Em legado sem classe histórica, acesso positivo prova Sobrenatural; ausência não prova Marcial. Sem prova, classe/teto ficam desconhecidos e apenas XP geral exige `historical_class_resolution_required`. O mestre usa configuração com classe e motivo explícitos; rebaixar Sobrenatural é recusado. Classe/teto/pendência ficam na visão privada do mestre.

Correção auditada restaura a ficha do checkpoint. Pode desfazer a própria aquisição equivocada ou recolocar um legado em pendência; não preservar uma concessão atual por fora da correção. Permissões, revisão e cursor RNG seguem o contrato existente da07.

## Sobrecarga por manifestação

C22872–22898: cada manifestação tem seus acúmulos e sua marca de uso na rodada global. `ManifestationOverloads` guarda identidade, acúmulos e uso elegível naquela rodada. Não há teto de game design: overflow numérico é recusado. Rodada global de10s dissipa cada contexto sem uso elegível; turno extra não cria rodada por si.

`EnergyPolicy.ManifestationId` liga políticas da mesma manifestação quando essa relação estiver definida. Sem relação explícita, a política manual já existente mantém seu próprio ID estável como contexto; não se deduz que duas políticas, variantes ou instâncias sejam a mesma capacidade canônica. Revisão, tela e instância não fazem parte da chave. `PolicyBindings` conserva o vínculo entre ID de política e contexto, inclusive ao remover e recadastrar uma política; configuração não pode mudar a identidade para zerar acúmulos. Uma relação autoral ambígua continua sem automação, em vez de o motor inventá-la.

Uso pago elegível incrementa seu contexto. `SurchargeApplies=false` isenta e não gera acúmulo; manutenção não gera, mas pode sofrer a sobretaxa existente conforme política. Políticas de ativação/manutenção explicitamente vinculadas consultam o mesmo contexto. Uso simultâneo valida a soma de demandas contra o limite com os contadores iniciais; sequencial consulta o estado atualizado por uso. Eco recalcula apenas a diferença com os contadores anteriores daquelas políticas; não usa reembolso futuro para viabilizar ação.

`Overload`/`PaidThisRound` antigos são preservados como evidência não atribuível. Valores globais não são copiados a todas as manifestações, dissipados ou zerados silenciosamente. Pagamento sujeito à sobretaxa fica bloqueado até `ResolveOverloads` do mestre, com motivo, distribuição explícita e prévia transacional. A distribuição só usa contextos conhecidos e não apaga contadores contextuais já registrados. Estado global zero/sem marca de uso não exige inventar um passado.

Projeção entrega contador/custo somente por política conhecida; IDs dos contextos e evidência global ficam reservados. O campo público antigo `ResourceView.Overload` permanece0 por compatibilidade, sem representar agregado: a interface atual usa os campos da política. Nenhum cliente decide custo ou contador. Prévia, revisão, recibo, pausa e outbox continuam no fluxo comum. Pagamento voluntário sem motivo durante pausa é recusado no motor; intervenção individual explícita do mestre mantém o fluxo autorizado existente.

## Consentimento e conhecimento

C6731–6737/C7303–7314: manifestação comum revelada e já usada no vínculo não recebe novo veto; cada ativação de Liberação ainda exige consentimento. `RelicBond.LearnedManifestations` registra definição/revisão/técnica/instância de primeiro uso conhecido, no vínculo da mesma Relíquia e portador. O registro não transfere maestria nem dá acesso a outra origem, vínculo ou personagem.

Legado só comprova uso quando instância, vínculo, portador, definição imutável e revelação/ligação são verificáveis. Sem prova, continua necessário consentimento para primeiro uso; não inferir aprendizado apenas por nome de técnica ou por uma concessão de acesso. Acesso, vínculo e fonte íntegra continuam obrigatórios. Destruição/perda da fonte encerra dependentes, preservando apenas efeitos cuja definição explicitamente os mantém.

Revogação durante Liberação ativa permanece pendência: o guard conservador bloqueia mesmo se o flag `Release` tiver sido retirado ou a instância indicar sobrevivência à perda de acesso. Comum já aprendido ativo não impede simples retirada de consentimento. Aprendizado, instâncias e vínculos são restaurados juntos em correção e não aparecem nas projeções públicas.

## Compatibilidade, versões e limites

Campos novos são opcionais no JSON persistido: ausência equivale a `null`. Não foi necessária alteração do schema SQL nem migração009. Migrações001–008/checksums, eventos, recibos, snapshots e checkpoints antigos permanecem intactos. Não houve backfill de classe, origem, aprendizado ou acúmulos sem prova. Próximos comandos registram `sheets-2`, `resources-2` e `assets-3`; eventos antigos não são reescritos.

Vox recebeu somente reconciliação documental: slots5+2(N−1), truque ocupa slot sem Energy/amp, recitação sem custo extra e grau0 distinto de Vox0. Não existe novo executor de aprendizado/recitação. Catálogos recuperados continuam sem importação/habilitação indiscriminada.

Tipos elementais, origem divina, requisitos não-ID, efeitos de talentos, cadeias de custo e agendas/ciclos sobrenaturais continuam extensões futuras do plano. Política de XP, revogação ativa, maestria entre vínculos e P07 não receberam regras novas. Escritas conceituais de integridade de Relíquia continuam em P16: esta reconciliação não equipara morte de alma a desgaste/reparo de item nem define ressuscitação por overlay.

Resultados efetivamente executados e critérios RC ficam no [relatório consolidado](../reconciliacao-normativa-relatorio.md). O QA deve distinguir provas de correção retroativa de aceite de lotes da08, que continuam sem GO.
