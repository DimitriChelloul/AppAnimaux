using PaymentService.DAL.Interfaces;
using Shared.Contracts.Events.Subscriptions;
using Shared.Messaging.Abstractions;

namespace PaymentService.BLL.Handlers;

public sealed class SubscriptionActivatedSagaHandler
    : IIntegrationEventHandler<SubscriptionActivatedEvent>
{
    private readonly ISubscriptionActivationSagaRepository _sagas;

    public SubscriptionActivatedSagaHandler(ISubscriptionActivationSagaRepository sagas) => _sagas = sagas;

    public Task HandleAsync(SubscriptionActivatedEvent evt, CancellationToken ct)
        => _sagas.MarkActivatedAsync(evt.PaymentId, evt.SubscriptionId, ct);
}

public sealed class SubscriptionActivationFailedSagaHandler
    : IIntegrationEventHandler<SubscriptionActivationFailedEvent>
{
    private readonly ISubscriptionActivationSagaRepository _sagas;

    public SubscriptionActivationFailedSagaHandler(ISubscriptionActivationSagaRepository sagas) => _sagas = sagas;

    public Task HandleAsync(SubscriptionActivationFailedEvent evt, CancellationToken ct)
        => _sagas.MarkFailedAsync(evt.PaymentId, evt.ReasonCode, evt.Reason, ct);
}
