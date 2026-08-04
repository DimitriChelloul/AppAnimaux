namespace SubscriptionService.BLL.Handlers;

using System.Text.Json;
using Shared.Contracts.Events.Abstractions;
using Shared.Contracts.Events.Payments;
using Shared.Contracts.Events.Subscriptions;
using Shared.Contracts.Messaging;
using Shared.Messaging.Abstractions;
using Shared.Messaging.Outbox;
using Shared.Messaging.Serialization;
using SubscriptionService.DAL.Repositories;
using SubscriptionService.Domain.Entities;

public sealed class PaymentSucceededHandler : IIntegrationEventHandler<PaymentSucceededEvent>
{
    private readonly IPlanRepository _plans;
    private readonly ISubscriptionRepository _subs;
    private readonly IOutboxRepository _outbox;

    public PaymentSucceededHandler(IPlanRepository plans, ISubscriptionRepository subs, IOutboxRepository outbox)
    {
        _plans = plans;
        _subs = subs;
        _outbox = outbox;
    }

    public async Task HandleAsync(PaymentSucceededEvent evt, CancellationToken ct)
    {
        if (!string.Equals(evt.PurposeType, "subscription", StringComparison.OrdinalIgnoreCase)) return;

        if (string.IsNullOrWhiteSpace(evt.PlanCode))
        {
            await PublishFailureAsync(evt, "missing_plan", "PlanCode is required.", ct);
            return;
        }

        var plan = await _plans.GetByCodeAsync(evt.PlanCode, ct);
        if (plan is null)
        {
            await PublishFailureAsync(evt, "unknown_plan", $"Unknown plan code '{evt.PlanCode}'.", ct);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var end = plan.Period switch
        {
            "yearly" => now.AddYears(1),
            "one_time" => now,
            _ => now.AddMonths(1)
        };

        var subscriptionId = await _subs.ActivateForPaymentAsync(new Subscription
        {
            Id = Guid.NewGuid(),
            UserId = evt.UserId,
            PlanId = plan.Id,
            Status = "active",
            StartAt = now,
            CurrentPeriodStart = now,
            CurrentPeriodEnd = end
        }, evt.PaymentId, ct);

        await AddEventAsync(EventTypes.Subscriptions.SubscriptionActivated, new SubscriptionActivatedEvent
        {
            PaymentId = evt.PaymentId,
            SubscriptionId = subscriptionId,
            UserId = evt.UserId,
            PlanId = plan.Id,
            PlanCode = plan.Code,
            CurrentPeriodStart = now,
            CurrentPeriodEnd = end,
            CorrelationId = evt.CorrelationId ?? evt.PaymentId,
            CausationId = evt.EventId,
            SourceService = "SubscriptionService"
        }, subscriptionId, ct);
    }

    private Task PublishFailureAsync(PaymentSucceededEvent payment, string code, string reason, CancellationToken ct)
        => AddEventAsync(EventTypes.Subscriptions.SubscriptionActivationFailed, new SubscriptionActivationFailedEvent
        {
            PaymentId = payment.PaymentId,
            UserId = payment.UserId,
            PlanCode = payment.PlanCode ?? string.Empty,
            ReasonCode = code,
            Reason = reason,
            CorrelationId = payment.CorrelationId ?? payment.PaymentId,
            CausationId = payment.EventId,
            SourceService = "SubscriptionService"
        }, payment.PaymentId, ct);

    private Task AddEventAsync<T>(string type, T data, Guid aggregateId, CancellationToken ct)
        where T : IntegrationEvent
    {
        var messageId = Guid.NewGuid();
        var envelope = new EventEnvelope<T>(type, EventTypes.V1, data, DateTimeOffset.UtcNow, messageId);
        return _outbox.AddAsync(messageId, type, JsonSerializer.Serialize(envelope, JsonDefaults.Options),
            "subscription-saga", aggregateId, ct);
    }
}
