using PrivateMessagingService.DAL.Repositories;
using Shared.Contracts.Events.HelpRequests;

namespace PrivateMessagingService.BLL.Services;

public sealed class HelpOfferConversationHandler
{
    private readonly IConversationRepository _conversations;

    public HelpOfferConversationHandler(IConversationRepository conversations) => _conversations = conversations;

    public Task<Guid> HandleCreatedAsync(HelpOfferCreatedEvent evt, CancellationToken ct) =>
        _conversations.GetOrCreateForHelpOfferAsync(
            evt.HelpRequestId,
            evt.HelpOfferId,
            evt.RequesterUserId,
            evt.HelperUserId,
            string.IsNullOrWhiteSpace(evt.Title) ? "Entraide" : evt.Title.Trim(),
            ct);

    public Task<Guid> HandleAcceptedAsync(HelpOfferAcceptedEvent evt, CancellationToken ct) =>
        _conversations.GetOrCreateForHelpOfferAsync(
            evt.HelpRequestId,
            evt.HelpOfferId,
            evt.RequesterUserId,
            evt.HelperUserId,
            string.IsNullOrWhiteSpace(evt.Title) ? "Entraide" : evt.Title.Trim(),
            ct);
}
