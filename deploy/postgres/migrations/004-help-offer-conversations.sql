\connect privatemessaging_db

ALTER TABLE conversations
    ADD COLUMN IF NOT EXISTS help_request_id uuid,
    ADD COLUMN IF NOT EXISTS help_offer_id uuid;

DROP INDEX IF EXISTS ux_conversations_help_offer_id;
CREATE UNIQUE INDEX ux_conversations_help_offer_id
    ON conversations (help_offer_id);

CREATE TABLE IF NOT EXISTS inbox_messages (
    message_id uuid PRIMARY KEY,
    event_type varchar(200) NOT NULL,
    processed_on timestamptz NOT NULL DEFAULT now()
);
