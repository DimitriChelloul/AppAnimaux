using PrivateMessagingService.BLL.Models;
using PrivateMessagingService.BLL.Services;
using PrivateMessagingService.DAL.Repositories;
using PrivateMessagingService.Domain.Entities;
using Shared.Contracts.Events.HelpRequests;
using Shared.Messaging.Outbox;

namespace PrivateMessagingService.Tests;

public sealed class HelpOfferConversationTests
{
    private readonly Guid _requester = Guid.NewGuid();
    private readonly Guid _helper = Guid.NewGuid();
    private readonly Guid _thirdParty = Guid.NewGuid();
    private readonly Guid _requestId = Guid.NewGuid();
    private readonly Guid _offerId = Guid.NewGuid();

    [Fact]
    public async Task Inbox_and_read_receipts_are_scoped_to_members()
    {
        var (_, handler, app) = CreateSystem();
        var id = await handler.HandleCreatedAsync(CreatedEvent(), default);
        var message = await app.SendMessageAsync(_helper, id, new("Disponible", "text", null), default);

        Assert.Equal(id, Assert.Single((await app.GetMineAsync(_requester, 1, 20, default)).Items).Id);
        Assert.Empty((await app.GetMineAsync(_thirdParty, 1, 20, default)).Items);
        Assert.False(await app.MarkReadAsync(_thirdParty, id, new(message!.Id), default));
        Assert.True(await app.MarkReadAsync(_requester, id, new(message.Id), default));
    }

    [Fact]
    public async Task Requester_and_helper_can_exchange_before_acceptance()
    {
        var (repository, handler, app) = CreateSystem();
        var conversationId = await handler.HandleCreatedAsync(CreatedEvent(), default);

        Assert.NotNull(await app.SendMessageAsync(_helper, conversationId, new("Je peux aider", "text", null), default));
        Assert.NotNull(await app.SendMessageAsync(_requester, conversationId, new("Merci", "text", null), default));
        Assert.Equal(2, (await app.GetMessagesAsync(_requester, conversationId, 1, 50, default)).Count);
        Assert.Equal(2, repository.Messages.Count);
    }

    [Fact]
    public async Task Third_party_cannot_read_or_write()
    {
        var (_, handler, app) = CreateSystem();
        var conversationId = await handler.HandleCreatedAsync(CreatedEvent(), default);

        Assert.Null(await app.SendMessageAsync(_thirdParty, conversationId, new("intrusion", "text", null), default));
        Assert.Empty((await app.GetMessagesAsync(_thirdParty, conversationId, 1, 50, default)).Items);
        Assert.Equal("preparing", (await app.GetHelpOfferConversationAsync(_thirdParty, _offerId, default)).Status);
    }

    [Fact]
    public async Task Redelivery_does_not_create_a_second_conversation()
    {
        var (repository, handler, _) = CreateSystem();
        var first = await handler.HandleCreatedAsync(CreatedEvent(), default);
        var second = await handler.HandleCreatedAsync(CreatedEvent(), default);

        Assert.Equal(first, second);
        Assert.Single(repository.Conversations);
    }

    [Fact]
    public async Task Acceptance_keeps_the_same_thread_and_messages()
    {
        var (repository, handler, app) = CreateSystem();
        var before = await handler.HandleCreatedAsync(CreatedEvent(), default);
        var message = await app.SendMessageAsync(_helper, before, new("avant acceptation", "text", null), default);

        var after = await handler.HandleAcceptedAsync(new HelpOfferAcceptedEvent
        {
            HelpRequestId = _requestId,
            HelpOfferId = _offerId,
            HelpMatchId = Guid.NewGuid(),
            RequesterUserId = _requester,
            HelperUserId = _helper,
            Title = "Promenade"
        }, default);

        Assert.Equal(before, after);
        Assert.Single(repository.Conversations);
        Assert.Equal(message!.Id, Assert.Single((await app.GetMessagesAsync(_requester, after, 1, 50, default)).Items).Id);
    }

    private (FakeConversationRepository Repository, HelpOfferConversationHandler Handler, PrivateMessagingAppService App) CreateSystem()
    {
        var repository = new FakeConversationRepository();
        return (repository, new HelpOfferConversationHandler(repository), new PrivateMessagingAppService(repository, new FakeOutbox()));
    }

    private HelpOfferCreatedEvent CreatedEvent() => new()
    {
        HelpRequestId = _requestId,
        HelpOfferId = _offerId,
        RequesterUserId = _requester,
        HelperUserId = _helper,
        Title = "Promenade"
    };

    private sealed class FakeOutbox : IOutboxRepository
    {
        public Task AddAsync(Guid messageId, string eventType, string payloadJson, string? aggregateType, Guid? aggregateId, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddAsync(Guid messageId, string eventType, string payloadJson, string? aggregateType, Guid? aggregateId, DateTimeOffset occurredOn, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeConversationRepository : IConversationRepository
    {
        public Dictionary<Guid, Conversation> Conversations { get; } = [];
        public Dictionary<Guid, HashSet<Guid>> Members { get; } = [];
        public List<Message> Messages { get; } = [];

        public Task<Guid> GetOrCreateForHelpOfferAsync(Guid requestId, Guid offerId, Guid requester, Guid helper, string? title, CancellationToken ct)
        {
            var existing = Conversations.Values.SingleOrDefault(x => x.HelpOfferId == offerId);
            if (existing is not null) return Task.FromResult(existing.Id);
            var id = Guid.NewGuid();
            Conversations[id] = new Conversation { Id = id, Type = "dm", Title = title, HelpRequestId = requestId, HelpOfferId = offerId, CreatedByUserId = requester };
            Members[id] = [requester, helper];
            return Task.FromResult(id);
        }

        public Task<Conversation?> GetByHelpOfferForUserAsync(Guid offerId, Guid userId, CancellationToken ct)
        {
            var value = Conversations.Values.SingleOrDefault(x => x.HelpOfferId == offerId && Members[x.Id].Contains(userId));
            return Task.FromResult(value);
        }

        public Task<Conversation?> GetByIdForUserAsync(Guid id, Guid userId, CancellationToken ct) => Task.FromResult(Conversations.TryGetValue(id, out var c) && Members[id].Contains(userId) ? c : null);
        public Task<IReadOnlyCollection<Guid>> GetMemberIdsAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<Guid>>(Members[id].ToArray());
        public Task<IReadOnlyCollection<Message>> GetMessagesAsync(Guid id, Guid userId, int page, int pageSize, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<Message>>(Members.TryGetValue(id, out var m) && m.Contains(userId) ? Messages.Where(x => x.ConversationId == id).ToArray() : []);
        public Task<Message?> AddMessageAsync(Guid id, Guid userId, string type, string? content, string? attachments, CancellationToken ct)
        {
            if (!Members.TryGetValue(id, out var members) || !members.Contains(userId)) return Task.FromResult<Message?>(null);
            var message = new Message { Id = Guid.NewGuid(), ConversationId = id, SenderUserId = userId, MessageType = type, Content = content, CreatedAt = DateTimeOffset.UtcNow };
            Messages.Add(message);
            return Task.FromResult<Message?>(message);
        }

        public Task<Guid> CreateAsync(Guid userId, string type, string? title, IReadOnlyCollection<Guid> memberIds, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<Conversation>> GetMineAsync(Guid userId, int page, int pageSize, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<Conversation>>(Conversations.Values.Where(x => Members[x.Id].Contains(userId)).ToArray());
        public Task<bool> MarkReadAsync(Guid id, Guid userId, Guid? messageId, CancellationToken ct) => Task.FromResult(Members.TryGetValue(id, out var members) && members.Contains(userId));
    }
}
