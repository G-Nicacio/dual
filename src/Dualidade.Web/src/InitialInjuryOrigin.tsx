import { CreationRecord } from './CreationRecord';
import { injuryText, injuryToday, type InitialInjury } from './generationReview';

type InjuryRecord = { recordedAt: string; injuries: (InitialInjury & { id: string })[] };

// D09-117
export function InitialInjuryOrigin({ campaign, character, current }: { campaign: string; character: string; current: { id: string; region: string; condition: string; neurological: boolean }[] }) {
  return <CreationRecord<InjuryRecord> path={`/api/campaigns/${campaign}/characters/${character}/initial-injuries`}
    title="Lesões declaradas na criação do NPC" empty="Sem registro de lesão inicial para esta ficha.">{record => <>
      <ul>{record.injuries.map(injury => <li key={injury.id}>{injuryText(injury)} · Fonte: {injury.source}{injuryToday(injury, current.find(item => item.id === injury.id))}</li>)}</ul>
      <p className="muted">É o que foi declarado naquele momento, não o estado atual. Não indica dano, autor ou recuperação e não altera a ficha.</p>
    </>}</CreationRecord>;
}
