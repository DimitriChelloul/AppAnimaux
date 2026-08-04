\connect payment_db

CREATE TABLE IF NOT EXISTS subscription_activation_sagas (
    payment_id uuid PRIMARY KEY,
    user_id uuid NOT NULL,
    plan_code varchar(50) NOT NULL,
    status varchar(30) NOT NULL,
    subscription_id uuid,
    failure_code varchar(100),
    failure_reason text,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    completed_at timestamptz,
    CONSTRAINT ck_subscription_activation_saga_status
        CHECK (status IN ('pending_activation', 'completed', 'activation_failed',
                          'compensation_pending', 'compensated'))
);

CREATE INDEX IF NOT EXISTS idx_subscription_activation_sagas_status_updated
    ON subscription_activation_sagas(status, updated_at);

\connect subscription_db

ALTER TABLE subscriptions
    ADD COLUMN IF NOT EXISTS payment_id uuid;

CREATE UNIQUE INDEX IF NOT EXISTS uq_subscriptions_payment_id
    ON subscriptions(payment_id)
    WHERE payment_id IS NOT NULL;
