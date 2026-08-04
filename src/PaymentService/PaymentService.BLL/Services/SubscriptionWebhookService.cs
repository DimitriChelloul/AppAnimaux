namespace PaymentService.BLL.Services;

using System.Text.Json;
using PaymentService.BLL.DTOs;
using PaymentService.BLL.Interfaces;
using PaymentService.DAL.Interfaces;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;

public sealed class SubscriptionWebhookService : ISubscriptionWebhookService
{
    private readonly IWebhookEventRepository _webhooks;
    private readonly IStripeBillingService _stripe;
    private readonly IApplePurchaseService _apple;
    private readonly IGooglePurchaseService _google;
    private readonly IProfessionalSubscriptionService _professionals;
    private readonly IProfessionalSubscriptionRepository _professionalSubscriptions;
    private readonly IProfessionalSubscriptionWorkflowRepository _workflows;
    private readonly ISubscriptionInvoiceRepository _invoices;

    public SubscriptionWebhookService(
        IWebhookEventRepository webhooks,
        IStripeBillingService stripe,
        IApplePurchaseService apple,
        IGooglePurchaseService google,
        IProfessionalSubscriptionService professionals,
        IProfessionalSubscriptionRepository professionalSubscriptions,
        IProfessionalSubscriptionWorkflowRepository workflows,
        ISubscriptionInvoiceRepository invoices)
    {
        _webhooks = webhooks;
        _stripe = stripe;
        _apple = apple;
        _google = google;
        _professionals = professionals;
        _professionalSubscriptions = professionalSubscriptions;
        _workflows = workflows;
        _invoices = invoices;
    }

    public async Task<WebhookProcessResultDto> ProcessStripeAsync(string payload, string? signatureHeader, CancellationToken ct)
    {
        if (!_stripe.IsValidWebhookSignature(payload, signatureHeader))
            return new WebhookProcessResultDto(false, "Invalid Stripe signature.");

        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;
        var type = root.TryGetProperty("type", out var typeEl) ? typeEl.GetString() ?? "unknown" : "unknown";
        var eventId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(eventId))
            throw new InvalidOperationException("Stripe event id is required for idempotency.");

        var webhookId = await _webhooks.InsertAsync(new WebhookEvent
        {
            Id = Guid.NewGuid(),
            Provider = SubscriptionProvider.Stripe,
            EventType = type,
            ExternalEventId = eventId,
            Payload = payload
        }, ct);

        if (type is "checkout.session.completed" or "customer.subscription.created" or "customer.subscription.updated")
        {
            var obj = root.GetProperty("data").GetProperty("object");
            if (type == "checkout.session.completed" &&
                TryGetString(obj, "payment_status") is not ("paid" or "no_payment_required"))
            {
                await _webhooks.MarkProcessedAsync(webhookId, ct);
                return new WebhookProcessResultDto(true, "Checkout completed but payment is not confirmed.");
            }

            var professionalId = TryGetGuid(obj, "client_reference_id")
                ?? TryGetMetadataGuid(obj, "professionalId")
                ?? throw new InvalidOperationException("Stripe event has no professional identifier.");
            var planCode = TryGetMetadataPlan(obj, "planCode")
                ?? throw new InvalidOperationException("Stripe event has no plan code.");
            var customerId = TryGetString(obj, "customer") ?? throw new InvalidOperationException("Stripe customer id is missing.");
            var subscriptionId = TryGetString(obj, "subscription") ?? TryGetString(obj, "id")
                ?? throw new InvalidOperationException("Stripe subscription id is missing.");
            var status = MapStripeStatus(obj, type);

            await _professionals.UpsertFromStripeAsync(
                professionalId, planCode, customerId, subscriptionId, status,
                TryGetUnixDate(obj, "current_period_start") ?? DateTimeOffset.UtcNow,
                TryGetUnixDate(obj, "current_period_end") ?? DateTimeOffset.UtcNow.AddMonths(1), ct);
            await _workflows.ApplyStripeStatusAsync(
                professionalId, planCode,
                type == "checkout.session.completed" ? TryGetString(obj, "id") : null,
                customerId, subscriptionId, status, null, ct);
        }
        else if (type == "customer.subscription.deleted")
        {
            var obj = root.GetProperty("data").GetProperty("object");
            var subscriptionId = TryGetString(obj, "id") ?? throw new InvalidOperationException("Stripe subscription id is missing.");
            var existing = await _professionalSubscriptions.GetByStripeSubscriptionIdAsync(subscriptionId, ct)
                ?? throw new InvalidOperationException("Professional subscription was not found.");
            existing.Status = SubscriptionStatus.Canceled;
            existing.AutoRenew = false;
            existing.CanceledAt = DateTimeOffset.UtcNow;
            await _professionalSubscriptions.UpsertAsync(existing, ct);
            await _workflows.ApplyStripeStatusAsync(
                existing.ProfessionalId, PlanCode.ProFree, null, existing.StripeCustomerId,
                subscriptionId, SubscriptionStatus.Canceled, null, ct);
        }
        else if (type is "invoice.paid" or "invoice.payment_failed")
        {
            var obj = root.GetProperty("data").GetProperty("object");
            var stripeSubscriptionId = TryGetString(obj, "subscription");
            var existing = string.IsNullOrWhiteSpace(stripeSubscriptionId)
                ? null
                : await _professionalSubscriptions.GetByStripeSubscriptionIdAsync(stripeSubscriptionId, ct);
            var invoiceStatus = type == "invoice.paid" ? InvoiceStatus.Paid : InvoiceStatus.Failed;

            await _invoices.UpsertAsync(new SubscriptionInvoice
            {
                Id = Guid.NewGuid(),
                SubscriptionOwnerType = SubscriptionOwnerType.Professional,
                SubscriptionId = existing?.Id ?? Guid.Empty,
                Provider = SubscriptionProvider.Stripe,
                ExternalInvoiceId = TryGetString(obj, "id"),
                Amount = TryGetDecimalCents(obj, "amount_paid") ?? TryGetDecimalCents(obj, "amount_due") ?? 0,
                Currency = (TryGetString(obj, "currency") ?? "eur").ToUpperInvariant(),
                Status = invoiceStatus,
                InvoiceUrl = TryGetString(obj, "hosted_invoice_url"),
                PaidAt = type == "invoice.paid" ? DateTimeOffset.UtcNow : null
            }, ct);

            if (existing is not null)
            {
                existing.Status = type == "invoice.paid" ? SubscriptionStatus.Active : SubscriptionStatus.PastDue;
                existing.AutoRenew = true;
                await _professionalSubscriptions.UpsertAsync(existing, ct);
                await _workflows.ApplyStripeStatusAsync(
                    existing.ProfessionalId, PlanCode.ProFree, null, existing.StripeCustomerId,
                    existing.StripeSubscriptionId, existing.Status,
                    type == "invoice.payment_failed" ? "Stripe invoice payment failed." : null, ct);
            }
        }

        await _webhooks.MarkProcessedAsync(webhookId, ct);
        return new WebhookProcessResultDto(true, $"Stripe webhook processed: {type}");
    }

    public async Task<WebhookProcessResultDto> ProcessAppleAsync(string payload, CancellationToken ct)
    {
        var id = await _webhooks.InsertAsync(new WebhookEvent { Id = Guid.NewGuid(), Provider = SubscriptionProvider.Apple, EventType = "apple.notification", Payload = payload }, ct);
        var result = await _apple.ProcessServerNotificationAsync(payload, ct);
        await _webhooks.MarkProcessedAsync(id, ct);
        return result;
    }

    public async Task<WebhookProcessResultDto> ProcessGoogleAsync(string payload, CancellationToken ct)
    {
        var id = await _webhooks.InsertAsync(new WebhookEvent { Id = Guid.NewGuid(), Provider = SubscriptionProvider.Google, EventType = "google.notification", Payload = payload }, ct);
        var result = await _google.ProcessServerNotificationAsync(payload, ct);
        await _webhooks.MarkProcessedAsync(id, ct);
        return result;
    }

    private static SubscriptionStatus MapStripeStatus(JsonElement obj, string eventType)
    {
        if (eventType == "checkout.session.completed") return SubscriptionStatus.Active;
        return TryGetString(obj, "status") switch
        {
            "active" or "trialing" => SubscriptionStatus.Active,
            "past_due" or "unpaid" => SubscriptionStatus.PastDue,
            "canceled" => SubscriptionStatus.Canceled,
            _ => SubscriptionStatus.Pending
        };
    }

    private static string? TryGetString(JsonElement obj, string property)
        => obj.TryGetProperty(property, out var value) && value.ValueKind != JsonValueKind.Null ? value.GetString() : null;

    private static Guid? TryGetGuid(JsonElement obj, string property)
        => Guid.TryParse(TryGetString(obj, property), out var id) ? id : null;

    private static Guid? TryGetMetadataGuid(JsonElement obj, string key)
        => obj.TryGetProperty("metadata", out var metadata) && metadata.TryGetProperty(key, out var value) && Guid.TryParse(value.GetString(), out var id) ? id : null;

    private static PlanCode? TryGetMetadataPlan(JsonElement obj, string key)
        => obj.TryGetProperty("metadata", out var metadata) && metadata.TryGetProperty(key, out var value) && Enum.TryParse<PlanCode>(value.GetString(), out var plan) ? plan : null;

    private static decimal? TryGetDecimalCents(JsonElement obj, string property)
        => obj.TryGetProperty(property, out var value) && value.TryGetDecimal(out var cents) ? cents / 100m : null;

    private static DateTimeOffset? TryGetUnixDate(JsonElement obj, string property)
        => obj.TryGetProperty(property, out var value) && value.TryGetInt64(out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
