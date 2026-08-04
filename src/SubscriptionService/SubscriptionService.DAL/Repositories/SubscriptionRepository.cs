namespace SubscriptionService.DAL.Repositories;

using Dapper;
using Shared.Persistence.Abstractions;
using SubscriptionService.Domain.Entities;

public sealed class SubscriptionRepository : ISubscriptionRepository
{
    private readonly IDbConnectionFactory _db;
    public SubscriptionRepository(IDbConnectionFactory db) => _db = db;

    public async Task<Guid> ActivateForPaymentAsync(Subscription sub, Guid paymentId, CancellationToken ct)
    {
        using var cn = _db.Create();
        cn.Open();

        var existingId = await cn.ExecuteScalarAsync<Guid?>(
            "SELECT id FROM subscriptions WHERE payment_id = @PaymentId",
            new { PaymentId = paymentId });
        if (existingId.HasValue) return existingId.Value;

        var id = sub.Id == Guid.Empty ? Guid.NewGuid() : sub.Id;
        await cn.ExecuteAsync(
            """
            UPDATE subscriptions
            SET status = 'superseded', updated_at = now()
            WHERE user_id = @UserId
              AND status IN ('trialing', 'active', 'past_due')
            """,
            new { sub.UserId });

        await cn.ExecuteAsync(
            """
            INSERT INTO subscriptions(
              id, user_id, plan_id, status,
              start_at, current_period_start, current_period_end,
              cancel_at_period_end, payment_id, created_at, updated_at
            )
            VALUES(
              @Id, @UserId, @PlanId, @Status,
              @StartAt, @CurrentPeriodStart, @CurrentPeriodEnd,
              false, @PaymentId, now(), now()
            )
            """,
            new
            {
                Id = id,
                sub.UserId,
                sub.PlanId,
                sub.Status,
                sub.StartAt,
                sub.CurrentPeriodStart,
                sub.CurrentPeriodEnd,
                PaymentId = paymentId
            });

        return id;
    }
}
