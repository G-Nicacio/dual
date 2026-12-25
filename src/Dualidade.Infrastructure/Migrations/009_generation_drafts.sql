-- Private draft revisions, separate from canonical campaign state and its event/outbox stream.
CREATE TABLE generation_draft_revisions (
    campaign_id uuid NOT NULL REFERENCES app_campaigns,
    draft_id uuid NOT NULL,
    revision bigint NOT NULL CHECK (revision > 0),
    campaign_revision bigint NOT NULL CHECK (campaign_revision >= 0),
    updated_by uuid NOT NULL REFERENCES app_users,
    schema_version integer NOT NULL CHECK (schema_version > 0),
    snapshot_json text NOT NULL CHECK (octet_length(snapshot_json) BETWEEN 1 AND 1048576),
    snapshot_hash text NOT NULL CHECK (snapshot_hash ~ '^[0-9A-F]{64}$'),
    PRIMARY KEY (campaign_id, draft_id, revision)
);
