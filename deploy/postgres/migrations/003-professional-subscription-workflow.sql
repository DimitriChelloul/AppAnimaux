\connect payment_db

CREATE TABLE IF NOT EXISTS professional_subscription_workflows (
    id uuid PRIMARY KEY,
    professional_id uuid NOT NULL,
    plan_code varchar(50) NOT NULL,
    checkout_session_id text NOT NULL UNIQUE,
    stripe_customer_id text,
    stripe_subscription_id text,
    status varchar(30) NOT NULL,
    failure_reason text,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    completed_at timestamptz,
    CONSTRAINT ck_professional_subscription_workflow_status
        CHECK (status IN ('pending_payment', 'active', 'past_due', 'canceled', 'failed'))
);

CREATE INDEX IF NOT EXISTS idx_professional_subscription_workflows_owner
    ON professional_subscription_workflows(professional_id, created_at DESC);

CREATE INDEX IF NOT EXISTS idx_professional_subscription_workflows_status
    ON professional_subscription_workflows(status, updated_at);

CREATE INDEX IF NOT EXISTS idx_professional_subscription_workflows_stripe_subscription
    ON professional_subscription_workflows(stripe_subscription_id)
    WHERE stripe_subscription_id IS NOT NULL;
