namespace AppAnimaux.Mobile;

public sealed record InboxItem(Guid Id, string? Title, bool HasUnread, DateTimeOffset? LastMessageAt);
public sealed record Inbox(List<InboxItem> Items);

public sealed partial class ApiClient
{
    internal Task<Inbox> InboxAsync(int page) =>
        Send<Inbox>(HttpMethod.Get, $"/conversations/mine?page={page}&pageSize=20");

    internal Task ReadAsync(Guid id, Guid messageId) =>
        SendEmpty(HttpMethod.Post, $"/conversations/{id}/read", new { messageId });
}

public sealed class MessagesPage : FeaturePage
{
    private readonly VerticalStackLayout _items = new() { Spacing = 8 };
    private readonly Entry _message = new() { Placeholder = "Votre message" };
    private readonly VerticalStackLayout _compose = new() { IsVisible = false };
    private Guid? _thread;
    private int _inboxPage = 1;

    public MessagesPage(ApiClient api) : base(api, "Messages")
    {
        _compose.Add(_message);
        _compose.Add(Action("Envoyer", Send));
        Content = new ScrollView { Content = new VerticalStackLayout
        {
            Padding = 18, Spacing = 10, Children =
            {
                Action("Boîte de réception", _ => ListThreads(1)), State, _items, _compose
            }
        } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Run(_ => ListThreads(1));
    }

    private async Task ListThreads(int page)
    {
        var result = await Api.InboxAsync(page);
        _inboxPage = page;
        _compose.IsVisible = false;
        _thread = null;
        _message.Text = string.Empty;
        _items.Clear();
        State.Text = result.Items.Count == 0 ? "Aucune conversation sur cette page." : $"Conversations · page {page}";
        foreach (var item in result.Items)
        {
            var title = string.IsNullOrWhiteSpace(item.Title) ? $"Discussion {item.Id.ToString()[..6]}" : item.Title;
            _items.Add(Action($"{(item.HasUnread ? "● Non lu · " : "")}{title} {item.LastMessageAt?.ToLocalTime():g}",
                _ => Open(item.Id, 1)));
        }
        if (page > 1) _items.Add(Action("Page précédente", _ => ListThreads(page - 1)));
        if (result.Items.Count == 20) _items.Add(Action("Page suivante", _ => ListThreads(page + 1)));
    }

    private async Task Open(Guid id, int page)
    {
        var result = await Api.GetMessagesAsync(id, page);
        _thread = id;
        _items.Clear();
        _items.Add(Action("Retour aux conversations", _ => ListThreads(_inboxPage)));
        if (result.Items.Count == 50) _items.Add(Action("Plus anciens", _ => Open(id, page + 1)));
        foreach (var m in result.Items.OrderBy(m => m.CreatedAt))
            _items.Add(new Label { Text = $"{m.SenderUserId.ToString()[..6]} · {m.CreatedAt.ToLocalTime():g}\n{m.Content ?? "Pièce jointe"}" });
        if (page > 1) _items.Add(Action("Plus récents", _ => Open(id, page - 1)));
        _compose.IsVisible = true;
        State.Text = result.Items.Count == 0 ? "Aucun message sur cette page." : $"Messages · page {page}";
        if (page == 1 && result.Items.FirstOrDefault() is { } latest)
            await Api.ReadAsync(id, latest.Id);
    }

    private async Task Send(CancellationToken _)
    {
        if (_thread is not Guid id || string.IsNullOrWhiteSpace(_message.Text))
            throw new ApiException("Écrivez un message.");
        await Api.SendMessageAsync(id, _message.Text.Trim());
        _message.Text = string.Empty;
        await Open(id, 1);
    }
}
