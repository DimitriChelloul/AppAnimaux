using Dapper;
using PaymentService.DAL.Interfaces;
using PaymentService.Domain.Entities;
using Shared.Persistence.Abstractions;

namespace PaymentService.DAL.Repositories;

public sealed class SubscriptionActivationSagaRepository : ISubscriptionActivationSagaRepository
{
    private readonly IDbConnectionFactory _db;

    public SubscriptionActivationSagaRepository(IDbConnectionFactory db) => _db = db;

    public async Task CreatePendingAsync(SubscriptionActivationSaga saga, CancellationToken ct)
    {
        using var connection = _db.Create();
        await connection.ExecuteAsync(
            """
            INSERT INTO subscription_activation_sagas(
                payment_id, user_id, plan_code, status, created_at, updated_at)
            VALUES (@PaymentId, @UserId, @PlanCode, 'pending_activation', now(), now())
            ON CONFLICT (payment_id) DO NOTHING
            """,
            saga);
    }

    public async Task MarkActivatedAsync(Guid paymentId, Guid subscriptionId, CancellationToken ct)
    {
        using var connection = _db.Create();
        var changed = await connection.ExecuteAsync(
            """
            UPDATE subscription_activation_sagas
            SET status = 'completed',
                subscription_id = @SubscriptionId,
                failure_code = null,
                failure_reason = null,
                completed_at = now(),
                updated_at = now()
            WHERE payment_id = @PaymentId
              AND status IN ('pending_activation', 'activation_failed')
            """,
            new { PaymentId = paymentId, SubscriptionId = subscriptionId });
        if (changed == 0)
        {
            throw new InvalidOperationException($"Subscription saga not found for payment '{paymentId}'.");
        }
    }

    public async Task MarkFailedAsync(Guid paymentId, string reasonCode, string reason, CancellationToken ct)
    {
        using var connection = _db.Create();
        var changed = await connection.ExecuteAsync(
            """
            UPDATE subscription_activation_sagas
            SET status = 'activation_failed',
                failure_code = @ReasonCode,
                failure_reason = @Reason,
                updated_at = now()
            WHERE payment_id = @PaymentId
              AND status = 'pending_activation'
            """,
            new { PaymentId = paymentId, ReasonCode = reasonCode, Reason = reason });
        if (changed == 0)
        {
            throw new InvalidOperationException($"Pending subscription saga not found for payment '{paymentId}'.");
        }
    }
}
