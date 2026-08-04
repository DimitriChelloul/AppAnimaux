using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;

namespace PaymentService.DAL.Interfaces;

public interface IProfessionalSubscriptionWorkflowRepository
{
    Task StartAsync(ProfessionalSubscriptionWorkflow workflow, CancellationToken ct);

    Task ApplyStripeStatusAsync(
        Guid professionalId,
        PlanCode planCode,
        string? checkoutSessionId,
        string? stripeCustomerId,
        string? stripeSubscriptionId,
        SubscriptionStatus status,
        string? failureReason,
        CancellationToken ct);
}
