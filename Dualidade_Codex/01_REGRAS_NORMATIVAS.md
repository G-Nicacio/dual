# Regras normativas e bases de teste — referência única para engenharia

As decisões explícitas recentes prevalecem. Valores mecânicos abaixo são a baseline da primeira implementação/playtest, não promessa de equilíbrio. O mestre autoriza exceções; pendências em `02_DECISOES_PENDENTES.md`. Caderno Dot §§1–29 e Documento Mestre histórico fundamentam esta consolidação. As fórmulas anteriores de pressão, reforço ativo, armadura pesada 100% CON, vulnerabilidade ×2, Eco sobre crítico e bônus de Ascensão automática estão superadas.

## 1. Identidade e progressão

- Humanos, demônios, deusas e híbridos; Imortal e Avatar são condições excepcionais, não escolhas convencionais. Raça aparente e real separadas. Avatares não envelhecem, não são invulneráveis automaticamente. Mortal não acessa técnica inata selada por Ivan/Louis no fim de GPO. Relíquias são via distinta. Pactos antigos existem, novos não são mecânica disponível. A aquisição da classe Sobrenatural depende de acesso válido a técnica pertinente; Vox convencional ou capacidade racial isolada não a concede. A classe histórica é permanente: perder Relíquia/acesso não converte Sobrenatural em Marcial. Desenvolvimento, nível, investimentos e maestrias próprias permanecem; acesso atual e teto natural são estados distintos (C19565–19570, C19880–19897; R16/D11).
- Nível 1–10, NA independente (classificação de ameaça por alma, potencial presente/latente, não acontecimentos futuros). Marca indelével, pode ser coberta, não falsificada; mestre controla. Não derivar NA por XP nem criar ranking automático.
- Teto Marcial natural 4, desbloqueado pelo primeiro Eco ou Avatar 6; Sobrenatural natural 6, desbloqueado 10. Perder Relíquia/acesso não reduz esse teto nem apaga classe histórica, nível, investimentos ou maestria. Nível avança somente pelo mestre, +1 por comando com motivo, prévia/confirmação e autorização/revisão/idempotência no servidor. Eco/Avatar liberam teto, nunca nível. Sem refill de HP/Energy; benefícios derivados imediatos e distribuição pendente, travada durante encontro. Legado sem classe comprovada exige resolução explícita apenas para avanço. R16/D11.
- XP geral abolido como moeda/requisito/award: valores, eventos e snapshots antigos são histórico inativo, sem conversão ou avanço ao restaurar/editar. Só aprendizagem de maestria continua ativa e integral por grupo relevante, inclusive no teto; concessão manual auditada enquanto a composição não estiver fechada. Referência R(N)=1000*2^(N−1), R10=512000; fator INT=(INT/10)^0,25; fatores do próximo patamar3/2/1/0,75/0,5; +5% aditivo por rank das OUTRAS maestrias relacionadas. Composição normalizada, unidade, overflow, INT base/efetiva e talentos específicos continuam P14/P; não combinar com antiga curva fixa nem automatizar. Compra de rank reseta progresso, sem carry. R16/D11.

## 2. Atributos, perícias e orçamento

FOR, VEL, CON, PRE, INT, VON. Atributo convencional mínimo 1, inicial 10 por atributo no padrão N1 e redistribuição conforme orçamento; 120 inclui esses 60 iniciais. Natural extraordinário pode ter custo zero. `B(N)=roundAway(120*1.5^(N-1))`; `B_ind=roundAway(B(N)*potencial)`, padrão 1. Gasto = soma(custo do natural + investimento). Não cobrar modificadores externos. Ganho de pontos ao subir = diferença dos orçamentos. Dois primários, dois secundários, dois dump (65/25/10) apenas recomendação de build.

| N | Atributos | Perícias | Maestrias | Talentos |
|---|---:|---:|---:|---:|
|1|120|18|3|4|
|2|180|21|5|8|
|3|270|24|7|12|
|4|405|27|9|16|
|5|608|30|11|20|
|6|911|33|13|24|
|7|1367|36|15|28|
|8|2050|39|17|32|
|9|3075|42|19|36|
|10|4613|45|21|40|

Camadas: natural + investimento; aditivos permanentes, multiplicativos permanentes, override permanente → base; aditivos temporários, multiplicativos temporários, override temporário → efetivo. Override conflitante por prioridade explícita; empate não definido é decisão do mestre. Reforço passivo alocado nos quatro físicos, modelado como contribuição separada; para evitar ciclo, base usada para teto do reforço e energia exclui a própria contribuição (proposta técnica consistente com fórmulas novas). Não duplicar o valor de ficha e registro metafísico. Modificador `MOD(A)=roundAway(3*log2(A/10))` para A>0. Se propriedade indisponível, eliminar contribuição; se fórmula não operar, zero do resultado afetado, não valor da propriedade. Exemplos: FOR indisponível → MOD contribuição 0; ataque por FOR pode depender de anatomia/requisitos e ser inválido; HP com CON indisponível conserva contribuição do nível. Não chamar log(0).

Perícias (18+3*(N−1), cap 10 comprados; bônus racial fora): Atletismo, Acrobacia, Furtividade, Prestidigitação, Reflexos, Instinto, Percepção, Investigação, Intuição, Medicina, Conhecimento, Manipulação, Persuasão, Enganação, Intimidação, Atuação. Teste `d20+MOD(atributo contextual)+perícia+bônus`, sem vínculo rígido atributo-perícia. Ação impossível não rola. Nat1/20 automáticos são regra de ataque, não generalizar a todo teste. Percepção e Instinto são perícias, não atributos.

Maestrias: 3+2*(N−1), rank 0 Leigo, 1 Iniciante, 2 Treinado, 3 Avançado, 4 Expert, 5 Mestre. Convencional +rank acerto, +min(rank,3) dados; bônus Expert/Mestre próprios cumulativos. Vox universal +rank acerto/CD e dados até 3 (truque até 1); sobrenaturais específicas conforme definição. Artes Demoníacas sem maestria; Strahl variantes compartilham; Zbrojownia usa família da arma. Talentos 4*N, catálogo experimental 195 nós, 1 ponto/nó por padrão. Sem desbloqueio automático de exceções secretas.

## 3. Convenções numéricas

`roundAway`: inteiro mais próximo, empate longe de zero (2,5→3; −2,5→−3). Piso (`floor`) no dano/cura finais, reserva, limite, contribuição fracionária de armadura. Teto (`ceil`) para custo energético e sacrifício vital. Manter precisão intermediária, unidades explícitas e arredondar no ponto definido. Dano pode ser zero. Para dano misto, conservar componentes de precisão plena até dano total final; se precisar de inteiros por tipo, distribuir restos de forma determinística sem mudar total (proposta técnica). Tempo e distâncias precisos; números não finitos/overflow rejeitados. Não confundir `UNAVAILABLE` com 0.

## 4. HP, Energy e recuperação

`HPmax=2*roundAway(20*1.5^(N-1))+3*CON_efetiva` (baseline). Nível sem cura; mudança temporária de CON preserva déficit absoluto enquanto HP>0: `max(0,min(novoMax,HP+novoMax−antigoMax))`. Chegar a 0 inicia Moribundo sem falha por dano; retornar teto não levanta. Morto não é revivido por mudança de teto. Durante Trwanie HP atual congela absolutamente; ao terminar, elevar máximo para pelo menos HP congelado antes de aplicar o dano agregado uma única vez (600 congelado, máximo amaldiçoado400, dano200 →400/600). Preservar impactos individuais para origem/lesão, sem remitigação; duração do piso após encerramento ainda P07. HP atual é estado persistente.

Energia: `E` estoque verdadeiro; `P=ceil(.05*E)` protegido; `a=clamp(.10+.07*(N−1)+.01*Manip+.005*MOD(VON_base),.05,.95)`; `R=min(E−P,floor(E*a))`. Limite Energético `L=floor(R*clamp(.10+.005*max(MOD(CON_base),MOD(VON_base))+ajustes,.01,1))`; limites 5–95% e 1–100% como baseline. Saldo `0≤S≤R`. Não aumentar estoque ao subir. Reforço passivo pool `min(P,floor(.15*(FOR_base+VEL_base+CON_base+PRE_base)))` referência 1:1; alocar somente nos quatro físicos, sem consumir saldo; janela de redistribuição no próprio turno antes da primeira ação, referência anterior a confirmar caso necessário. Reforço ativo excluído.

`C=ceil(Cref*(1+.25*s)/controle)` controle pelo multiplicador da categoria permanente1–4 (50/80/95/100%); categoria0 é especial/N/A, sem divisor ou promoção automática; modificadores específicos aplicados na política (ex.: desconto de ref, manutenção, sobretaxa). Controle permanente discreto:1=50%,2=80%,3=95%,4=100%; primeiro Eco avança uma categoria uma única vez, posteriores não. Estado Carmesim95% por3 rodadas, sem reduzir100% legítimo; golpe Eco100%; Estado+Dosk100%; Dosk+1 temporário, ativação paga no controle anterior (executor futuro); Clarividência 100% e ambiente conforme manifestação. Cada manifestação tem seus próprios acúmulos: uso elegível acrescenta um nela; rodada global completa sem uso elegível daquela manifestação remove um nela até zero (C22872–22898). Alternar A/B não transfere nem reinicia acúmulos. Não há teto arbitrário. Manutenção/gratuidade não geram novos acúmulos; não gerar não significa isenção da sobretaxa acumulada, controlada pela política. Identidade persistente da manifestação é independente da revisão da definição e da tela. Identidade excepcional indefinida ou legado global não distribuível exige decisão explícita, sem inventar rateio. Não gastar limite por turno: sequenciais validam cada uso contra limite e saldo; simultâneos somam demanda elegível no mesmo grupo. Strahl ignora limite e usuário legitimamente apto com energia demoníaca pode pagar déficit vital; Relíquias geralmente ignoram limite conforme política, não saldo. Não consumir protegida; não autorizar custo por reembolso futuro de Eco.

Recuperação por hora sobre R: combate 0, cotidiano 2%, repouso 5%, meditação 8%, sono 12,5%. Soma de intervalos, preservar fração e descartar excesso no teto. Sem HP passivo. Curto 1h/longo 8h (proposta consolidada), restaurar usos correspondentes, longo também curto; curto Ascensão, longo contador de Expansão, não lesão. Condições/alimentação são narrativas e modificador definido mestre. Relógio de rodada global 10s. Descanso configura cada participante; tempo global avança uma vez. Pressão energética narrativa (presença, assinatura, supressão, emoção); sem custo/tabela/fórmula próprios.

## 5. Ataques, defesas e equipamento

Ataque convencional `d20+MOD(A)+rank+bônus`; A da arma declarada, mesmo no dano. Dano convencional `Σdados*A_efetivo/100`, Vox INT; técnicas podem ter fórmula própria/fixa. 1 natural erra, 20 natural acerta crítico. Ataque passivo acerta se >=CA. Reações podem ser escolhidas mesmo se acertaria/erraria passiva; Esquiva/Aparo usam CA reativa; 20 natural não é anulado por ambos convencionais. Aparo só com Postura (principal) e reação contra golpe compatível; sucesso anula e contra-ataca; alvo não reage ao contra-ataque. Esquiva CA+Reflexos; Aparo CA+MOD(PRE); Bloqueio CA+MOD(CON), mais bônus específicos. Margem de empate: referência ataque vence Esquiva/Aparo; Bloqueio empate mitiga.

| Armadura | CA base | Contribuição |
|---|---:|---|
| Nenhuma |11| MOD(VEL) |
| Leve |13|floor(.75*MOD(VEL))|
| Média |15|floor(.5*MOD(VEL))|
| Pesada |18|floor(.5*MOD(CON))|

Somar bônus de CA (escudo, Instinto, talentos etc.). Pesada Bloqueio usa mais 100% MOD(CON), não 100% na passiva. Ex. VEL1200 MOD21, CON300 MOD15: CA 32/28/25/25; pesada bloqueio40 antes dos bônus. Não garantir armadura ideal sem playtest. Escudo Mestre pode escolher convencional ou exatamente metade, mesmo se acerto excede CA, sem margem adicional; declarar antes da rolagem (proposta).

Bloqueio: se acerto >CA de Bloqueio, integral; senão `max(0,D_bloqueável/2−(CA_bloqueio−acerto))`. Não aplicar margem por tipo. Dano não bloqueável fora da soma. Imunidade→0; resistência→.5; vulnerabilidade→1.5; ambas→1 explicitamente; múltiplas da mesma natureza não acumulam; imunidade prevalece, ignorar resistência não ignora imunidade. Armadura/redução separada. Pipeline: base → ofensivos → golpe normal/crítico/Eco → tipo → imunidade/res/vuln → bloqueio → demais mitigações → anulação condicional de dano → floor → lesão/proteção anatômica/HP → efeitos posteriores. Caso 20 físico+80 solar imune margem10 →0. Não tratar dano imune como consumo de bloqueio.

### Anulação condicional de dano — Hartowanie

Para Hartowanie ativa, com maestria M entre 0 e 5:

`R = 0.15 + 0.05*M`

`D_mitigado = D_direto*(1-R)`

No patamar Mestre, após todas as mitigações aplicáveis e antes do arredondamento final:

- Se `D_direto_total < 0.05*HPmax`, anular integralmente o dano direto daquele impacto.
- Caso contrário, preservar o dano restante normalmente.
- Dano exatamente igual ao limiar não é anulado.

Somar as parcelas de dano direto do mesmo impacto antes de avaliar o limiar. Impactos independentes possuem avaliações independentes.

Aplicar antes da avaliação de lesões, alteração de HP, armazenamento de dano por Trwanie e geração de Corrosão Maldita.

Não aplicar novamente a mitigação ou anulação ao dano diferido quando Trwanie terminar. Não aplicar ao dano residual de Corrosão Maldita, sangramento ou custos de vitalidade.

Anulação de dano não equivale a erro de ataque. Efeitos independentes do dano seguem suas próprias condições de aplicação.

Registrar a quantidade de dano prevenido pela técnica para fins de estatísticas.

Parâmetros específicos de Hartowanie devem ser definidos no catálogo versionado, não fixados diretamente no motor de combate.

Crítico ×1,5 (não dobrar dados), resistência a crítico reduz adicional conforme regra específica. Eco: plano Mortal, energia própria integrada ao golpe elegível, crítico + d4=4 secreto após primeiro narrativo; Vox, Strahl, ambiente puro e área convencional não elegíveis. Dano do golpe primordial, resistência conhecida Ivan/Louis; não dano verdadeiro. `M_eco=1+2/sqrt(N_atacante)` substitui ×1,5; coeficiente baseline. Custo recalculado com controle100 e reembolso só diferença; não recuperar por ação inválida. Estado Carmesim renova 3 rodadas, +1 margem crítico, cura 10% HPmax em teste, não cura anatomia nem sob Trwanie. Primeiro Eco avança uma categoria permanente1–4, preservando4; categoria0 especial não é promovida. Percentual legado só mapeia50/80/95/100 exatos; intermediário preservado e pagamento afetado bloqueado até decisão explícita.

Raridade armas comum→lendária: +0..4 acerto, integridade 100/200/400/800/1600, não dano automaticamente. Escudos passiva +1..5, bônus de defesa por modelo; desgaste base nível usuário em uso relevante, armadura/escudo nível agressor, falha de bloqueio 2× em teste, Expert escudo metade. Integridade exata mestre; fronteiras do catálogo: 90–100 intacto, >60 desgastado, >30 danificado, >10 grave, >0 crítico, 0 destruído sem reparo (faixas experimentais). Carga FOR_ef×2 confortável, ×5 transporte, ×10 levantar (kg); acima confortável meio movimento, acima transporte não transportar convencionalmente. Interação gratuita 1 item acessível/turno, adicional bônus, mochila bônus, poção principal; armadura troca narrativa; largar livre. Requisitos e penalidades são catálogo, não regra inventada.

## 6. Tempo de combate, geometria e manobras

Turno: principal, bônus, movimento fracionado; reação 1 por rodada global salvo talento explícito. Rodada 10s, turnos extras não avançam 10s sozinhos. Iniciativa `d20+MOD(VEL)+Reflexos OU Instinto`; empate VEL, depois reroll (baseline). Atrasar muda iniciativa, não dá turno extra. Movimento `max(1,9+MOD(VEL))` metros antes de condições; terreno difícil/crawl/escalada/natação custo 2×, levantar metade. Distância euclidiana XYZ, corpo/alcance pela geometria válida. Aliado pode atravessar sem terminar sobre ele, inimigo bloqueia salvo exceção. Cobertura +2/+5/total; flanqueamento +3 (teste). Oportunidade sair voluntariamente de alcance, entrada só com habilidade; não forçado/teleporte/desengajar. Não parada automática por oportunidade. Emboscada ataque inaugural antes da iniciativa, sem reação deliberada vítima; surpresa/percepção específicas conforme condição. Não universalizar concentração: dano por si não interrompe recitação; fala, 0 HP, efeito específico podem interromper.

Manobras (base experimental): principal salvo talento. Disputa atacante `d20+MOD+perícia` > defensor, empate defensor. Agarrar FOR+Atletismo vs FOR+Atletismo ou VEL+Acrobacia; deslocar agarrado custo duplo, mão ocupada. Derrubar disputa equivalente; empurrar/puxar 2m em teste; desarmar PRE+Prestidigitação vs FOR+Atletismo ou PRE+Prestidigitação, objeto cai; fintar PRE+Enganação vs INT+Intuição, +3 próximo ataque até próximo turno em teste; imobilizar requer agarrar; escapar FOR+Atletismo ou VEL+Acrobacia vs agarrador/estrutura; arremesso exige pegada e contexto. Dash dá movimento adicional, desengajar evita oportunidade, ajudar +3, Postura habilita Aparo. Sem Preparar universal. Salto FOR/10 horizontal e FOR/20 vertical com limite convencional de movimento, queda max(0,h−3)*HPmax/100 são propostas em teste, não congelar antes da confirmação do mestre. Manobras incompatíveis com anatomia/tamanho não rolam.

## 7. Condições, ferimentos, cura e morte

Condições binárias não empilham por padrão; gradativas e periódicas conforme definição; duração em fim de turno do afetado ou unidade definida. Derrubado: rastejar dobro, levantar metade, melee contra +2/ranged −2 (teste); Agarrado movimento 0, partes livres funcionam; Imobilizado por região; Lento metade; Paralisado sem ações corporais, mental compatível possível; Atordoado sem ações/mov/reação; Desorientado −3 coordenação/percepção; Inconsciente sem voluntárias. Sangramento I/II/III 1/3/5% HPmax por fim de turno, máximo III convencional; tratar fonte, não só curar HP. Exausto −3 físicos e movimento −25%; dor −3 pertinente; Cego −5 se localizado por outros sentidos, Surdo, Silenciado (sem recitação, Vox conhecido instantâneo possível), Ofuscado −3 visual; invisibilidade/obscuridade visual não imunizam outros sentidos. Localização precisa/approx −5/não localizada (sem alvo direto, área/guess possível); não duplicar penalidade pela mesma causa. Medo, terror, confusão, compulsão, dominação, bloqueios energéticos/neurológicos conforme definições. Números de condições são baseline experimental.

HP único; anatomia regiões: funcional, ferida, comprometida, incapacitada, destruída. Dano líquido de um golpe >50% HPmax antes de clamp e compatível causa lesão; >50–75 grave, >75–100 severa, >100 devastadora (proposta). Direcionado >25% pode lesar região, penalidades torso−1, membro−3, cabeça/mão/pé−5, minúsculo−8+ em teste. Região aleatória d20: 1–2 cabeça, 3–6 tórax, 7–10 abdômen, 11–12 braço D,13–14 E,15–17 perna D,18–20 E; mestre sobrepõe por geometria/anatomia. Proteção instintiva sem reação, `d20+MOD(VEL)+Reflexos` vs acerto antes da penalidade localizada (em teste), uma tentativa por golpe compatível, membro funcional e percepção, redireciona lesão sem reduzir HP; penetração pode atingir original, sem recursão. Ferimentos não acumulam penalidade igual da mesma região; pior condição prevalece. Medicina INT+Medicina CDs 10 simples/15 moderado/20 estabilizar/25 interno/30+ extraordinário em teste. Cura HP, restauração condição e regeneração anatomia distintas.

Ledger de danos: origem, tipo, valor aplicado, parcela não curada, restrições de cura, instância/tempo; não criar saldo por overkill nem por mudança de teto. Restrição global ou por parcela na instância de cura, mecanismo tipado. Ordem de parcelas elegíveis e reconciliação com teto alterado são pendências; não criar HP por leitura. Sem overheal.

0 HP: cai Moribundo, não necessariamente inconsciente, sem ações convencionais. Fim turno d20: nat1 2 falhas,2–9 uma,10–19 sucesso,20 volta a 1 HP; 3 sucessos volta a 1 HP derrubado. Falhas limite `3+max(0,floor(MOD(VON)/3))`. Novo dano em moribundo +1 falha, crítico +2 (baseline). Recuperação legítima reseta contadores; aumento de teto não revive. Morte biológica e desconexão de alma são distintas, mestre decide janela/lore. Não dar ressuscitação automática por cura convencional.

## 8. Detecção e poderes especiais

Percepção/localização/reconhecimento/interpretação são distintos; supressão não é invisibilidade universal. Regra anterior de diferença relativa de desenvolvimento ±2 níveis (detalhes de borda por recuperar); Manipulação/INT podem orientar interpretação, mestre define informação conhecida. Não mostrar valores reais de estoque/NA/assinatura por dedução automática. Clarividência usa energia ambiente com controle100, exceção própria. Pressão narrativa, pode gerar consequência via ferramentas existentes. Não simular causalidade, futuro, dimensão metafísica completa.

Expansão exterioriza técnica inata, ação movimento como referência; cooldown após encerramento `2^n` rodadas (n uso desde descanso), lesão experimental 0/5/10/20/40/80/100% para usos sucessivos; intervalo, contador e lesão independentes. Descanso longo reinicia contador, cura neurológica remove bloqueio e cooldown, conservando contador/risco. Lesão sorteada antes da abertura impede abrir; custo/ação/contador/CD da tentativa frustrada continuam P13. Liberação de Relíquia ação movimento ou bônus conforme vínculo, consentimento obrigatório, sem teto universal de manutenção; maestria e efeitos próprios. Selamento neurológico inata não bloqueia Relíquia automaticamente. Pacto Thalya/Cronos impede Liberações simultâneas, não novo pacto configurável pelo jogador. Mais detalhes em catálogo/importação e fase 08.

## 9. Reconciliação autoral de 15/12/2026

Autorizadas somente correções retroativas e preparação documental; Fase 08 permanece sem GO. Precedência: decisão explícita recente do dono; decisão anterior não revogada; norma consolidada; baseline de playtest aprovado; proposta/exemplo. Uma resposta de assistente ou texto de outra IA colado não é aprovação automática. Fontes e divergências históricas: `docs/revisao-documental-historicos-recuperados.md`.

Consentimento (C6731–6737, C7303–7314): no vínculo válido, manifestação comum revelada e já usada pelo portador não pode ser vetada posteriormente por simples retirada de consentimento. Cada nova Liberação exige consentimento, mesmo após uso anterior. Preservar conhecimento, uso prévio, vínculo/Relíquia/portador e acesso vigente separados. R16/D09: retirada unilateral não encerra Liberação ativa; não equivale a fim do vínculo, destruição ou expiração. Cada nova ativação ainda exige consentimento. Mesmo portador/técnica/Relíquia conserva sua maestria; outra técnica/portador não herda. Prova de uso/consentimento não migra automaticamente para novo vínculo.

Vox (C34107–34124): espaços de aprendizado `5+2*(N−1)` confirmados; truques ocupam espaço, não gastam Energy, não recebem amplificação. Recitação é o investimento, sem custo energético adicional. Grau zero convencional não é Vox 0. R16/D02 fixa português, cronômetro real início/fim e avaliação de dicção/velocidade pelo mestre, com popup/manual sem áudio obrigatório. Baseline10s não sobrepõe janela específica menor:8s em janela3s continua inválido. Pausa congela relógio pertinente, desconexão não julga dicção. Interrupção perde progresso, sem retomada; erro deliberado ou não perde ação/tentativa, sem efeito inverso e sem resgate por conhecido instantâneo. Fronteiras de Máscara/ações parciais/consumo seguem P10. Não implementar aprendizado automático nesta reconciliação.

Avatar permanece condição separada de origem, natureza, aparência e aspecto. Libera teto da classe desde aquisição, normalmente nascimento mas possível posteriormente, sem conceder atributo, HP, Energy, nível ou XP. Elegibilidade por origem mortal inclui humanos, híbridos/assimilados e Imortais em geral; exclui puros divinos/demoníacos e Profanos mesmo desvinculados. Vínculo planar e NA não concedem elegibilidade; sem elfos. Concessão/visibilidade e instante legado desconhecido exigem registro explícito; não há seleção automática.

Histórico substituído: classe derivada apenas do acesso presente, sobrecarga única por ficha e truque isento de slot eram consolidações inadequadas. P01/P02/P04 recuperaram fontes, sem habilitar conteúdo. Dados legados sem classe/identidade/uso inequívocos preservam evidências e requerem resolução explícita; não fabricar passado. Classe histórica desconhecida não bloqueia maestria ou jogo convencional, mas não permite conceder avanço geral com teto inventado. Evidência global de sobrecarga não atribuível não é dissipada nem rateada silenciosamente; resolução do mestre é explícita e auditada. Resultado de testes está no relatório de execução, não neste texto normativo.

## 10. Decisões R16 de 16/12/2026 — alcance futuro

Fonte: pacote00–04, D01–D13; matriz e divergências em `docs/reconciliacao-r16.md`. A/E/P/? e R/F/B distinguem regra, baseline, proposta/lacuna e execução; nenhum lote08, inclusiveL00/L01, autorizado.

- D01 seleção de playtest adiada.195 talentos/107 descrições recuperados não são importação/habilitação.
- D03 Ascensão3/6/10 por rodada GLOBAL10s, sem débito extra por turno extra; desconexão individual não pausa mesa. Inconsciência encerra Ascensão normal. Ressurgimento exige morte verdadeira e elegibilidade, não simples Moribundo; sem dupla recarga. Aceitação fixa duas capacidades na evolução (≤500 experimental); primeira fração de rodada aberta.
- D04 qualquer usuário legítimo de Strahl com energia demoníaca pode sacrificar; acima do HP disponível dispara e morre diretamente. Exceção de importante por mestre, detalhes dos blocos100/equivalência pendentes. Trwanie proíbe TODO Strahl, mesmo sem sacrifício. DM04 também amplia referência do denominador; DM03+04/ceil final ainda proposta. Executor futuro: fundação atual não deve fingir disparo/óbito integrado.
- D05 regeneração automática prioriza parcela elegível mais barata, deliberada escolhe explicitamente; origem divina3× inclusive anatomia; solar inelegível. Eref é referência padronizada, não estoque pessoal. Tabelas puras deliberadas10/11/12/13/14/15 versus revisão C43050–43061 de10/12/14/16/18/20 conflitam experimentalmente: bloquear números sem escolher silenciosamente.
- D06 sol por rodada global, nuvem50%, sombra sem incidência0; positivo→zero não transbordaHP; sol atinge caído. Corrosão base pós-mitigação PRÉ-clamp,45% pura/22,5% híbrida em3rodadas sem recursão. DOT convencional/corrosão/sangramento não causam dano no caído, mas duração corre sem backlog. Fim de Ascensão divina remove corrosão e bloqueia reentrada até fim original. Arredondamento/ordens simultâneas pendentes. Tipo Solar genérico não implementa exposição ambiental.
- D07 Trwanie: HP congelado, cura/Eco descartados; limiar/mitigação antes do armazenamento. Final agrega todo dano num impacto para HP/sobrevivência (400+200+150=750), conserva proveniência/anatomia individual, sem remitigação. Piso de máximo conforme§4; ciclo desse piso ainda aberto.
- D08 Hartowanie pessoal: proteção após pagar ativação; primeira manutenção no fim da próxima rodada global, falha encerra, fim voluntário antes da cobrança. Dosk amplia redução, não limiar5%;40→50 é exemplo experimental, não coeficiente universal. Fatores multiplicativos, ceil final:75*.85*1.15=73,3125→74 antes de controle. Sem executor racial nesta rodada.
- D10 Expansão: tratamento remove CD e lesão/bloqueio, nunca contador; lesão rola antes de abrir, domínio lesionado não abre. Consumo da falha permanece aberto.
- D12 arma de Zbrojownia integra energia própria e pode gerar Eco se cumpre TODOS os filtros convencionais; só materializar não gera Eco. Avatar real, conhecimento próprio/terceiro e aspecto distintos; exames são lore. Conceitos exigem arbitragem delimitada.
- D13 atribuição futura: prevenção por etapa; comum0HP down+kill, importante down até morte efetiva, sem inferir NPC=comum. Assistência por contribuição efetiva, única por contribuinte/eliminação, sem mínimo, categorias acumuláveis. Reflexão credita dano/kill ao refletor e custo/uso ao originador. Trwanie distribui efetivo/overkill proporcional, maior contribuinte recebe down/kill; empate/frações pendentes. Ausentes pesos/preços/munição ficam indisponíveis, nunca0. Analytics não é fonte de verdade e não é implementado agora.

## 11. Decisão autoral posterior — Strahl e Vox em área (17/12/2026)

ADR `docs/decisions/0016-l04-strahl-17-12.md` substitui os trechos conflitantes de D04: sacrifício vital somente no Strahl convencional; igualdade dispara e entra em sobrevivência, superior dispara e morre (exceções importantes permanecem arbitradas). Mestre reativo somente convencional. Variantes e DM01–DM04 revisados no ADR, sem importação. Vox em área já pago exclui individualmente alvos que perderam geometria, preservando cobrança única e atomicidade de erros técnicos.
