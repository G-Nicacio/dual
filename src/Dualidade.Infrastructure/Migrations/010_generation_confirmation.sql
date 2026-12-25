-- Private receipt and logical-person consumption. Canonical state/event/outbox commit in same transaction.
CREATE TABLE generation_confirmation_receipts (
    campaign_id uuid NOT NULL REFERENCES app_campaigns,
    actor_id uuid NOT NULL REFERENCES app_users,
    command_id uuid NOT NULL,
    receipt jsonb NOT NULL,
    PRIMARY KEY (campaign_id, actor_id, command_id)
);
CREATE TABLE generation_confirmed_candidates (
    campaign_id uuid NOT NULL REFERENCES app_campaigns,
    draft_id uuid NOT NULL,
    draft_revision bigint NOT NULL,
    candidate_id text NOT NULL,
    character_id uuid NOT NULL,
    PRIMARY KEY (campaign_id, draft_id, candidate_id),
    UNIQUE (campaign_id, character_id),
    FOREIGN KEY (campaign_id, draft_id, draft_revision)
        REFERENCES generation_draft_revisions(campaign_id, draft_id, revision)
);
