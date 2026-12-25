import { CreationRecord } from './CreationRecord';
import type { InitialDeficit } from './generationReview';

type DeficitRecord = { recordedAt: string; hp?: InitialDeficit; energy?: InitialDeficit };
const amount = (value: number) => String(value).replace('.', ',');

// D09-117
export function InitialDeficitOrigin({ campaign, character, unattributed }: { campaign: string; character: string; unattributed: number }) {
  return <CreationRecord<DeficitRecord> path={`/api/campaigns/${campaign}/characters/${character}/initial-deficits`}
    title="Déficit declarado na criação do NPC" empty="Sem registro de déficit inicial para esta ficha.">{record => <>
      <ul>
        {record.hp && <li>HP: {amount(record.hp.amount)} abaixo do máximo · Fonte: {record.hp.source}</li>}
        {record.energy && <li>Energy: {amount(record.energy.amount)} abaixo da reserva · Fonte: {record.energy.source}</li>}
      </ul>
      <p className="muted">É o que foi declarado naquele momento, não o estado atual. Não indica lesão, causa ou recuperação e não altera a ficha.</p>
      {record.hp && <p>Hoje, a ficha tem {amount(unattributed)} de déficit de HP sem origem atribuída.</p>}
    </>}</CreationRecord>;
}
