-- Snapshots privados para correção auditada. Nunca são uma projeção para jogadores.
CREATE TABLE campaign_checkpoints (
    campaign_id uuid NOT NULL REFERENCES app_campaigns,
    revision bigint NOT NULL,
    metadata jsonb NOT NULL,
    state jsonb NOT NULL,
    PRIMARY KEY (campaign_id, revision)
);
UPDATE app_campaigns SET state=jsonb_set(state,'{Table}','null'::jsonb) WHERE NOT (state ? 'Table');
