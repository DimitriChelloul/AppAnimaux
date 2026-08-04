namespace PaymentService.Domain.Entities;

public sealed class SubscriptionActivationSaga
{
    public Guid PaymentId { get; init; }
    public Guid UserId { get; init; }
    public string PlanCode { get; init; } = default!;
}
