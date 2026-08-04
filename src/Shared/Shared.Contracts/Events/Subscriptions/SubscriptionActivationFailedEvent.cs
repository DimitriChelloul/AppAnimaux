using Shared.Contracts.Events.Abstractions;

namespace Shared.Contracts.Events.Subscriptions;

public sealed record SubscriptionActivationFailedEvent : IntegrationEvent
{
    public Guid PaymentId { get; init; }
    public Guid UserId { get; init; }
    public string PlanCode { get; init; } = default!;
    public string ReasonCode { get; init; } = default!;
    public string Reason { get; init; } = default!;
}
