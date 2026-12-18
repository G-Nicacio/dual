export type StrahlBenefits = { mastery: number; ignoresCover: boolean; entryReaction: boolean; accuracyBonus: number; proximityMultiplier: number; grossDamage: number; amplificationRemaining: number | null; amplified: boolean };
export type VitalPreview = { vitalCost?: number; lifeAfter?: number | null; strahl?: StrahlBenefits | null };

export function CombatVitals({ preview }: { preview: VitalPreview }) {
  return <>{preview.strahl && <p>Strahl · maestria {preview.strahl.mastery}. {preview.strahl.ignoresCover && 'Expert: ignora cobertura parcial/elevada; obstáculos e linha de efeito continuam válidos. '}{preview.strahl.entryReaction && 'Mestre: reação ao entrar em 2 m. '}
    Acerto adicional: +{preview.strahl.accuracyBonus}. Proximidade: ×{preview.strahl.proximityMultiplier}. Dano bruto antes do crítico: {preview.strahl.grossDamage}.
    {preview.strahl.amplificationRemaining !== null && ` DM04: ${preview.strahl.amplificationRemaining} utilizações restantes; ${preview.strahl.amplified ? 'ativado' : 'não ativado'}.`}</p>}
    {Boolean(preview.vitalCost) && <p role="alert">Sacrifício vital: {preview.vitalCost} HP, cobrado depois do disparo mesmo se errar.
    {preview.lifeAfter === 3 ? ' ATENÇÃO: este disparo causa morte direta do conjurador.'
      : preview.lifeAfter === 2 ? ' ATENÇÃO: este disparo zera seu HP e inicia sobrevivência.' : ' O conjurador permanece vivo.'}</p>}</>;
}

export function StrahlAmplification({ remaining, checked, onChange, disabled = false }: { remaining: number | null | undefined; checked: boolean; onChange: (checked: boolean) => void; disabled?: boolean }) {
  if (remaining == null) return null;
  return <label className="checkbox"><input type="checkbox" checked={checked && remaining > 0} disabled={disabled || remaining === 0} onChange={e => onChange(e.target.checked)} />Ativar DM04 — Devastação Infernal ({remaining} utilizações): +50% dano e referência energética.</label>;
}
