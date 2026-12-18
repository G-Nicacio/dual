# L04-C2a — candidato de custo e pagamento de salvas

**Histórico:** C2a aprovado no DEV. A curva ×1,2 do Splitter abaixo foi substituída por ×1,5 no [ADR0018](decisions/0018-l04-salvas-revisao.md); 400/4500 mantidos conforme interpretação da resposta do diretor.

Base: snapshot integral `Dualidade-L04-C1-Handoff.zip` sobre af898f2, branch DEV codex/l04-b. O checkpoint C1 foi validado no DEV pelo Codex (395 .NET/PostgreSQL, 10 Node, 4 Chromium); não são resultados desta execução. Inspeção localizada do snapshot: StrahlRules, StrahlTalentRules, EnergyRules, CombatValidation/CombatAttackResolution, fixtures e ADR0016/0017. O AGENTS interno não veio no arquivo; fontes normativas versionadas disponíveis foram consultadas nas seções Strahl/Energy.

## Contrato do candidato

- Salvenstrahl: N feixes contra o mesmo alvo, referência marginal 5000 × 1,5^(n−1), dano 800 por feixe.
- Splitterstrahl: lista ordenada de alvos, incluindo repetições; referência marginal 4500 × 1,2^(n−1), dano 400 por feixe. Referência inicial e dano **provisórios**, usados somente no candidato/fixtures até homologação autoral.
- Um custo de referência somado, DM04 opcional ×1,5, Controle e sobrecarga pelo motor existente, ceil final. A política de origem não muda; pagamento usa a mesma identidade, uma vez, sem acesso a HP ou Energy protegida. Sem limite narrativo de N; valores não representáveis em decimal são recusados. A precisão intermediária segue o tipo decimal do motor, sem arredondamento deliberado por feixe.
- DM01 +2 e DM03 multiplicador de distância por feixe; DM02 não se aplica. DM04 só consome uso no candidato pago; sem alteração da ficha original. Expert/Mestre e maestria compartilhada dependem de ligação real aos perfis/revisões.
- O candidato recebe política e identidade já escolhidas pelo chamador futuro; exige política Strahl própria, de referência compatível, sem vital/Eco/manutenção, acesso racial atual. Não valida aprendizado, pins, selos, participantes, alcance ou autorização de campanha; nenhum chamador de produção foi criado. Alvos vazios/próprio autor e Salven com alvos diferentes são rejeitados estruturalmente. Não há consumo de ação, RNG, dano, decisão defensiva ou persistência.

## Próximo recorte

C2b deverá vincular variantes explicitamente às definições aprovadas e ao grupo de maestria comum, sem reusar identidade de sobrecarga convencional. Integrar uma principal, compromisso único, reação individual por feixe, acerto/crítico/mitigação, validade dos alvos, privacidade, replay/rollback e UI. Não inventar política para feixes restantes após queda/morte do alvo: consultar diretor se a regra não estiver definida. O valor de Splitter precisa ser homologado antes de habilitar. Sem avanço a C3.

## Verificação

Treze casos .NET novos (seis linhas de teoria e sete fatos): curva, overflow, alvos, débito/sobrecarga, ausência de sacrifício, bloqueios, talentos e Estado Carmesim. Testes puros, sem PostgreSQL. Build/formatação/testes .NET pendentes no DEV, SDK não disponível neste ambiente. Node do inventário e aplicação/reversão do patch são verificações separadas, sem presumir aprovação de C2a.
