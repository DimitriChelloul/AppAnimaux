namespace AppAnimaux.Mobile;

public sealed class ForumPage : FeaturePage
{
    private readonly Picker _categories = new() { Title = "Catégorie" };
    private readonly Entry _title = new() { Placeholder = "Titre du sujet" };
    private readonly Editor _content = new() { Placeholder = "Votre message", AutoSize = EditorAutoSizeOption.TextChanges };
    private readonly Entry _topicId = new() { Placeholder = "ID du sujet à ouvrir" };
    private readonly VerticalStackLayout _items = new() { Spacing = 10 };
    private List<ForumCategoryDto> _categoryItems = [];

    public ForumPage(ApiClient api) : base(api, "Forum")
    {
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 8, Children =
        {
            new Label { Text = "Forum", FontSize = 28, FontAttributes = FontAttributes.Bold },
            new Label { Text = "Consultez les sujets ou participez avec votre compte.", TextColor = Colors.DimGray }, State,
            Action("Charger catégories et sujets", Load), _categories, _title, _content,
            Action("Créer le sujet", CreateTopic), _topicId, Action("Ouvrir les réponses", OpenTopic),
            Action("Répondre au sujet", Reply), _items
        } } };
    }

    private async Task Load(CancellationToken _)
    {
        _categoryItems = await Api.GetForumCategoriesAsync();
        _categories.ItemsSource = _categoryItems.Select(x => x.Name).ToList();
        var topics = await Api.GetForumTopicsAsync();
        _items.Clear();
        foreach (var topic in topics)
        {
            _items.Add(new Label { Text = topic.Content });
            _items.Add(Action($"{topic.Title} · {topic.RepliesCount} réponse(s)", async token =>
            {
                _topicId.Text = topic.Id.ToString();
                await OpenTopic(token);
            }));
        }
        State.Text = topics.Count == 0 ? "Aucun sujet ouvert." : $"{topics.Count} sujet(s).";
    }

    private async Task CreateTopic(CancellationToken token)
    {
        if (_categories.SelectedIndex < 0 || _categories.SelectedIndex >= _categoryItems.Count) throw new ApiException("Choisissez une catégorie.");
        if (_categoryItems[_categories.SelectedIndex].IsLocked) throw new ApiException("Catégorie verrouillée.");
        if (string.IsNullOrWhiteSpace(_title.Text) || string.IsNullOrWhiteSpace(_content.Text))
            throw new ApiException("Titre et message obligatoires.");
        var topic = await Api.CreateForumTopicAsync(_categoryItems[_categories.SelectedIndex].Id, _title.Text, _content.Text);
        _topicId.Text = topic.Id.ToString();
        _title.Text = _content.Text = string.Empty;
        await OpenTopic(token);
    }

    private Guid TopicId() => Guid.TryParse(_topicId.Text, out var id) ? id : throw new ApiException("ID de sujet invalide.");
    private async Task OpenTopic(CancellationToken _)
    {
        var posts = await Api.GetForumPostsAsync(TopicId());
        _items.Clear();
        foreach (var post in posts) _items.Add(new Label { Text = post.Content });
        State.Text = posts.Count == 0 ? "Aucune réponse." : $"{posts.Count} réponse(s).";
    }
    private async Task Reply(CancellationToken token) { await Api.CreateForumPostAsync(TopicId(), _content.Text); _content.Text = string.Empty; await OpenTopic(token); }
}

public sealed class AssistantPage : FeaturePage
{
    private readonly Editor _question = new() { Placeholder = "Posez votre question", AutoSize = EditorAutoSizeOption.TextChanges };
    private readonly VerticalStackLayout _conversation = new() { Spacing = 10 };
    private Guid? _conversationId;

    public AssistantPage(ApiClient api) : base(api, "Assistant")
    {
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 18, Spacing = 8, Children =
        {
            new Label { Text = "Assistant animaux", FontSize = 28, FontAttributes = FontAttributes.Bold },
            new Label { Text = "L’assistant ne remplace pas un vétérinaire. Les sources sont affichées lorsque l’API les fournit.", TextColor = Colors.DimGray },
            State, _conversation, _question, Action("Envoyer", Ask)
        } } };
    }

    private async Task Ask(CancellationToken _)
    {
        if (string.IsNullOrWhiteSpace(_question.Text)) throw new ApiException("Écrivez une question.");
        var text = _question.Text;
        var answer = await Api.AskChatbotAsync(_conversationId, text);
        _conversation.Add(new Label { Text = $"Vous : {text}", FontAttributes = FontAttributes.Bold });
        _conversationId = answer.ConversationId;
        _conversation.Add(new Label { Text = $"Assistant : {answer.Answer}" });
        foreach (var source in answer.Sources) _conversation.Add(new Label { Text = $"Source : {source.Title}", FontSize = 12, TextColor = Colors.DimGray });
        if (answer.RequiresVeterinaryAttention) _conversation.Add(new Label { Text = "Cette situation peut nécessiter un avis vétérinaire.", TextColor = Colors.Firebrick, FontAttributes = FontAttributes.Bold });
        _question.Text = string.Empty;
        State.Text = "Réponse reçue.";
    }
}
