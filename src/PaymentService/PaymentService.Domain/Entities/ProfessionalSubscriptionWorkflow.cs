using PaymentService.Domain.Enums;

namespace PaymentService.Domain.Entities;

public sealed class ProfessionalSubscriptionWorkflow
{
    public Guid Id { get; init; }
    public Guid ProfessionalId { get; init; }
    public PlanCode PlanCode { get; init; }
    public string CheckoutSessionId { get; init; } = default!;
}
