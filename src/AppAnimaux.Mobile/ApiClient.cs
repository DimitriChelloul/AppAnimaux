using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace AppAnimaux.Mobile;

public sealed partial class ApiClient
{
    private const string AccessKey = "session-access-token";
    private const string RefreshKey = "session-refresh-token";
#if DEBUG
    // adb reverse tcp:5012 tcp:5012 keeps the local gateway bound to the PC.
    private static readonly Uri GatewayUri = new("http://127.0.0.1:5012");
#else
    // Fail closed until the production HTTPS endpoint is explicitly configured.
    private static readonly Uri GatewayUri = new("https://api.appanimaux.invalid");
#endif
    private readonly HttpClient _http = new() { BaseAddress = GatewayUri, Timeout = TimeSpan.FromSeconds(20) };
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    public async Task<bool> HasSessionAsync() => !string.IsNullOrWhiteSpace(await SecureStorage.Default.GetAsync(RefreshKey));
    public async Task<bool> LogoutAsync()
    {
        await _refreshLock.WaitAsync();
        try
        {
            var refreshToken = await SecureStorage.Default.GetAsync(RefreshKey);
            if (string.IsNullOrWhiteSpace(refreshToken)) return true;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var response = await _http.PostAsJsonAsync("/auth/logout", new { refreshToken }, timeout.Token);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (OperationCanceledException) { return false; }
        finally
        {
            try { ClearSession(); }
            finally { _refreshLock.Release(); }
        }
    }

    private static void ClearSession()
    {
        SecureStorage.Default.Remove(AccessKey);
        SecureStorage.Default.Remove(RefreshKey);
        SecureStorage.Default.Remove("pending-draft-id");
    }
    public async Task LoginAsync(string? email, string? password, bool register) { using var r = await _http.PostAsJsonAsync(register ? "/auth/register" : "/auth/login", new { email, password }); await Save(await Read<AuthResponse>(r)); }
    public Task<PetResponse> CreatePetAsync(string? name, string? species) => Send<PetResponse>(HttpMethod.Post, "/pets", new { name, species, breed=(string?)null, sex=(string?)null, birthdate=(DateTime?)null, weightKg=(decimal?)null, color=(string?)null, microchipId=(string?)null, tattooId=(string?)null, isNeutered=false, allergies=(string?)null, notes=(string?)null });
    public Task<List<PetDto>> GetPetsAsync() => Send<List<PetDto>>(HttpMethod.Get, "/pets/mine");
    public async Task<Guid> CreateDraftAsync(Guid? petId, string? title, string? helpType) { var x = await Send<HelpDetails>(HttpMethod.Post, "/help-requests", new { petId, title, description=(string?)null, helpType, city=(string?)null, postalCode=(string?)null, latitude=(double?)null, longitude=(double?)null, startAt=(DateTimeOffset?)null, endAt=(DateTimeOffset?)null, isPaid=false, budgetAmount=(decimal?)null, currency="EUR" }); return x.HelpRequest.Id; }
    public Task PublishAsync(Guid id) => SendEmpty(HttpMethod.Post, $"/help-requests/{id}/publish");
    public Task<List<HelpRequestDto>> SearchAsync() => Send<List<HelpRequestDto>>(HttpMethod.Get, "/help-requests/search?page=1&pageSize=50");
    public Task<HelpOfferDto> OfferAsync(Guid requestId, string? message) => Send<HelpOfferDto>(HttpMethod.Post, $"/help-requests/{requestId}/proposals", new { message, proposedAmount=(decimal?)null, currency="EUR" });
    public Task<OfferConversationResponse> GetOfferConversationAsync(Guid offerId) => Send<OfferConversationResponse>(HttpMethod.Get, $"/conversations/help-offers/{offerId}");
    public Task SendMessageAsync(Guid id, string? content) => SendEmpty(HttpMethod.Post, $"/conversations/{id}/messages", new { content, messageType="text", attachments=(object?)null });
    public Task<MessagesResponse> GetMessagesAsync(Guid id, int page = 1) => Send<MessagesResponse>(HttpMethod.Get, $"/conversations/{id}/messages?page={page}&pageSize=50");
    public Task AcceptAsync(Guid requestId, Guid offerId) => SendEmpty(HttpMethod.Post, $"/help-requests/{requestId}/proposals/{offerId}/accept");
    public Task CompleteAsync(Guid id) => SendEmpty(HttpMethod.Post, $"/help-requests/{id}/complete");
    public Task<NotificationsResponse> GetNotificationsAsync(bool unreadOnly = false) => Send<NotificationsResponse>(HttpMethod.Get, $"/notifications/mine?unreadOnly={unreadOnly.ToString().ToLowerInvariant()}&page=1&pageSize=20");
    public Task MarkAllNotificationsReadAsync() => SendEmpty(HttpMethod.Post, "/notifications/read-all");
    public Task<List<ProfessionalDto>> SearchProfessionalsAsync(string? category, string? city) => Send<List<ProfessionalDto>>(HttpMethod.Get, $"/professionals/search?category={Uri.EscapeDataString(category ?? string.Empty)}&city={Uri.EscapeDataString(city ?? string.Empty)}&page=1&pageSize=20");
    public Task<UserProfileResponse> GetProfileAsync() => Send<UserProfileResponse>(HttpMethod.Get, "/profiles/me");
    public Task<UserProfileResponse> SaveProfileAsync(string? displayName, string? bio, string? city, string? country) => Send<UserProfileResponse>(HttpMethod.Put, "/profiles/me", new { username=(string?)null, displayName, bio, birthdate=(DateTime?)null, city, country });
    public Task<List<ForumCategoryDto>> GetForumCategoriesAsync() => Send<List<ForumCategoryDto>>(HttpMethod.Get, "/forum/categories");
    public Task<List<ForumTopicDto>> GetForumTopicsAsync(Guid? categoryId = null) => Send<List<ForumTopicDto>>(HttpMethod.Get, $"/forum/topics?categoryId={(categoryId?.ToString() ?? string.Empty)}&page=1&pageSize=20");
    public Task<ForumTopicDto> CreateForumTopicAsync(Guid categoryId, string? title, string? content) => Send<ForumTopicDto>(HttpMethod.Post, "/forum/topics", new { categoryId, title, content, attachmentsJson=(string?)null, tags=Array.Empty<string>() });
    public Task<List<ForumPostDto>> GetForumPostsAsync(Guid topicId) => Send<List<ForumPostDto>>(HttpMethod.Get, $"/forum/topics/{topicId}/posts?page=1&pageSize=50");
    public Task<ForumPostDto> CreateForumPostAsync(Guid topicId, string? content) => Send<ForumPostDto>(HttpMethod.Post, $"/forum/topics/{topicId}/posts", new { content, attachmentsJson=(string?)null });
    public Task<ChatbotAnswerDto> AskChatbotAsync(Guid? conversationId, string? message) => Send<ChatbotAnswerDto>(HttpMethod.Post, "/api/chatbot/ask", new { conversationId, userId=(Guid?)null, message });
    private async Task<T> Send<T>(HttpMethod method, string path, object? body = null) { using var r = await AuthSend(method, path, body); return await Read<T>(r); }
    private async Task SendEmpty(HttpMethod method, string path, object? body = null) { using var r = await AuthSend(method, path, body); if (!r.IsSuccessStatusCode) await Fail(r); }
    private async Task<HttpResponseMessage> AuthSend(HttpMethod method, string path, object? body) { var r = await Once(method, path, body, await SecureStorage.Default.GetAsync(AccessKey)); if (r.StatusCode != HttpStatusCode.Unauthorized) return r; r.Dispose(); if (!await Refresh()) throw new ApiException("Session expirée. Reconnectez-vous."); return await Once(method, path, body, await SecureStorage.Default.GetAsync(AccessKey)); }
    private async Task<HttpResponseMessage> Once(HttpMethod method, string path, object? body, string? token) { using var q = new HttpRequestMessage(method, path); if (!string.IsNullOrWhiteSpace(token)) q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); if (body is not null) q.Content = body is Func<HttpContent> factory ? factory() : JsonContent.Create(body); return await _http.SendAsync(q); }
    private async Task<bool> Refresh() { await _refreshLock.WaitAsync(); try { var token = await SecureStorage.Default.GetAsync(RefreshKey); if (string.IsNullOrWhiteSpace(token)) return false; using var r = await _http.PostAsJsonAsync("/auth/refresh", new { refreshToken=token }); if (!r.IsSuccessStatusCode) { if (r.StatusCode == HttpStatusCode.Unauthorized) ClearSession(); return false; } await Save(await Read<AuthResponse>(r)); return true; } finally { _refreshLock.Release(); } }
    private static async Task Save(AuthResponse x) { await SecureStorage.Default.SetAsync(AccessKey, x.AccessToken); await SecureStorage.Default.SetAsync(RefreshKey, x.RefreshToken); }
    private async Task<T> Read<T>(HttpResponseMessage r) { if (!r.IsSuccessStatusCode) await Fail(r); return await r.Content.ReadFromJsonAsync<T>(_json) ?? throw new ApiException("Réponse vide."); }
    private static Task Fail(HttpResponseMessage response) => throw new ApiException(response.StatusCode switch
    {
        HttpStatusCode.BadRequest => "Vérifiez les champs saisis.",
        HttpStatusCode.Unauthorized => "Connexion requise dans Entraide.",
        HttpStatusCode.Forbidden => "Accès refusé.",
        HttpStatusCode.NotFound => "Élément introuvable.",
        HttpStatusCode.Conflict => "Cette opération est en conflit avec les données existantes.",
        _ => $"Opération impossible (HTTP {(int)response.StatusCode})."
    });
}

public sealed class ApiException(string message) : Exception(message);
public sealed record AuthResponse(Guid UserId, string Email, IReadOnlyCollection<string> Roles, string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

public sealed record PetResponse(PetDto Pet, List<PhotoDto> Photos);
public sealed record HelpRequestDto(Guid Id, Guid RequesterUserId, Guid? PetId, string Title, string HelpType, string Status);
public sealed record HelpOfferDto(Guid Id, Guid HelpRequestId, Guid HelperUserId, string? Message, string Status);
public sealed record HelpDetails(HelpRequestDto HelpRequest, IReadOnlyCollection<HelpOfferDto> Offers);
public sealed record ConversationDto(Guid Id, Guid? HelpRequestId, Guid? HelpOfferId, string? Title);
public sealed record ConversationDetails(ConversationDto Conversation, IReadOnlyCollection<Guid> MemberUserIds);
public sealed record OfferConversationResponse(string Status, ConversationDetails? Conversation);
public sealed record MessageDto(Guid Id, Guid ConversationId, Guid SenderUserId, string? Content, DateTimeOffset CreatedAt);
public sealed record MessagesResponse(IReadOnlyCollection<MessageDto> Items, int Count);
public sealed record NotificationDto(Guid Id, string NotificationType, string? Title, string Body, bool IsRead, DateTimeOffset CreatedAt);
public sealed record NotificationsResponse(IReadOnlyCollection<NotificationDto> Items, int Count);
public sealed record ProfessionalDto(Guid Id, Guid UserId, string BusinessName, string Category, string? Description, string? City, string? Phone, string? Email, string? Website, bool IsVerified);
public sealed record UserProfileResponse(Guid Id, Guid UserId, string? Username, string? DisplayName, string? Bio, string? AvatarUrl, string? BannerUrl, DateTime? Birthdate, string? City, string? Country, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyCollection<object> Media);
public sealed record ForumCategoryDto(Guid Id, string Name, string? Description, string Slug, bool IsLocked, int SortOrder);
public sealed record ForumTopicDto(Guid Id, Guid CategoryId, Guid AuthorUserId, string Title, string? Content, string Status, long ViewsCount, long RepliesCount, DateTimeOffset CreatedAt);
public sealed record ForumPostDto(Guid Id, Guid TopicId, Guid AuthorUserId, string Content, string Status, DateTimeOffset CreatedAt);
public sealed record ChatbotSourceDto(Guid DocumentId, Guid ChunkId, string Title, string? SourceUri, double Similarity);
public sealed record ChatbotAnswerDto(Guid ConversationId, string Answer, IReadOnlyCollection<ChatbotSourceDto> Sources, bool RequiresVeterinaryAttention);
