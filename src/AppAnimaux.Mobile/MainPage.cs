namespace AppAnimaux.Mobile;

public sealed class MainPage : ContentPage
{
    private readonly ApiClient _api;
    private readonly Entry _email = new() { Placeholder = "E-mail", Keyboard = Keyboard.Email };
    private readonly Entry _password = new() { Placeholder = "Mot de passe", IsPassword = true };
    private readonly Entry _petName = new() { Placeholder = "Nom de l'animal" };
    private readonly Entry _petSpecies = new() { Placeholder = "Espèce" };
    private readonly Entry _title = new() { Placeholder = "Titre de la demande" };
    private readonly Entry _type = new() { Placeholder = "Type (promenade, garde...)" };
    private readonly Entry _requestId = new() { Placeholder = "ID demande" };
    private readonly Entry _offerText = new() { Placeholder = "Votre proposition" };
    private readonly Entry _offerId = new() { Placeholder = "ID proposition" };
    private readonly Entry _conversationId = new() { Placeholder = "ID conversation" };
    private readonly Entry _message = new() { Placeholder = "Message" };
    private readonly Label _status = new() { Text = "Connexion requise" };
    private readonly VerticalStackLayout _results = new() { Spacing = 5 };
    private Guid? _petId;

    public MainPage(ApiClient api)
    {
        _api = api;
        Title = "Entraide";
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 8, Children =
        {
            new Label { Text = "Entraide", FontSize = 28, FontAttributes = FontAttributes.Bold },
            new Label { Text = "Connectez-vous, publiez une demande puis échangez dès la proposition.", TextColor = Colors.DimGray }, _status,
            Section("Connexion", _email, _password, Button("Connexion", () => Login(false)), Button("Créer le compte", () => Login(true))),
            Section("Mes animaux", _petName, _petSpecies, Button("Créer", CreatePet), Button("Actualiser", LoadPets)),
            Section("Créer et publier", _title, _type, Button("Créer puis publier", CreatePublish), Button("Réessayer publication", RetryPublish)),
            Section("Trouver et proposer", _requestId, _offerText, Button("Rechercher", Search), Button("Proposer", Offer)),
            Section("Discussion avant acceptation", _offerId, _conversationId, _message, Button("Ouvrir le fil", OpenThread), Button("Envoyer", Send), Button("Actualiser messages", LoadMessages)),
            Section("Finaliser", Button("Accepter", Accept), Button("Clôturer", Complete)), _results
        } } };
    }

    protected override async void OnAppearing() { base.OnAppearing(); if (await _api.HasSessionAsync()) Status("Session restaurée."); }
    private static VerticalStackLayout Section(string title, params View[] children) { var x = new VerticalStackLayout { Spacing = 5, Padding = new Thickness(0, 9) }; x.Add(new Label { Text = title, FontSize = 19, FontAttributes = FontAttributes.Bold }); foreach (var c in children) x.Add(c); return x; }
    private static Button Button(string text, Func<Task> action) { var b = new Button { Text = text }; b.Clicked += async (_, _) => { b.IsEnabled = false; try { await action(); } finally { b.IsEnabled = true; } }; return b; }
    private async Task Run(Func<Task> action) { try { await action(); } catch (ApiException ex) { Status(ex.Message, true); } catch (HttpRequestException) { Status("Réseau indisponible ; réessayez sans recréer.", true); } catch (TaskCanceledException) { Status("Délai réseau dépassé.", true); } catch (Exception ex) { Status($"Erreur locale : {ex.Message}", true); } }
    private Task Login(bool register) => Run(async () => { await _api.LoginAsync(_email.Text, _password.Text, register); Status("Connecté."); });
    private Task CreatePet() => Run(async () => { var x = await _api.CreatePetAsync(_petName.Text, _petSpecies.Text); _petId = x.Pet.Id; Status($"Animal créé : {x.Pet.Name}"); });
    private Task LoadPets() => Run(async () => { var x = await _api.GetPetsAsync(); _petId = x.FirstOrDefault()?.Pet.Id; Show(x.Select(p => $"{p.Pet.Name} — {p.Pet.Species} — {p.Pet.Id}")); });
    private Task CreatePublish() => Run(async () => { var id = await _api.CreateDraftAsync(_petId, _title.Text, _type.Text); _requestId.Text = id.ToString(); await SecureStorage.Default.SetAsync("pending-draft-id", id.ToString()); await _api.PublishAsync(id); SecureStorage.Default.Remove("pending-draft-id"); Status("Demande publiée."); });
    private Task RetryPublish() => Run(async () => { var raw = await SecureStorage.Default.GetAsync("pending-draft-id"); if (!Guid.TryParse(raw, out var id)) throw new ApiException("Aucun brouillon en attente."); await _api.PublishAsync(id); SecureStorage.Default.Remove("pending-draft-id"); _requestId.Text = id.ToString(); Status("Brouillon publié sans doublon."); });
    private Task Search() => Run(async () => Show((await _api.SearchAsync()).Select(x => $"{x.Title} — {x.HelpType} — {x.Id}")));
    private Task Offer() => Run(async () => { var x = await _api.OfferAsync(ParseId(_requestId.Text, "demande"), _offerText.Text); _offerId.Text = x.Id.ToString(); Status("Proposition envoyée ; fil en préparation."); });
    private Task OpenThread() => Run(async () => { var x = await _api.GetOfferConversationAsync(ParseId(_offerId.Text, "proposition")); if (x.Status != "ready" || x.Conversation is null) { Status("Fil en cours de préparation. Réessayez bientôt."); return; } _conversationId.Text = x.Conversation.Conversation.Id.ToString(); Status("Fil prêt : écrivez avant acceptation."); });
    private Task Send() => Run(async () => { await _api.SendMessageAsync(ParseId(_conversationId.Text, "conversation"), _message.Text); _message.Text = ""; await LoadMessagesCore(); });
    private Task LoadMessages() => Run(LoadMessagesCore);
    private async Task LoadMessagesCore() => Show((await _api.GetMessagesAsync(ParseId(_conversationId.Text, "conversation"))).Items.OrderBy(x => x.CreatedAt).Select(x => $"{x.SenderUserId}: {x.Content}"));
    private Task Accept() => Run(async () => { await _api.AcceptAsync(ParseId(_requestId.Text, "demande"), ParseId(_offerId.Text, "proposition")); Status("Proposition acceptée ; fil conservé."); });
    private Task Complete() => Run(async () => { await _api.CompleteAsync(ParseId(_requestId.Text, "demande")); Status("Demande clôturée."); });
    private static Guid ParseId(string? value, string label) => Guid.TryParse(value, out var x) ? x : throw new ApiException($"ID {label} invalide.");
    private void Status(string text, bool error = false) { _status.Text = text; _status.TextColor = error ? Colors.Firebrick : Colors.DarkGreen; }
    private void Show(IEnumerable<string> lines) { _results.Clear(); foreach (var line in lines) _results.Add(new Label { Text = line }); }
}
