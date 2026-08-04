using Dapper;
using PaymentService.DAL.Interfaces;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;
using Shared.Persistence.Abstractions;

namespace PaymentService.DAL.Repositories;

public sealed class ProfessionalSubscriptionWorkflowRepository
    : IProfessionalSubscriptionWorkflowRepository
{
    private readonly IDbConnectionFactory _db;

    public ProfessionalSubscriptionWorkflowRepository(IDbConnectionFactory db) => _db = db;

    public async Task StartAsync(ProfessionalSubscriptionWorkflow workflow, CancellationToken ct)
    {
        using var connection = _db.Create();
        await connection.ExecuteAsync(
            """
            INSERT INTO professional_subscription_workflows(
                id, professional_id, plan_code, checkout_session_id,
                status, created_at, updated_at)
            VALUES(
                @Id, @ProfessionalId, @PlanCode, @CheckoutSessionId,
                'pending_payment', now(), now())
            ON CONFLICT (checkout_session_id) DO NOTHING
            """,
            new
            {
                workflow.Id,
                workflow.ProfessionalId,
                PlanCode = workflow.PlanCode.ToString(),
                workflow.CheckoutSessionId
            });
    }

    public async Task ApplyStripeStatusAsync(
        Guid professionalId,
        PlanCode planCode,
        string? checkoutSessionId,
        string? stripeCustomerId,
        string? stripeSubscriptionId,
        SubscriptionStatus status,
        string? failureReason,
        CancellationToken ct)
    {
        using var connection = _db.Create();
        var workflowStatus = status switch
        {
            SubscriptionStatus.Active => "active",
            SubscriptionStatus.PastDue => "past_due",
            SubscriptionStatus.Canceled => "canceled",
            SubscriptionStatus.Failed => "failed",
            _ => "pending_payment"
        };

        var changed = await connection.ExecuteAsync(
            """
            UPDATE professional_subscription_workflows
            SET status = @Status,
                stripe_customer_id = COALESCE(@StripeCustomerId, stripe_customer_id),
                stripe_subscription_id = COALESCE(@StripeSubscriptionId, stripe_subscription_id),
                failure_reason = @FailureReason,
                completed_at = CASE WHEN @Status IN ('active', 'canceled', 'failed') THEN now() ELSE completed_at END,
                updated_at = now()
            WHERE id = (
                SELECT id
                FROM professional_subscription_workflows
                WHERE professional_id = @ProfessionalId
                  AND (@CheckoutSessionId IS NULL OR checkout_session_id = @CheckoutSessionId)
                ORDER BY created_at DESC
                LIMIT 1
            )
            """,
            new
            {
                ProfessionalId = professionalId,
                CheckoutSessionId = checkoutSessionId,
                StripeCustomerId = stripeCustomerId,
                StripeSubscriptionId = stripeSubscriptionId,
                Status = workflowStatus,
                FailureReason = failureReason
            });

        if (changed == 0)
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO professional_subscription_workflows(
                    id, professional_id, plan_code, checkout_session_id,
                    stripe_customer_id, stripe_subscription_id, status,
                    failure_reason, created_at, updated_at, completed_at)
                VALUES(
                    @Id, @ProfessionalId, @PlanCode, @CheckoutSessionId,
                    @StripeCustomerId, @StripeSubscriptionId, @Status,
                    @FailureReason, now(), now(),
                    CASE WHEN @Status IN ('active', 'canceled', 'failed') THEN now() ELSE null END)
                ON CONFLICT (checkout_session_id) DO UPDATE SET
                    stripe_customer_id = COALESCE(EXCLUDED.stripe_customer_id, professional_subscription_workflows.stripe_customer_id),
                    stripe_subscription_id = COALESCE(EXCLUDED.stripe_subscription_id, professional_subscription_workflows.stripe_subscription_id),
                    status = EXCLUDED.status,
                    failure_reason = EXCLUDED.failure_reason,
                    updated_at = now()
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    ProfessionalId = professionalId,
                    PlanCode = planCode.ToString(),
                    CheckoutSessionId = checkoutSessionId ?? $"recovered:{stripeSubscriptionId ?? Guid.NewGuid().ToString("N")}",
                    StripeCustomerId = stripeCustomerId,
                    StripeSubscriptionId = stripeSubscriptionId,
                    Status = workflowStatus,
                    FailureReason = failureReason
                });
        }
    }
}
