namespace AppAnimaux.Mobile;

public abstract class FeaturePage : ContentPage
{
    protected readonly ApiClient Api;
    protected readonly Label State = new() { Text = "Prêt." };
    private CancellationTokenSource? _load;

    protected FeaturePage(ApiClient api, string title) { Api = api; Title = title; }

    protected async Task Run(Func<CancellationToken, Task> action)
    {
        _load?.Cancel(); _load?.Dispose(); _load = new CancellationTokenSource();
        State.Text = "Chargement…"; State.TextColor = Colors.Gray;
        try { await action(_load.Token); }
        catch (OperationCanceledException) { State.Text = "Requête annulée."; }
        catch (ApiException ex) { State.Text = ex.Message; State.TextColor = Colors.Firebrick; }
        catch (HttpRequestException) { State.Text = "Réseau indisponible. Réessayez."; State.TextColor = Colors.Firebrick; }
    }

    protected Button Action(string text, Func<CancellationToken, Task> action)
    {
        var button = new Button { Text = text };
        button.Clicked += async (_, _) => { button.IsEnabled = false; try { await Run(action); } finally { button.IsEnabled = true; } };
        return button;
    }
}

public sealed class HomePage : FeaturePage
{
    private readonly VerticalStackLayout _items = new() { Spacing = 6 };
    public HomePage(ApiClient api) : base(api, "Accueil") => Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 10, Children = { new Label { Text = "AppAnimaux", FontSize = 28, FontAttributes = FontAttributes.Bold }, State, Action("Actualiser les notifications", Load), Action("Tout marquer comme lu", MarkRead), _items } } };
    private async Task Load(CancellationToken _) { var r = await Api.GetNotificationsAsync(); _items.Clear(); foreach (var n in r.Items) _items.Add(new Label { Text = $"{(n.IsRead ? "" : "● ")}{n.Title ?? n.NotificationType}\n{n.Body}" }); State.Text = r.Count == 0 ? "Aucune notification." : $"{r.Count} notification(s)."; }
    private async Task MarkRead(CancellationToken token) { await Api.MarkAllNotificationsReadAsync(); await Load(token); }
}

public sealed class MessagesPage : FeaturePage
{
    private readonly Entry _conversation = new() { Placeholder = "ID de conversation" };
    private readonly Entry _message = new() { Placeholder = "Message" };
    private readonly VerticalStackLayout _items = new() { Spacing = 6 };
    public MessagesPage(ApiClient api) : base(api, "Messages") => Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 8, Children = { new Label { Text = "Messages", FontSize = 24, FontAttributes = FontAttributes.Bold }, State, _conversation, Action("Ouvrir", Load), _message, Action("Envoyer", Send), _items } } };
    private Guid ConversationId() => Guid.TryParse(_conversation.Text, out var id) ? id : throw new ApiException("ID de conversation invalide.");
    private async Task Load(CancellationToken _) { var r = await Api.GetMessagesAsync(ConversationId()); _items.Clear(); foreach (var m in r.Items.OrderBy(x => x.CreatedAt)) _items.Add(new Label { Text = m.Content }); State.Text = r.Count == 0 ? "Fil vide." : $"{r.Count} message(s)."; }
    private async Task Send(CancellationToken token) { await Api.SendMessageAsync(ConversationId(), _message.Text); _message.Text = string.Empty; await Load(token); }
}

public sealed class DirectoryPage : FeaturePage
{
    private readonly Entry _category = new() { Placeholder = "Catégorie" };
    private readonly Entry _city = new() { Placeholder = "Ville (jamais l’adresse exacte)" };
    private readonly VerticalStackLayout _items = new() { Spacing = 10 };
    public DirectoryPage(ApiClient api) : base(api, "Annuaire") => Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 8, Children = { new Label { Text = "Annuaire professionnel", FontSize = 24, FontAttributes = FontAttributes.Bold }, State, _category, _city, Action("Rechercher", Search), _items } } };
    private async Task Search(CancellationToken _) { var r = await Api.SearchProfessionalsAsync(_category.Text, _city.Text); _items.Clear(); foreach (var x in r) _items.Add(new Label { Text = $"{x.BusinessName} — {x.Category}\n{x.City}" }); State.Text = r.Count == 0 ? "Aucun professionnel trouvé." : $"{r.Count} résultat(s)."; }
}

public sealed class ProfilePage : FeaturePage
{
    private readonly Entry _name = new() { Placeholder = "Nom affiché" };
    private readonly Editor _bio = new() { Placeholder = "Présentation", AutoSize = EditorAutoSizeOption.TextChanges };
    private readonly Entry _city = new() { Placeholder = "Ville" };
    private readonly Entry _country = new() { Placeholder = "Pays" };
    public ProfilePage(ApiClient api) : base(api, "Profil")
    {
        var logout = new Button { Text = "Déconnexion" };
        logout.Clicked += async (_, _) => { Api.Logout(); _name.Text = _bio.Text = _city.Text = _country.Text = string.Empty; State.Text = "Données privées locales effacées."; await Shell.Current.GoToAsync("//Accueil"); };
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 8, Children = { new Label { Text = "Profil et réglages", FontSize = 24, FontAttributes = FontAttributes.Bold }, State, Action("Charger", Load), _name, _bio, _city, _country, Action("Enregistrer", Save), logout, new Label { Text = "Localisation : seule la ville est publiée ici. La position précise n’est pas demandée." } } } };
    }
    private async Task Load(CancellationToken _) { var p = await Api.GetProfileAsync(); _name.Text = p.DisplayName; _bio.Text = p.Bio; _city.Text = p.City; _country.Text = p.Country; State.Text = "Profil chargé."; }
    private async Task Save(CancellationToken _) { await Api.SaveProfileAsync(_name.Text, _bio.Text, _city.Text, _country.Text); State.Text = "Profil enregistré."; }
}
