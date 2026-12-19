# L08-B1 — candidato puro de abertura de Liberação

A4b aprovado no DEV: 156 .NET/PostgreSQL, 10 Node, zero falhas/pulos, formato/build/lint e bundle 307,83 kB; 35 caminhos pendentes sobre ae5ee16. Este aceite é focal, não o integrado de L08.

## Contrato e recorte

- Liberação pertence à técnica da Relíquia. A abertura candidata exige escopo de encontro vigente, revisão fixada, origem, vínculo exclusivo ativo e íntegro, conhecimento explícito e consentimento presente. Flag ativa não permite nova abertura; dados ambíguos não são resolvidos automaticamente. Nenhuma chamada ao motor de Imposição, rolagem de lesão, contador ou cooldown neurológico. Não exige recitar o nome. Ressurgimento Instintivo não habilita Liberação.
- Candidato puro usa custo de ação explicitamente cadastrado (`movement` ou `bonus`), sem decidir qual relação autoriza bônus. Uma unidade de movimento usa capacidade vigente e saldo suficientes, seguindo a operação existente de custo de movimento; bônus usa a validação normal. Não exige turno intacto. Este recorte é intraencontro; custo/ação fora dele e condições particulares permanecem para arbitragem. Não interpretar `manual` como gratuito.
- Políticas de ativação explícitas, próprias, categoria Relic, não manutenção, não vitais/Eco, sem preço inventado; delegar cálculo/saldo/sobrecarga/limite ao motor atual. Uma política explícita de referência zero continua possível. Exceções de pagamento requerem adaptador próprio; não instituir restrição universal para todas as Relíquias. A contribuição da alma é narrativa.
- O candidato consome ação, abre flag e cria instância paga com definição/traço fixados, usando `ManifestationLifecycleRules.Prepare`, inclusive validação de manutenção. Falhas descartam o candidato inteiro. Nenhuma mutação do snapshot original; não executa efeitos, agenda, encerramento nem persistência. Os caminhos manuais `SetRelease`/`RecordManifestation` anteriores não foram alterados; B2 precisa fechar o desvio de ativação paga antes de disponibilizar o executor. C deve ligar encerramento/expiração/insuficiência e dependências; não gravar candidato B1 isoladamente em produção.
- Pacto particular Thalya/Cronos e Liberação selada de Maelgrave permanecem contratos autorais, não conteúdo implementado. Não interpretar textos de requisitos livremente como regras; exigir resolução de requisitos particulares no futuro adaptador. B1 não automatiza efeitos nem concede acesso a jogadores.

## Verificações

Seis casos .NET preparados: sucesso bônus/movimento, recusa/ignorância/origem, ação e pagamento sem dados, ação já gasta/energia insuficiente/manutenção inválida, selo da inata e silêncio independentes. O script repete a seleção anterior inclusive PostgreSQL real (156 + 6 = 162), Node, formato, build e frontend. B1 não acrescenta gravação no banco; teste transacional da nova abertura será necessário em B2. Sem stage/commit/push/deploy no DEV.
