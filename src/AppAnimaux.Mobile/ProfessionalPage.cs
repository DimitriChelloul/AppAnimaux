namespace AppAnimaux.Mobile;

internal sealed record Business(string BusinessName, string Category, string? Description,
    string? City, string? Address = null, string? PostalCode = null, double? Latitude = null,
    double? Longitude = null, string? Phone = null, string? Email = null, string? Website = null);
internal sealed record BusinessDetails(Business Professional);
internal sealed record ReviewItem(Guid Id, short Rating, string? Comment);

public sealed partial class ApiClient
{
    internal async Task<Business?> MyBusinessAsync()
    {
        using var response = await AuthSend(HttpMethod.Get, "/professionals/me", null);
        return response.StatusCode == System.Net.HttpStatusCode.NotFound
            ? null : (await Read<BusinessDetails>(response)).Professional;
    }

    internal Task<BusinessDetails> SaveBusinessAsync(Business value) =>
        Send<BusinessDetails>(HttpMethod.Post, "/professionals", value);

    internal Task<List<ReviewItem>> ReviewsAsync(Guid userId) =>
        Send<List<ReviewItem>>(HttpMethod.Get, $"/reviews/reviewees/{userId}?page=1&pageSize=20");

    internal Task FlagAsync(Guid id, string reason) =>
        SendEmpty(HttpMethod.Post, $"/reviews/{id}/flags", new { reason });
}

public sealed class ProfessionalPage : FeaturePage
{
    private readonly Entry _name = new() { Placeholder = "Nom de l’établissement" };
    private readonly Entry _category = new() { Placeholder = "Catégorie" };
    private readonly Entry _city = new() { Placeholder = "Ville" };
    private readonly Editor _description = new() { Placeholder = "Présentation", AutoSize = EditorAutoSizeOption.TextChanges };
    private readonly VerticalStackLayout _form = new() { IsVisible = false, Spacing = 8 };
    private Business? _original;

    public ProfessionalPage(ApiClient api) : base(api, "Espace pro")
    {
        _form.Add(_name);
        _form.Add(_category);
        _form.Add(_city);
        _form.Add(_description);
        _form.Add(Action("Publier dans l’annuaire", Save));
        Content = new ScrollView { Content = new VerticalStackLayout
        {
            Padding = 18, Spacing = 10, Children = { State, Action("Ma fiche professionnelle", Load), _form }
        } };
    }

    private async Task Load(CancellationToken _)
    {
        _form.IsVisible = false;
        _original = await Api.MyBusinessAsync();
        _name.Text = _original?.BusinessName;
        _category.Text = _original?.Category;
        _city.Text = _original?.City;
        _description.Text = _original?.Description;
        _form.IsVisible = true;
        State.Text = _original is null ? "Créer une fiche publique" : "Modifier ma fiche publique";
    }

    private async Task Save(CancellationToken _)
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_category.Text))
            throw new ApiException("Nom et catégorie obligatoires.");
        var updated = (_original ?? new Business("", "", null, null)) with
        {
            BusinessName = _name.Text.Trim(), Category = _category.Text.Trim(),
            City = _city.Text, Description = _description.Text
        };
        _original = (await Api.SaveBusinessAsync(updated)).Professional;
        State.Text = "Fiche publiée.";
    }
}
