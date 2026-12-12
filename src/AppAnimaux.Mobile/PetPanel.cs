namespace AppAnimaux.Mobile;

public sealed record PetDto(Guid Id, string Name, string Species, string? Breed, string? Sex,
    DateTime? Birthdate, decimal? WeightKg, string? Color, string? MicrochipId, string? TattooId,
    bool IsNeutered, string? Allergies, string? Notes);
public sealed record PhotoDto(Guid MediaId);
public sealed record UploadDto(Guid Id);

public sealed partial class ApiClient
{
    internal Task<PetResponse> PetAsync(Guid id) => Send<PetResponse>(HttpMethod.Get, $"/pets/{id}");
    internal Task DeletePetAsync(Guid id) => SendEmpty(HttpMethod.Delete, $"/pets/{id}");
    internal Task<PetResponse> UpdatePetAsync(PetDto pet) =>
        Send<PetResponse>(HttpMethod.Put, $"/pets/{pet.Id}", pet);

    internal async Task<byte[]> PhotoAsync(Guid id)
    {
        using var response = await AuthSend(HttpMethod.Get, $"/media/{id}/content", null);
        if (!response.IsSuccessStatusCode) await Fail(response);
        return await response.Content.ReadAsByteArrayAsync();
    }

    internal async Task AddPhotoAsync(Guid id, FileResult file)
    {
        var mime = file.ContentType switch
        {
            "image/jpeg" => "jpeg",
            "image/png" => "png",
            "image/webp" => "webp",
            _ => throw new ApiException("Choisissez une image JPEG, PNG ou WebP.")
        };
        await using var stream = await file.OpenReadAsync();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = await stream.ReadAsync(chunk)) > 0)
        {
            if (buffer.Length + n > 5 * 1024 * 1024) throw new ApiException("Image limitée à 5 Mo.");
            buffer.Write(chunk, 0, n);
        }
        if (buffer.Length == 0) throw new ApiException("Fichier vide.");
        var bytes = buffer.ToArray();
        HttpContent Form()
        {
            var image = new ByteArrayContent(bytes);
            image.Headers.ContentType = new("image/" + mime);
            return new MultipartFormDataContent
            {
                { image, "file", "photo." + mime },
                { new StringContent("false"), "isPublic" }
            };
        }
        var media = await Send<UploadDto>(HttpMethod.Post, "/media/images", (Func<HttpContent>)Form);
        await SendEmpty(HttpMethod.Post, $"/pets/{id}/photos",
            new { mediaId = media.Id, displayOrder = 0, isPrimary = false });
    }
}

internal sealed class PetPanel : VerticalStackLayout
{
    private readonly ApiClient _api;
    private readonly Entry _name = new() { Placeholder = "Nom de l’animal" };
    private readonly Entry _species = new() { Placeholder = "Espèce" };
    private readonly Label _state = new();
    private readonly VerticalStackLayout _list = new();
    private readonly VerticalStackLayout _photos = new();
    private PetDto? _selected;
    internal Guid? SelectedId => _selected?.Id;

    internal PetPanel(ApiClient api)
    {
        _api = api;
        Spacing = 6;
        Children.Add(new Label { Text = "Mes animaux", FontSize = 19, FontAttributes = FontAttributes.Bold });
        Children.Add(_state);
        Children.Add(CommandButton("Lister mes animaux", Refresh));
        Children.Add(_list);
        Children.Add(_name);
        Children.Add(_species);
        Children.Add(CommandButton("Créer un animal", () => Save(true)));
        Children.Add(CommandButton("Modifier l’animal sélectionné", () => Save(false)));
        Children.Add(CommandButton("Ajouter une photo privée", AddPhoto));
        Children.Add(CommandButton("Supprimer l’animal sélectionné", Delete));
        Children.Add(_photos);
    }

    private Button CommandButton(string title, Func<Task> action)
    {
        var button = new Button { Text = title };
        button.Clicked += async (_, _) =>
        {
            IsEnabled = false;
            _state.Text = "Chargement…";
            try { await action(); }
            catch (ApiException ex) { _state.Text = ex.Message; }
            catch (Exception) { _state.Text = "Opération interrompue. Actualisez la liste."; }
            finally { IsEnabled = true; }
        };
        return button;
    }

    private PetDto Current => _selected ?? throw new ApiException("Sélectionnez un animal dans la liste.");

    private async Task Refresh()
    {
        var pets = await _api.GetPetsAsync();
        _list.Clear();
        Select(null);
        foreach (var pet in pets)
            _list.Add(CommandButton($"{pet.Name} · {pet.Species}", async () => Select(await _api.PetAsync(pet.Id))));
        _state.Text = pets.Count == 0 ? "Aucun animal enregistré." : "Choisissez un animal pour la demande.";
    }

    private void Select(PetResponse? response)
    {
        _photos.Clear();
        _selected = response?.Pet;
        _name.Text = _selected?.Name;
        _species.Text = _selected?.Species;
        if (response is null) return;
        _state.Text = $"Sélection pour la demande · {Current.Name} · {response.Photos.Count} photo(s)";
        foreach (var photo in response.Photos)
        {
            var image = new Image { HeightRequest = 180, IsVisible = false };
            _photos.Add(CommandButton("Afficher la photo", async () =>
            {
                var bytes = await _api.PhotoAsync(photo.MediaId);
                image.Source = ImageSource.FromStream(() => new MemoryStream(bytes));
                image.IsVisible = true;
                _state.Text = "Photo chargée.";
            }));
            _photos.Add(image);
        }
    }

    private async Task Save(bool create)
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_species.Text))
            throw new ApiException("Nom et espèce obligatoires.");
        var result = create ? await _api.CreatePetAsync(_name.Text.Trim(), _species.Text.Trim())
            : await _api.UpdatePetAsync(Current with { Name = _name.Text.Trim(), Species = _species.Text.Trim() });
        _list.Clear();
        Select(result);
    }

    private async Task AddPhoto()
    {
        var id = Current.Id;
        var file = await FilePicker.Default.PickAsync(new PickOptions { FileTypes = FilePickerFileType.Images });
        if (file is null) { _state.Text = "Ajout annulé."; return; }
        await _api.AddPhotoAsync(id, file);
        Select(await _api.PetAsync(id));
    }

    private async Task Delete()
    {
        var pet = Current;
        if (!await Shell.Current.DisplayAlertAsync("Supprimer cet animal ?", pet.Name, "Supprimer", "Annuler"))
        {
            _state.Text = "Suppression annulée.";
            return;
        }
        await _api.DeletePetAsync(pet.Id);
        Select(null);
        _list.Clear();
        _state.Text = "Animal supprimé.";
    }
}
