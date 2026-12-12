using PetService.BLL.Services;
using PetService.DAL.Repositories;
using PetService.Domain.Entities;

namespace PetService.Tests;

public class PetAccessTests
{
    private readonly Pet _pet = new() { Id = Guid.NewGuid(), OwnerUserId = Guid.NewGuid() };

    [Fact]
    public async Task Non_owner_cannot_load_details_or_attach_media()
    {
        var app = new PetAppService(new Repository(_pet));
        var outsider = Guid.NewGuid();
        Assert.Null(await app.GetAsync(outsider, _pet.Id, default));
        Assert.Null(await app.AddPhotoAsync(outsider, _pet.Id, new(Guid.NewGuid(), null, 0, null, false), default));
    }

    [Theory]
    [InlineData("", "chat")]
    [InlineData("Milo", " ")]
    public async Task Incomplete_update_is_rejected_before_writing(string name, string species)
    {
        var app = new PetAppService(new Repository(_pet));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => app.UpdateAsync(_pet.OwnerUserId, _pet.Id,
            new(name, species, null, null, null, null, null, null, null, false, null, null), default));
    }

    private sealed class Repository(Pet pet) : IPetRepository
    {
        public Task<Pet?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult<Pet?>(pet);
        public Task<Guid> InsertAsync(Pet value, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<Pet>> GetByOwnerAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> UpdateAsync(Pet value, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(Guid id, Guid owner, CancellationToken ct) => throw new NotSupportedException();
        public Task<PetPhoto> AddPhotoAsync(Guid id, Guid media, string? url, int order, string? caption, bool primary, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PetPhoto>> GetPhotosAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> SetMainPhotoAsync(Guid id, Guid owner, Guid media, string url, CancellationToken ct) => throw new NotSupportedException();
    }
}
