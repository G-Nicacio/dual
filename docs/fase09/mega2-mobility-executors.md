# MEGA2 — MobilityExecutors (experimental)

Baseline StudyGenerationPilot: 2227 testes, 306 caminhos. Delegação autoral de 23/12/2026 para revisão/balanceamento experimental, sujeito ao playtest; não constitui aprovação de nova regra estrutural.

Fonte original `Continuar RPG Frederick Conquista(4).txt`, SHA256 `c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a`, linhas 47958–47962, também inventariadas em `mega2-avatar-catalog-audit.json`. Preservados custo 1 e dependências originais.

| Nó | Efeito original | Recorte |
|---|---|---|
| MB06 Passos Leves | Terreno difícil custa 1,5× em vez de 2× | Executor experimental de caminhada em arena, classificação explícita do mestre |
| MB07 Acrobata | +3 em Acrobacia relacionada à movimentação | Contexto manual específico `MovementAcrobatics`, sem criar testes/ações |
| MB08 Saltador | +50% da distância máxima do salto | Bloqueado: não existe distância-base nem executor universal de salto aprovados |
| MB09 Aterrissagem | −50% do dano de queda | Executor experimental apenas no caminho causal de queda racial já existente |
| MB10 Movimento Irrestrito | Ignora terreno difícil convencional | Bloqueado: depende de MB08 e MB09; não contornar grafo |

## Contrato operacional

- `g09-mobility-1`: três definições experimentais exatas, importação e autorização GM explícitas. Nenhuma instalação ou promoção automática: catálogo padrão 24, perfil StudyGenerationPilot 32. MB08/10 não são anunciados como executáveis. A revisão reservada também recusa adulteração do marcador de efeito. A autoridade contextual/queda exige autorização atual das raízes transitivas.
- `SpatialEntity.ConventionalDifficultTerrain` (JSON `conventionalDifficultTerrain: true`) é opcional, omitido no padrão falso. A classificação é uma atestação do mestre de terreno difícil convencional, apenas para volume não bloqueante, multiplicador exatamente 2 e `terrainMode` ausente; mapas anteriores não são reclassificados. Usar a definição JSON de mapa ou o comando autorizado de entidade; não há novo controle no editor dinâmico nesta entrega. Exemplo: terreno difícil convencional com `blocksMovement: false`, `terrainMultiplier: 2`, `conventionalDifficultTerrain: true`. O GM deve preservar a marca em edições posteriores; não marcar efeitos não convencionais. Outros multiplicadores, barreiras e gatilhos continuam intactos. `ReviewedLightSteps` é derivado no servidor, não aceito na abertura do mapa; não é persistido como concessão de talento.
- MB06 atua no custo por segmento de caminhada. Mantém máximo de multiplicadores sobrepostos, fator de arrasto/prone, resolução, colisão, apoio contínuo, interrupções/reação, condições, custo efetivamente gasto e movimento residual. Voo, natação, escalada, teleporte/Przeskok, deslocamento forçado e regras de Kotwica/Doskonalosc permanecem como antes. Não há reembolso retroativo após revogação. Perfil e geometria entram nos fingerprints/cache existentes. Não inventar custo de terreno no modo headless, que não possui cena.
- MB07 não altera perícia genérica, Atletismo ou bônus MB16: cálculo contextual somente quando o mestre arbitra teste pertinente de Acrobacia. Não autoriza salto, travessia de obstáculo ou teste novo.
- MB09 aplica fator 0,5 antes do arredondamento único da fórmula de queda já existente, preservando tipo físico não bloqueável, mitigação e settlement causal. Sem criar gravidade universal, queda manual, redução de dano de outro tipo ou condição prone. A revogação de MB06/07/09 interrompe o benefício correspondente.

## Lacunas mantidas

ADR 0008 (`docs/decisions/0008-spatial-navigation.md`) não aprovou FOR/10/FOR/20 como regra universal. `docs/arena-guide.md` mantém salto universal pendente. MB08 precisa de regra-base/vertical/horizontal, custo do movimento e validação de trajetória/aterrissagem autoralmente aprovada antes de ser automatizado. MB10 exige cadeia completa MB08+MB09, e precedência sobre MB06 apenas para terreno convencional (não uma permissão de atravessar barreiras). Não promover nós parciais. A interação de MB06 com caminhada é um recorte experimental conservador, não decisão sobre aplicação a modos ainda não definidos. MB09 não altera regras de deslocamento forçado. Nenhum N7–N10 aberto.

## QA

16 casos novos em `ReviewedMobilityTests`: revisão exata, classificação e perfil derivado, cinco combinações modo/terreno, sobreposição e colisão, região alcançável, Doskonalosc/Kotwica e voo, movimento residual com revogação, quatro combinações de autorização contextual/queda, queda real e reconexão. C# e regressões completas dependem do DEV.
