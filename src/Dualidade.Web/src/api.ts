export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}
const errors: Record<string, string> = {
  energy_stock_not_recorded: 'O mestre precisa registrar o estoque verdadeiro antes de inicializar os recursos.',
  resources_not_initialized: 'O mestre ainda não inicializou os recursos desta ficha.',
  energy_policy_unavailable: 'Política de pagamento indisponível para este personagem.',
  energy_limit_exceeded: 'A demanda ultrapassa o limite energético permitido. Nenhum pagamento foi aplicado.',
  insufficient_energy: 'Saldo de Energy insuficiente. A parcela protegida não pode ser utilizada.',
  ambient_payment_requires_approval: 'O pagamento pelo ambiente exige autorização explícita do mestre.',
  health_state_blocks_use: 'O estado de saúde impede este uso.',
  vital_payment_unavailable: 'Pagamento vital não autorizado ou indisponível nesta situação.',
  passive_window_closed: 'A janela de reforço passivo está fechada. O mestre precisa confirmar a janela antes da primeira ação.',
  invalid_rest_plan: 'Confira duração, participantes e atividades individuais do descanso.',
  invalid_rest_intervals: 'Os intervalos devem cobrir toda a duração, sem lacunas ou atividades simultâneas.',
  watch_activity_requires_ruling: 'O mestre precisa classificar a vigília antes de calcular a recuperação.',
  rest_eligibility_required: 'Confirme a duração mínima e registre a decisão individual sobre os usos.',
  time_decision_pending: 'Resolva a decisão temporal pendente antes de continuar.',
  rest_in_progress: 'Há um descanso em andamento. Retome ou cancele o plano original.',
  invalid_rest_approval: 'Esta autorização é inválida ou já foi aplicada. Confira os resultados atuais.',
  invalid_timed_effect: 'Confira duração, política de manutenção e modificador temporário.',
  ledger_policy_pending: 'A origem ou reconciliação das parcelas depende de decisão explícita do mestre (P06).',
  healing_allocation_required: 'Escolha as parcelas curáveis e sua ordem explícita.',
  healing_restricted: 'Uma parcela escolhida impede este método de recuperação.',
  dead_no_revival: 'Cura convencional não revive um personagem declarado morto.',
  resource_admin_required: 'Use o painel Energy e saúde para registrar mudanças de recursos.',
  invalid_credentials: 'E-mail ou senha inválidos. Se necessário, aguarde um minuto e tente novamente.',
  forbidden: 'Seu acesso não permite esta alteração.', not_found: 'Não encontramos este recurso.',
  stale_revision: 'A mesa mudou. Confira os dados atuais e tente novamente.',
  idempotency_conflict: 'Esta confirmação já foi usada. Atualize a mesa.',
  invalid_command: 'Confira os campos informados.', invalid_csrf: 'Atualize a página e tente novamente.',
  budget_exceeded: 'A distribuição ultrapassa o orçamento. Nenhuma alteração foi aplicada.',
  invalid_allocation: 'Investimentos não podem alterar o natural, bônus externos ou devolver pontos nesta distribuição.',
  invalid_sheet: 'A ficha contém valores inválidos. Confira mínimos, perícias (máximo 10) e orçamento.',
  allocation_locked: 'A distribuição está travada durante o encontro. O mestre precisa abrir a janela após encerrá-lo.',
  allocation_incomplete: 'Ainda há pontos ou escolhas pendentes. Conteúdo ausente não será inventado para concluir a ficha.',
  pending_allocation: 'Distribuição pendente: o próximo encontro exige conclusão ou ressalva explícita do mestre.',
  xp_cap_policy_pending: 'A política de XP no teto ainda depende de decisão. Nenhum XP geral foi aplicado.',
  mastery_cost_policy_pending: 'O custo de compra de rank depende de uma decisão registrada pelo mestre.',
  invalid_mastery_policy: 'Informe seis custos inteiros: rank 0 igual a zero, ranks 1 a 5 positivos, com a fonte da decisão.',
  talent_unavailable: 'Talento indisponível: confira aprovação, nível, pré-requisitos e aquisição anterior.',
  invalid_catalog: 'Catálogo inválido: confira IDs, fonte, revisões, dependências e ciclos.',
  acquired_catalog_revision_pinned: 'O catálogo já possui aquisições. Preserve as definições e revisões utilizadas.',
  catalog_revision_conflict: 'Uma revisão verificada é imutável. Não altere seu conteúdo mantendo a mesma versão.',
  potential_policy_pending: 'A combinação de potenciais depende de decisão explícita. Nenhum empilhamento foi presumido.',
  modifier_conflict_requires_gm: 'Dois overrides têm a mesma prioridade. O mestre precisa resolver o conflito.',
  resource_reconciliation_required: 'Essa alteração exige reconciliar os recursos atuais. Nenhuma cura ou ajuste automático foi aplicado.',
  sheet_not_initialized: 'O mestre ainda não inicializou esta ficha mecânica.',
  sheet_already_initialized: 'Esta ficha já foi inicializada. Atualize a página.',
  reason_required: 'Registre a fonte ou o motivo da concessão do mestre.',
};
export async function csrf(): Promise<string> {
  const result = await fetch('/api/auth/csrf');
  return ((await result.json()) as { token: string }).token;
}
export async function api<T>(path: string, data?: unknown): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, data === undefined ? { cache: 'no-store' } : {
      method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await csrf() }, body: JSON.stringify(data),
    });
  } catch { throw new Error('Não foi possível conectar à mesa. Tente novamente.'); }
  if (!response.ok) {
    const error = await response.json().catch(() => ({})) as { error?: string };
    throw new ApiError(response.status, errors[error.error ?? ''] ?? (response.status === 401 ? 'Entre para continuar.' : 'Não foi possível concluir a solicitação.'));
  }
  const text = await response.text();
  return text ? JSON.parse(text) as T : undefined as T;
}
