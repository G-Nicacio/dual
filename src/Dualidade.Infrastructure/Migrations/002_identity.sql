CREATE TABLE app_users (
    id uuid PRIMARY KEY,
    email text NOT NULL UNIQUE,
    display_name text NOT NULL,
    password_hash text NOT NULL,
    failed_attempts integer NOT NULL DEFAULT 0,
    locked_until timestamptz,
    active boolean NOT NULL DEFAULT true
);
CREATE TABLE app_sessions (
    token_hash text PRIMARY KEY,
    user_id uuid NOT NULL REFERENCES app_users,
    expires_at timestamptz NOT NULL
);
CREATE INDEX sessions_user ON app_sessions(user_id);
CREATE TABLE app_campaigns (
    id uuid PRIMARY KEY,
    creator_id uuid NOT NULL REFERENCES app_users,
    creation_command uuid NOT NULL,
    creation_name text NOT NULL,
    state jsonb NOT NULL,
    UNIQUE (creator_id, creation_command)
);
CREATE TABLE campaign_receipts (
    campaign_id uuid NOT NULL REFERENCES app_campaigns,
    actor_id uuid NOT NULL REFERENCES app_users,
    command_id uuid NOT NULL,
    receipt jsonb NOT NULL,
    PRIMARY KEY(campaign_id,actor_id,command_id)
);
CREATE TABLE campaign_events (
    event_id uuid PRIMARY KEY,
    campaign_id uuid NOT NULL REFERENCES app_campaigns,
    sequence bigint NOT NULL,
    actor_id uuid NOT NULL REFERENCES app_users,
    command_id uuid NOT NULL,
    rule_version text NOT NULL,
    game_time_seconds numeric NOT NULL,
    event jsonb NOT NULL,
    UNIQUE(campaign_id, sequence)
);
CREATE TRIGGER campaign_events_append_only BEFORE UPDATE OR DELETE ON campaign_events
FOR EACH ROW EXECUTE FUNCTION reject_event_mutation();
CREATE TABLE campaign_outbox (
    event_id uuid PRIMARY KEY REFERENCES campaign_events,
    campaign_id uuid NOT NULL REFERENCES app_campaigns,
    delivered_at timestamptz
);
