using PaymentService.Domain.Entities;

namespace PaymentService.DAL.Interfaces;

public interface ISubscriptionActivationSagaRepository
{
    Task CreatePendingAsync(SubscriptionActivationSaga saga, CancellationToken ct);
    Task MarkActivatedAsync(Guid paymentId, Guid subscriptionId, CancellationToken ct);
    Task MarkFailedAsync(Guid paymentId, string reasonCode, string reason, CancellationToken ct);
}
