# MEGA2 — Isolamento de falhas de Relíquia N5–N6

D09-152/153/155: preservar candidatos válidos, confirmação da seleção integral atômica.

Em replay do rascunho original, planos de Relíquia alterados, indisponíveis ou sem identidade verificada são isolados por slot, desde que reste pelo menos um plano não consumido válido. O resultado preserva linha e plano históricos, marcados em `RelicFailures`, sem captura de maestrias nem autoridade. A revalidação só admite alteração de revisão e desse diagnóstico; todos os demais campos continuam sujeitos a SamePreview. Save compara integralmente o resultado refeito. Prepare/Confirm rejeitam qualquer seleção com slot inválido; readiness expõe o motivo. Nova prévia e cópia continuam estritas. Slots consumidos continuam exclusivamente derivados do registro transacional. Sem candidatos não consumidos válidos, permanece a recusa integral anterior. Sem reserva ou concessão de poderes.

Limite: isolamento abrange apenas os três erros de Relíquia explicitados; falhas globais da receita ou outras etapas continuam estritas. UI e marcação visual pendentes; não é regra autoral nova. Dois PG cobrem A confirmado, B alterado/ocupado e C ainda confirmável; seleção B+C rejeitada integralmente.
