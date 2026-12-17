# L01.6c — Candidato comum de ação no turno

16/12/2026. Diretor informou sucesso de L01.6b; sem log detalhado. Ação comum, bônus e livre usam a mesma mutação de `CombatSession.Spend`, agora extraída para `CombatActionRules`. O candidato puro permite aos futuros adaptadores compor o gasto com pagamento e efeito numa transação; não consome RNG, Energy ou revisão nem registra evento sozinho. Reutiliza as restrições de combate, rejeita revisão antiga, turno alheio, pausa, reação/decisão/rodada/trajetória pendente e ator incapaz.

Não interpreta `ManifestationActivation.ActionCost` textual, não transforma custo ausente em ação livre, não dá acesso a poderes e não recebe autoridade do cliente. O custo tipado e os requisitos corporais/vocais devem vir de adaptador aprovado; nenhuma nova API. Movimento, reação, consumo parcial, instante de compromisso em janelas específicas e contratos de dano/natureza/origem continuam fora deste recorte. Não usar o candidato como execução isolada ou substituir o fluxo transacional de campanha.

Sete casos de teste preparados: três custos já suportados, equivalência com `CombatSession`, janela passiva, ausência de mutação/RNG/pagamento e recusas. SDK indisponível no ambiente Leo; execução local Windows pendente. Sem L02, importação de poderes ou mudanças normativas.
