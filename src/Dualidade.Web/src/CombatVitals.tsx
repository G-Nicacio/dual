export type VitalPreview = { vitalCost?: number; lifeAfter?: number | null };

export function CombatVitals({ preview }: { preview: VitalPreview }) {
  if (!preview.vitalCost) return null;
  return <p role="alert">Sacrifício vital: {preview.vitalCost} HP, cobrado depois do disparo mesmo se errar.
    {preview.lifeAfter === 3 ? ' ATENÇÃO: este disparo causa morte direta do conjurador.'
      : preview.lifeAfter === 2 ? ' ATENÇÃO: este disparo zera seu HP e inicia sobrevivência.' : ' O conjurador permanece vivo.'}</p>;
}
