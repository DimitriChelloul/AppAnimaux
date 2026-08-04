namespace SubscriptionService.DAL.Repositories;

using SubscriptionService.Domain.Entities;

public interface ISubscriptionRepository
{
    Task<Guid> ActivateForPaymentAsync(Subscription sub, Guid paymentId, CancellationToken ct);
}
