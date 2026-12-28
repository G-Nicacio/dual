# Preparar e verificar um duelo da fase 05

Use apenas campanhas e contas locais de teste para reproduzir as fixtures. Execute a migração 006 com `./scripts/dev.ps1 migrate`, inicie API/web e entre como mestre. Aplique estoque/HP/saldo explicitamente e inicialize recursos em cada ficha; leitura e nível novo não preenchem recursos.

1. Abra **Combate → Preparar encontro** e marque quem participa. Armas, armadura e escudo em uso entram sozinhos, e o que está na mochila fica de fora. Confira posição, time e ataques de cada um; golpe sem arma pede o dano, porque não existe valor padrão. O texto de **Fonte e decisões do mestre** serve de fonte para o que estiver sem fonte própria. **Modo avançado** mostra o mesmo rascunho em JSON e aceita os campos que o formulário não tem.
2. Revise a prévia e crie. Registre o motivo, revise a iniciativa e confirme. O servidor ordena iniciativa e desempates; as alocações ficam travadas. Se houver orçamento pendente, é necessário concluir ou registrar ressalva explícita `pendingAllocationApproval`.
3. No turno, selecione ataque conhecido e alvo autorizado. A prévia apresenta custo principal/bônus/livre, Energy e movimento conhecidos. Confirme. O alvo escolhe a defesa na janela persistida e confirma a própria prévia. A rolagem e a cobrança só acontecem nessa resolução.
4. Use **Dados físicos e primeiro Eco** apenas como mestre. Faces em JSON são naturais, na ordem de consumo, por exemplo `[{"sides":20,"value":15}]`. Dano com dados, desempates, proteção anatômica ou Eco subsequente exigem as faces adicionais correspondentes. Uma face a mais ou a menos recusa tudo. Campo vazio usa a sequência digital privada.
   Quando um golpe vai comprometer, incapacitar ou destruir uma região, quem foi atingido (ou o mestre) recebe **Proteger**: escolhe um membro funcional para pôr na frente, ou deixa passar. Cabeça e tronco nunca protegem. O teste é d20 mais bônus contra o acerto do golpe, e o empate protege. Não gasta reação e não muda o dano no HP. Enquanto a escolha estiver aberta, o combate espera.
5. Encerrar turno processa condições e sobrevivência. Turnos extras e reações são separados da rodada global. Se o relógio pausar em decisão, resolva-a em Tempo e descanso e selecione **Continuar rodada após decisão temporal**; não some dez segundos manualmente.
6. O mestre revisa curas usando IDs das parcelas em ordem, disponíveis no ledger da ficha, e trata anatomia separadamente. Recuperação/reconciliação pendente P06 não escolhe ordem sozinha. Para encerrar, resolva ou cancele a janela reativa, confirme. Encerrar paga sozinho a recompensa de maestria escolhida na criação, a quem atacou com a maestria e tem aptidão registrada; quem ainda não tem recebe quando o mestre registrar.

## Estrutura de perfis

Os IDs abaixo são espaços para IDs reais da campanha. **O exemplo é sintético, não um ataque/capacidade canônica.** Os números de um ataque manual precisam de aprovação e fonte próprias antes de usar na campanha. Duplique a estrutura para pelo menos duas fichas distintas.

```json
{
  "characterId": "ID_DA_FICHA",
  "position": { "x": 0, "y": 0, "z": 0 },
  "source": "DECISAO_DO_MESTRE",
  "manualGeometryApproved": true,
  "attacks": [{
    "id": "ataque-aprovado",
    "name": "Nome aprovado",
    "source": "FONTE_APROVADA",
    "version": "REVISAO",
    "attribute": 0,
    "dice": [],
    "weaponId": "ID_DA_COPIA",
    "knownToController": true
  }]
}
```

Para arma verificada, o servidor fixa dados, atributo permitido, família/rank, alcance, raridade e revisão do modelo; não aceita esses números do jogador como autoridade. `attribute`: FOR=0, VEL=1, CON=2, PRE=3, INT=4, VON=5. `energyPolicyIds` referencia políticas já registradas; não cria custo nem acesso. Armas de disparo exigem `ammunitionItemId` para uma pilha de munição ou munição carregada na cópia. Arma no chão ou mochila não é utilizável diretamente.

Ataque manual sem arma declara `dice` (`count`/`sides`) e/ou `fixedDamage` (`type`/`amount`), `reachMetres`, `cost` (principal=0, bônus=1, livre=2) e fonte explícita. Dano por tipo: físico=0, solar=1, maldito=2, radiante=3, primordial=4, outro=5. Um golpe mantém as parcelas juntas no mesmo impacto. `anatomyCompatible`, `requiredRegions` e definições de condições precisam de aprovação; não são inferidos por nome.

Campos opcionais importantes do perfil:

| Campo | Uso |
|---|---|
| `armor`, `armorId`, `shieldId` | Classe nenhuma/leve/média/pesada (0–3) e cópias pertinentes |
| `counterAttackId` | Ataque aprovado usado pelo Aparo, sem nova reação |
| `stanceNormalTurns`, `stanceTickOnExtraTurn` | Duração da Postura. Sem valor, ela vai até o fim do próximo turno |
| `reactionCapacity` | Reações por rodada, padrão normativo 1; exceção exige fonte |
| `team` | Equipe explícita para não gerar oportunidade contra aliado |
| `opportunityOnEntry` | Somente capacidade aprovada permite oportunidade na entrada |
| `maneuverApprovals` | Lista de `{kind,targetId,source}` aprovando compatibilidade de anatomia/tamanho |
| `throwRangeMetres` | Alcance de arremesso decidido no contexto, sem número presumido |
| `approvedLoadMultiplier` | Arbitragem explícita (0–1) somente para peso incompleto; pesos conhecidos usam a regra |
| `traits` | Imunidade/resistência/vulnerabilidade por tipo; reservado ao mestre |
| `mitigations` | Políticas genéricas versionadas com fonte, sem técnica canônica embutida |
| `anatomy` | Regiões `{id,name,functional,severity}` aprovadas; cura de HP não reconstrói região |
| `heals` | Definições aprovadas de cura; método, valor, custo, alcance e políticas. `masteryId` diz a maestria que a cura treina; sem ele vale a da manifestação ligada à política de Energy |
| `pendingAllocationApproval` | Ressalva explícita para distribuição incompleta, preservando P01 |

Manobras: agarrar=0, derrubar=1, empurrar=2, puxar=3, desarmar=4, fintar=5, imobilizar=6, escapar=7, arremessar=8. Escapar admite `maneuverAttribute` FOR=0 ou VEL=1 e seleciona o agarrador como alvo. O destino XYZ de empurrar/puxar/arremessar continua manualmente aprovado, sem colisão calculada.

Condição declara `id`, `definitionId`, `source`, `grade` (1–3), `remaining`, `unit` (fim do turno do alvo=0, rodada global=1), `tickOnExtraTurn` e `knownToController`. IDs baseline reconhecidos: `prone`, `grappled`, `immobilized`, `stunned`, `unconscious`, `paralyzed`, `silenced`, `slowed`, `exhausted`, `disoriented`, `pain`, `blind`, `dazzled`, `bleeding`. Condições próprias aceitam efeitos tipados aprovados; nenhuma descrição executa código.

Despertar convencional: `d20 + MOD(VON)` CD 15 no fim do turno do inconsciente. Pós-Ressurgimento: CD 30. `AssistAwakening` (27) consome ação principal de outro personagem, com alcance corporal de 2 m e linha de efeito quando houver arena; soma somente um d20 puro do ajudante à próxima tentativa, sem VON do ajudante. Não acumula, não cura, não interfere em sobrevivência. Inconsciência convencional confirmada segue para o próximo encontro, sem transportar o auxílio; mestre pode removê-la explicitamente, e o relógio fora do combate não sorteia despertar automático.

Contrato técnico: `CampaignAction.Combat=20`, payload `combatChange`, revisão do encontro para jogador e da campanha para mestre; `targetId` externo é a ficha controlada/ator. Prévia: `POST /api/campaigns/{id}/combat-preview`; confirmar: endpoint comum `/commands`. Tipos completos: `src/Dualidade.Domain/Combat.cs`. Projeção é sempre filtrada; não use a seed privada fora do registro do mestre.

Verificação completa: `./scripts/verify.ps1 -RequireDatabase -EndToEnd`, com `DUALIDADE_TEST_DB`, `ConnectionStrings__Dualidade` e senha de fixtures locais configurados. Nenhuma etapa exige serviço pago, produção, push ou deploy.
