# Engenharia da Dualidade

As instruções de `Dualidade_Codex/AGENTS.md` se aplicam a todo o código deste repositório.
Leia também o contrato, as regras normativas, as pendências e a fase autorizada nesse diretório.
Fases 00–07 e reconciliação R16 corrigida entregues. Diretor aprovou L00, L01 (recorte genérico), L02 e infraestrutura L03; WEB-PERF-01, L04-A, L04-A.1 e L03-HF aprovados com sucesso das verificações no DEV informado pelo proprietário.
L04-B aprovado (af898f2, branch codex/l04-b). L04-C1 aprovado operacionalmente (395 .NET/PostgreSQL, 10 Node e 4 Chromium verdes reportados), C2a aprovado no DEV pelo diretor sem contagem informada. Autorização atual limitada a L04-C2b.1: resolução conjunta headless de salvas e revisão do Splitter. ADR0016/0017 e complemento 0018 prevalecem; Splitter 400/4500 ×1,5. Sem exposição de comando, autorização de rede ou UI de variante até pacote subsequente aprovado. Não iniciar C3 ou outros lotes sem validação. Sem push/deploy.
Protocolo incremental vigente: validar proporcionalmente e entregar o pacote para revisão; consolidar em commit local somente após aprovação explícita, com mensagem em português e seleção dos arquivos correspondentes. Após checkpoint aprovado, revisar sensíveis versionados e gerar ZIP via git archive identificado pelo commit em C:\Users\Gustavo\Downloads\Dualidade\Checkpoints. Sem push/deploy ou operações destrutivas.
Verificação: `./scripts/verify.ps1`; aceite completo: `-RequireDatabase -EndToEnd`.
Estado, limitações e rastreabilidade: `docs/progress.md` e `docs/decisions/`.
