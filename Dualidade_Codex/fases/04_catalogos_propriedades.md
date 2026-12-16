# Fase 04 — Catálogos, inventário, técnicas, Relíquias e propriedades

**Dependências:** 02–03.


## Entidades e contratos
`Technique`: identidade, nome, conceito, descrição, limitações, `formerlyOwnedByFrederick`, visibilidade. `TechniqueOwnership`: técnica única e alma titular; regra convencional 1 por alma, Frederick exceção. `Relic`: alma original, técnica por mesma relação de propriedade (sem cópia), personalidade, história, mundo interior, forma e integridade. `RelicBond`: portador, Relíquia, início/fim, forma personalizada, manifestações do vínculo, Liberação e consentimento, notas; vínculo ativo exclusivo conforme regra vigente. Relíquia possui reserva apenas narrativa, portador paga custos; não converter em segunda barra de Energy.

`ManifestationDefinition` versionada: id, nome, descrição pública e mecânica, categoria (Vox, Vox 0, racial, Arte Demoníaca, inata, Relíquia, Expansão, Liberação, especial), origem tipada, acesso/requisitos, ativação ativa/passiva/automática, custo de ação, gatilho, recitação, interrupção, custos de energia/manutenção/recursos, cooldown/usos, política de falha, alvo/alcance/área/linha de visão/efeito, acerto/resistência/disputa/automático/manual, atributos/CD/defesas, efeitos por resultado, duração/tick/término/acúmulo, maestria e apresentação. Campos opcionais conforme categoria; padrões herdados com override explícito. Acesso, conhecimento, elegibilidade e maestria são distintos.

`ManifestationInstance`: definição/revisão imutável, caster, vínculo, alvos, espaço, parâmetros, custo pago, início/fim, estado, efeitos e dependências. Efeitos estruturados tipados chamam operações de dano/cura/energia, condição, anatomia, atributo/propriedade, movimento, entidade, acesso, integridade e resolução manual. Permitir composição com ordem explícita, sem linguagem arbitrária de scripts. Validação de payload e referências; mestre pode arbitrar e aplicar consequências já suportadas.

`PropertyDefinition`: key, tipo, unidade/domínio, aplicabilidade a tipo de entidade, onErase (ausência/correção padrão/específico), visibilidade. `EntityProperty`: referência ao campo autorizado existente OU valor independente. Registro universal para personagens, objetos, Relíquias, construções, manifestações ativas e cenário; só propriedades pertinentes. Não duplicar FOR/peso/integridade. Nenhuma propriedade `vivo`, permissão, ID ou campo administrativo é manipulável.

## Maelgrave e Frederick
- Apagar temporariamente marca `UNAVAILABLE`; não destrói valor original/investimento. Fórmulas excluem contribuição; se sem significado, fallback zero do resultado afetado, sem log(0). Restaurar com modificadores vigentes ao fim. Propriedade fundamental pode ter correção padrão, como dimensionalidade→3. Escrita respeita tema/tipo, 3→2 permitido, peso→morto inválido. Apagar+Escrever atômico se usado conjuntamente. Efeitos conceptuais não suportados: estado registrado e arbitragem das consequências, não intervenção para cada cálculo simples.
- Retomada: booleano de técnica, valida titular (não Relíquia), transfere a mesma técnica à alma de Frederick, remove acessos derivados, habilita acesso novo; atomicidade/histórico. Manifestações dependentes geralmente terminam, independentes conforme definição. Não criar cópia nem sistema de pactos editáveis. Direito de Conquista distinto, registrar propriedades conquistadas e exceções autorizadas.

## Inventário
`ItemModel` versus `ItemInstance` (nome, dono, posição/slot, integridade, munição, propriedades, versão, história). Arma tem família, dados, atributo permitido, alcance/mãos/requisitos e efeitos; escudo e armadura têm CA, defesa/mitigação, restrição; raridade afeta acerto/integridade, não dados automaticamente. Integridade exata só mestre; jogador vê faixa qualitativa. Zero destrói a cópia; reparo acima de zero. Consumível decrementa unidade por comando confirmado. Carga e interação conforme regras. Editor e importador de catálogos com validação, revisão e prévia; preços/pesos/crafting incompletos não são inventados.

## Aceite
Duas cópias independentes de uma arma; quebrar uma não afeta outra. Técnica de Relíquia acessada por vínculo sem copiar. Troca de portador não perde identidade/histórico. Retomada de técnica comum elegível funciona; técnica de Relíquia falha; titular antigo perde acesso. Propriedade FOR indisponível não lança exceção no logaritmo; dimensionalidade 4→3 ao apagar; peso→morto falha sem mutação; 3→2 permitido; segredo não chega ao navegador. Revisão de manifestação ativa fica estável ao editar catálogo.

## Reconciliação retroativa autorizada — 15/12/2026

Fontes e critérios atualizados em normas §9 e matriz RC; não constitui GO da08. Preservar dados legados ambíguos e exigir resolução explícita; detalhes operacionais/execuções no relatório consolidado.
Manifestação comum revelada e usada pelo mesmo portador no vínculo válido permanece utilizável sem novo veto da alma; cada ativação de Liberação exige consentimento. Registrar prova de uso/conhecimento separada de acesso atual, com identidade de Relíquia/portador/vínculo; não herdar entre vínculos por inferência. R16/D09: retirada unilateral preserva Liberação ativa, nova ativação exige consentimento. Mesma técnica/Relíquia/portador conserva maestria, sem cópia a outro e sem prova automática no novo vínculo. Não remover guard de vínculo, integridade, RequiresRelease ou acesso. Testar RC-C01–C03/RC-X01. Fontes C6731–6737/C7303–7314.
