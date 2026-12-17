CREATE TABLE diagnostic_state (
    campaign_id uuid PRIMARY KEY,
    revision bigint NOT NULL CHECK (revision >= 0),
    state jsonb NOT NULL
);
CREATE TABLE diagnostic_projection (
    campaign_id uuid PRIMARY KEY REFERENCES diagnostic_state,
    state jsonb NOT NULL
);
CREATE TABLE command_receipts (
    campaign_id uuid NOT NULL REFERENCES diagnostic_state,
    actor_id uuid NOT NULL,
    command_id uuid NOT NULL,
    fingerprint text NOT NULL,
    result jsonb NOT NULL,
    PRIMARY KEY (campaign_id, actor_id, command_id)
);
CREATE TABLE domain_events (
    event_id uuid PRIMARY KEY,
    campaign_id uuid NOT NULL REFERENCES diagnostic_state,
    sequence bigint NOT NULL CHECK (sequence > 0),
    event jsonb NOT NULL,
    UNIQUE (campaign_id, sequence)
);
CREATE TABLE local_outbox (
    event_id uuid PRIMARY KEY REFERENCES domain_events,
    delivered_at timestamptz
);
CREATE FUNCTION reject_event_mutation() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN RAISE EXCEPTION 'Events are append-only'; END;
$$;
CREATE TRIGGER events_append_only BEFORE UPDATE OR DELETE ON domain_events
FOR EACH ROW EXECUTE FUNCTION reject_event_mutation();
