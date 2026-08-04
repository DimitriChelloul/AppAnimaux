using System.Text.Json;
using Shared.Contracts.Events.Abstractions;
using Shared.Contracts.Events.Payments;
using Shared.Contracts.Events.Subscriptions;
using Shared.Contracts.Messaging;
using Shared.Messaging.Outbox;
using Shared.Messaging.Serialization;
using SubscriptionService.BLL.Handlers;
using SubscriptionService.DAL.Repositories;
using SubscriptionService.Domain.Entities;

namespace SubscriptionService.Tests;

public sealed class SubscriptionSagaTests
{
    [Fact]
    public async Task Valid_payment_activates_subscription_and_confirms_saga()
    {
        var plan = new Plan
        {
            Id = Guid.NewGuid(),
            Code = "PREMIUM",
            Name = "Premium",
            Period = "monthly"
        };
        var subscriptions = new FakeSubscriptionRepository();
        var outbox = new CapturingOutbox();
        var handler = new PaymentSucceededHandler(new FakePlanRepository(plan), subscriptions, outbox);
        var paymentId = Guid.NewGuid();

        await handler.HandleAsync(new PaymentSucceededEvent
        {
            PaymentId = paymentId,
            UserId = Guid.NewGuid(),
            PurposeType = "subscription",
            PlanCode = plan.Code,
            SourceService = "PaymentService"
        }, CancellationToken.None);

        Assert.Equal(paymentId, subscriptions.PaymentId);
        Assert.Equal(EventTypes.Subscriptions.SubscriptionActivated, outbox.EventType);
        var envelope = JsonSerializer.Deserialize<EventEnvelope<SubscriptionActivatedEvent>>(
            outbox.Payload!, JsonDefaults.Options);
        Assert.Equal(paymentId, envelope!.Data.PaymentId);
        Assert.Equal(subscriptions.SubscriptionId, envelope.Data.SubscriptionId);
    }

    [Fact]
    public async Task Unknown_plan_emits_failure_without_creating_subscription()
    {
        var subscriptions = new FakeSubscriptionRepository();
        var outbox = new CapturingOutbox();
        var handler = new PaymentSucceededHandler(new FakePlanRepository(null), subscriptions, outbox);
        var paymentId = Guid.NewGuid();

        await handler.HandleAsync(new PaymentSucceededEvent
        {
            PaymentId = paymentId,
            UserId = Guid.NewGuid(),
            PurposeType = "subscription",
            PlanCode = "UNKNOWN",
            SourceService = "PaymentService"
        }, CancellationToken.None);

        Assert.Null(subscriptions.PaymentId);
        Assert.Equal(EventTypes.Subscriptions.SubscriptionActivationFailed, outbox.EventType);
        var envelope = JsonSerializer.Deserialize<EventEnvelope<SubscriptionActivationFailedEvent>>(
            outbox.Payload!, JsonDefaults.Options);
        Assert.Equal("unknown_plan", envelope!.Data.ReasonCode);
    }

    private sealed class FakePlanRepository(Plan? plan) : IPlanRepository
    {
        public Task<Plan?> GetByCodeAsync(string code, CancellationToken ct)
            => Task.FromResult(plan);

        public Task SeedDefaultsIfEmptyAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakeSubscriptionRepository : ISubscriptionRepository
    {
        public Guid? PaymentId { get; private set; }
        public Guid SubscriptionId { get; } = Guid.NewGuid();

        public Task<Guid> ActivateForPaymentAsync(Subscription sub, Guid paymentId, CancellationToken ct)
        {
            PaymentId = paymentId;
            return Task.FromResult(SubscriptionId);
        }
    }

    private sealed class CapturingOutbox : IOutboxRepository
    {
        public string? EventType { get; private set; }
        public string? Payload { get; private set; }

        public Task AddAsync(Guid messageId, string eventType, string payloadJson,
            string? aggregateType, Guid? aggregateId, CancellationToken ct = default)
        {
            EventType = eventType;
            Payload = payloadJson;
            return Task.CompletedTask;
        }

        public Task AddAsync(Guid messageId, string eventType, string payloadJson,
            string? aggregateType, Guid? aggregateId, DateTimeOffset occurredOn,
            CancellationToken ct = default)
            => AddAsync(messageId, eventType, payloadJson, aggregateType, aggregateId, ct);
    }
}
