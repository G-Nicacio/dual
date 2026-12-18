# L04-C2b.1 — candidato headless de combate

C2a confirmado pelo diretor no DEV. [ADR0018](decisions/0018-l04-salvas-revisao.md) atualiza crescimento Splitter e sobrevivência. C1 base reportada 395 .NET/10 Node/4 Chromium não é contagem desta execução.

## Contrato

- `ManifestationTargeting.StrahlSalvo` opcional, omitido em JSON legado; exige estrutura racial de alvo único ou múltiplo ordenado, dano maldito fixo por feixe, alcance 60 e ataque VON, ação principal e uma política. Não infere variante por nome. Adaptadores genérico e convencional rejeitam o marcador; política individual sem vital validada no candidato. Grupo deve corresponder a uma definição convencional verificada; acesso racial, pin e selo revalidados. Não há aquisição automática nem exposição de perfil de variante.
- `StrahlSalvoCombatRules.Resolve` recebe escolhas defensivas previamente autorizadas pelo futuro chamador. Não é endpoint nem comando de jogador. Verifica revisão, fronteira segura, ação, alvos, geometrias reais, saldo e capacidade de reação antes de iniciar a sessão; uma ação e pagamento. Não movimenta automaticamente. Sem automação de percepção por espectador neste candidato: a autorização e filtragem pertencerão ao serviço da campanha.
- `CombatAttackResolution.ResolvePaidImpact` extrai o pipeline existente de rolagem, crítica, resistência, mitigação, desgaste, proveniência e eventos. Não duplica fórmulas; a salva fornece magnitude e benefícios por feixe, não passa pelo pagamento repetido nem por liquidação vital. Cada impacto possui ID distinto, Energy e sobrecarga únicas; DM04 só uma vez, sem Eco. Reações válidas gastam apenas para o feixe selecionado; se o alvo cair ou perder escudo antes do feixe, a reação indisponível não é gasta e a defesa é passiva. Caído recebe impactos com falhas usuais; morto é ignorado sem nova rolagem, sem estorno, com evento de feixe sem consequência.
- Estado original não é modificado em rejeição, inclusive dado físico inválido tardio. A sessão candidata é descartada integralmente; o recibo de comando da aplicação e sua transação persistente serão integrados posteriormente. ID já registrado é recusado no candidato, não substitui replay autoritativo.

## Verificação e próximo

Sete fatos .NET preparados: impacto individual, reação, sobrevivência/morte, DM04/proximidade, distribuição múltipla, erros atômicos e bypass de adaptador. Três expectativas de C2a atualizadas. Sem SDK local: compilação/format/teste .NET pendentes no DEV. Teste Node e aplicação/reversão verificáveis separadamente. Sem PostgreSQL ou frontend alterado neste recorte.

Próximo C2b.2: vincular perfil/acesso real, declaração/consentimento e janelas defensivas persistentes (antes do pagamento), autorização por espectador, projeções, transporte/idempotência/rollback PostgreSQL e interface. Não habilitar via catálogo somente por existir o marcador. Sem C3, publicação em massa, push/deploy.
