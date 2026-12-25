-- Combat events leave the live campaign document once no rule reads them; they remain readable here.
CREATE TABLE campaign_combat_events (
    campaign_id uuid NOT NULL REFERENCES app_campaigns,
    encounter_id text NOT NULL,
    sequence bigint NOT NULL,
    event jsonb NOT NULL,
    PRIMARY KEY (campaign_id, encounter_id, sequence)
);
