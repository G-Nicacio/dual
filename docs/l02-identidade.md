# L02.1 — Identidade racial reservada

Escopo autorizado: L02, precedência R16/D03/D12 e plano L02-A. A aceitação do recorte genérico L01 não habilita poderes. Sem mudanças normativas ou catálogo.

## Auditoria e contrato

- `SheetProfile.ApparentRace` é rótulo visível; `SheetSecrets.RealRace/Nature` são texto reservado, não evidência tipada. Não migrar automaticamente, interpretar textos ou inferir natureza por classe, estoque, aspecto, plano ou aparência.
- `RacialIdentity` opcional na mesma `SheetState` registra classificação de origem, natureza registrada e estágio híbrido independentemente do perfil e da classe. `Profane` é categoria de origem excepcional para a futura elegibilidade, não raça selecionável. `Nature` não descreve automaticamente natureza do ataque, acesso atual ou forma ativa. `Assimilation` continua estágio híbrido, não nova raça. Nulos significam dados desconhecidos; fonte explícita e enums válidos, estágio só para origem híbrida. Não fixar combinações excepcionais de natureza ainda não resolvidas.
- Metadado reservado, omitido se nulo, projetado apenas dentro de `SheetPrivateView`. `AccessPolicy.Project` já limita essa projeção ao mestre; controlador e terceiros não recebem o campo. Alteração de perfil/configuração textual preserva o metadado. Sem campo em `SheetChange`, sem novo escritor, sem concessão de permissões ou migração SQL. A serialização JSON de fichas preserva dados antigos; armazenamento real e operação de registro serão exercitados em sublote posterior.
- `ProgressionAccess`, `ManagedAccess`, `HistoricalClass`, `SheetRules.Cap`, HP e saldo permanecem como antes. Natureza registrada não concede acesso, classe, Avatar, ações ou bônus. O flag legado de Avatar ainda é independente e não prova elegibilidade/instante. Não existe barra racial adicional.
- Para L02 seguintes: elegibilidade isolada (incluindo origem mortal e exclusão Profano), aquisição autorizada separada, registro auditado com validação de compatibilidade e revisão; estado/agenda e orçamento acumulado somente nas regras fechadas. Q08-05/06/22 limitam concessões, visibilidade, primeira fração e colisões. Nenhum adaptador automático recebe autorização por esta fundação.

## Regressões preparadas

Cinco fatos: JSON legado sem inferência; ida/volta JSON e projeção privada; nenhuma mudança de classe/teto/recursos; perfil e configuração antiga preservam identidade; rejeição de enum/fonte/estágio inválidos. Não confundir serialização de fixture com teste PostgreSQL de registro. Execução .NET pendente no Windows; contagens integradas L01 ainda não recebidas. Não avançar a L03 sem aceite e autorização.

## Validação reportada

Dot informou aplicação de L02-01, formatação e diff sem erros; filtro `RacialIdentityTests|Sheet|Catalog|ResourceTests`: 77 aprovados, zero falhas e zero ignorados. Sem commit L02.1 naquele momento. Contagens integradas L01 recebidas conforme adendo do checkpoint.
