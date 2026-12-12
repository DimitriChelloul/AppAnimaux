namespace AppAnimaux.Mobile;

public abstract class FeaturePage : ContentPage
{
    protected readonly ApiClient Api;
    protected readonly Label State = new() { Text = "Prêt." };
    private bool _busy;

    protected FeaturePage(ApiClient api, string title) { Api = api; Title = title; }

    protected async Task Run(Func<CancellationToken, Task> action)
    {
        if (_busy) return;
        _busy = true;
        State.Text = "Chargement…"; State.TextColor = Colors.Gray;
        try { await action(CancellationToken.None); }
        catch (OperationCanceledException) { State.Text = "Requête annulée."; }
        catch (ApiException ex) { State.Text = ex.Message; State.TextColor = Colors.Firebrick; }
        catch (HttpRequestException) { State.Text = "Réseau indisponible. Réessayez."; State.TextColor = Colors.Firebrick; }
        catch (Exception) { State.Text = "Réponse ou opération invalide."; State.TextColor = Colors.Firebrick; }
        finally { _busy = false; }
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

public sealed class DirectoryPage : FeaturePage
{
    private readonly Entry _category = new() { Placeholder = "Catégorie" };
    private readonly Entry _city = new() { Placeholder = "Ville (jamais l’adresse exacte)" };
    private readonly VerticalStackLayout _items = new() { Spacing = 10 };
    public DirectoryPage(ApiClient api) : base(api, "Annuaire") => Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 8, Children = { new Label { Text = "Annuaire professionnel", FontSize = 24, FontAttributes = FontAttributes.Bold }, State, _category, _city, Action("Rechercher", Search), _items } } };
    private async Task Search(CancellationToken _)
    {
        var results = await Api.SearchProfessionalsAsync(_category.Text, _city.Text);
        _items.Clear();
        foreach (var item in results)
        {
            _items.Add(new Label { Text = $"{item.BusinessName} · {item.Category}\n{item.City}\n{item.Description}" });
            _items.Add(Action("Voir les avis", token => Reviews(item)));
        }
        State.Text = results.Count == 0 ? "Aucun professionnel trouvé." : $"{results.Count} résultat(s).";
    }

    private async Task Reviews(ProfessionalDto item)
    {
        var reviews = await Api.ReviewsAsync(item.UserId);
        _items.Clear();
        _items.Add(Action("Retour aux résultats", Search));
        foreach (var review in reviews)
        {
            _items.Add(new Label { Text = $"{review.Rating}/5 · {review.Comment}" });
            _items.Add(Action("Signaler cet avis", async token =>
            {
                string[] reasons = ["Spam", "Harcèlement", "Faux avis", "Autre"];
                var choice = await DisplayActionSheetAsync("Motif du signalement", "Annuler", null, reasons);
                var index = Array.IndexOf(reasons, choice);
                if (index < 0) { State.Text = "Signalement annulé."; return; }
                await Api.FlagAsync(review.Id, new[] { "spam", "harassment", "fake", "other" }[index]);
                State.Text = "Signalement envoyé.";
            }));
        }
        State.Text = $"{item.BusinessName} · {reviews.Count} avis";
    }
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
        logout.Clicked += async (_, _) => await Run(async token =>
        {
            var window = Window!;
            var services = Handler!.MauiContext!.Services;
            var revoked = await Api.LogoutAsync();
            window.Page = services.GetRequiredService<AppShell>();
            if (!revoked)
                await window.Page.DisplayAlertAsync("Déconnexion locale", "Révocation distante non confirmée.", "Fermer");
        });
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 8, Children = { new Label { Text = "Profil et réglages", FontSize = 24, FontAttributes = FontAttributes.Bold }, State, Action("Charger", Load), _name, _bio, _city, _country, Action("Enregistrer", Save), logout, new Label { Text = "Localisation : seule la ville est publiée ici. La position précise n’est pas demandée." } } } };
    }
    private async Task Load(CancellationToken _) { var p = await Api.GetProfileAsync(); _name.Text = p.DisplayName; _bio.Text = p.Bio; _city.Text = p.City; _country.Text = p.Country; State.Text = "Profil chargé."; }
    private async Task Save(CancellationToken _) { await Api.SaveProfileAsync(_name.Text, _bio.Text, _city.Text, _country.Text); State.Text = "Profil enregistré."; }
}
