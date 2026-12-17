# L03 — Reconciliação de requisitos e limites dos adaptadores

Estado: D3b aprovado pelo diretor (sem contagem informada); revisão estática R1 preparada. Não é aceite integrado nem habilitação dos 107 Vox. Fontes: ADR 0015, `Dualidade_Codex/01_REGRAS_NORMATIVAS.md` (§9–10), `04_CATALOGO_E_IMPORTACAO.md` (§3), fase 08 e `docs/planejamento-fase-08.md` (L03, R002/R011, X08-02/X08-12). O AGENTS interno referido pelo AGENTS raiz não está na cópia local; não foi reconstruído por suposição.

| Requisito | Evidência de implementação/testes existentes | Limite a preservar |
|---|---|---|
| Aprendizado, INT e grau | VoxRules, VoxLearningRules, VoxLearningTests; conhecimento/revisão persistidos, slots naturais e Expert | Não substituir aprendizado; curva experimental, não aprovação de cada definição |
| R002, Energy/Vazão/controle/sobrecarga | VoxInstantRules, AssetEngine, VoxInstantTests | Não financiar Vox com exceção de Strahl; truque sem custo/amp; Eco proibido |
| R011, recitação e compromisso | VoxRecitationRules, VoxInstantTests; tempo real, confirmação GM, reserva por rodada, CJ05, Mestre | Recitação convencional em combate; reação usa aferição manual; não simular áudio nem gatilho inexistente |
| Reação | VoxReactionRules, VoxReactionTests | Uma resposta do alvo de ataque pendente; efeitos narrativos, sem contramagia ou defesa numérica |
| Acesso racial e selos | VoxRules, CapabilitySealRules, VoxOriginalExecutionTests | Reconsultar acesso; efeito independente já entregue não termina só por perda de acesso quando autorizado |
| Vox 0 | VoxOriginalRules, VoxOriginalExecutionRules, VoxOriginalTests | Autoria única por personagem na campanha, estudo GM, rank próprio; identidade de indivíduo entre campanhas e originalidade narrativa não são provadas pelo software |
| Editor e consequências | VoxOriginalEffectRules, ManifestationEffects, CapabilitySealRules, VoxOriginalExecutionTests | Propriedades, selo de identidade existente, âncora de uma cópia, GM; não é simulador de causalidade, nem editor universal de atributos/ações/condições compostas |
| Modos de Vox 0 | VoxOriginalPassiveRules, VoxOriginalAutomaticRules, VoxOriginalSustainedRules, VoxOriginalExecutionTests, assets.spec.ts | Passivo sem custo, automático no turno próprio, sustentação finita, propriedade independente reservada própria; outros modos somente cadastro |
| Cura, dano, integridade e condição convencionais | VoxHealingRules, VoxDamageRules, VoxIntegrityRules, VoxConditionRules, VoxInstantTests | Alvo único, dados físicos, sem geometria automática, sem reações numéricas/efeitos parciais/área/periodicidade; parâmetros não suportados devem permanecer desabilitados |
| Sigilo e origem | AssetProjection, AssetCatalogRules, VoxLearningRules | Maelgrave é técnica de Relíquia, não Vox; lista de adaptadores para GM não é autorização por personagem |

## R1 — discrepâncias verificadas e correções

- A seleção convencional e reativa repetia parte dos critérios no navegador; agora usa as revisões cujo adaptador é reconhecido pelo servidor, cruzadas com o escopo fixado. Lista vazia desabilita prévia convencional. Aprendizado e publicação continuam distintos da execução. A projeção de compatibilidade fica reservada ao GM.
- Cura de dados tipados aceitava definições de área/alcance/linha não implementados e podia resolver durante pausa ou após escopo fechado. Rejeitar configuração incompatível antes de ação/custo; exigir fronteira segura e escopo vigente na aplicação, desconsiderando apenas a própria instância (mesmo contrato de integridade). Gatilho não reconhecido em Vox principal não é ignorado.
- Rejeitar efeitos tipados de Vox convencional com origem de técnica, Relíquia ou fonte externa; preservar o cadastro genérico separado. Três regressões .NET preparadas, não executadas neste ambiente.

## Antes de declarar aceite

1. Validar R1 no DEV (build, format, testes focados Vox/Asset/Manifestation/Access/Table, lint/build web, Node).
2. Reconciliar as lacunas que exigem adaptadores adicionais versus arbitragem explicitamente autorizada. Não declarar implementação integral de passivos pagos, recitação de Vox 0, automatização geral, geometria/área, efeitos compostos, remoção/periodicidade de condições, RNG ou talentos não publicados. CJ-POLIFONICO continua ID técnico, sem publicação/nível/custo definidos.
3. Executar `scripts/verify.ps1 -RequireDatabase -EndToEnd` com bancos descartáveis distintos. Registrar contagens efetivamente observadas, falhas/pulos e reexecuções; não somar testes repetidos como se fossem novos. Validar fronteiras de acesso, pausa, reconexão, sobrecarga e projeção em conjunto. L03 não está fechado só por passar o checkpoint focado.
4. Catálogo canônico: importação individual exige fonte/revisão, aprovação, compatibilidade e teste específico (L11). Nenhum dos 107 foi habilitado em massa por L03; não confundir a existência de executor com aprovação de uma ficha.
5. Após fechamento de Vox, tratar o aviso Vite por divisão de bundle/medição e regressão, não aumento cosmético do limite. Não iniciar outro lote sobrenatural sem autorização; sem push/deploy.
