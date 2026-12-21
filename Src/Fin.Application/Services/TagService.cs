using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Models;
using Fin.Domain.Services;
using Fin.Domain.Validations;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class TagService : BaseService, ITagService
{
    private readonly ITagRepository _tagRepository;

    public TagService(
        ITagRepository tagRepository,
        INotificador notificador,
        ILogger<TagService>? logger = null)
        : base(notificador, logger)
    {
        _tagRepository = tagRepository;
    }

    public async Task<IReadOnlyList<TagResponse>> ListAsync(string userId, string? search = null, CancellationToken ct = default)
    {
        var normalized = string.IsNullOrWhiteSpace(search) ? null : TextNormalizer.Normalize(search);
        var tags = await ExecuteAsync(async () => await _tagRepository.GetByUserIdAsync(userId, normalized, ct));
        if (tags is null)
            return Array.Empty<TagResponse>();

        return tags.Select(ToResponse).ToList();
    }

    public async Task<TagResponse?> CreateAsync(CreateTagRequest request, string userId, CancellationToken ct = default)
    {
        var tag = Tag.Create(userId, request.Name, request.CorId);
        if (!ExecutarValidacao(new TagValidation(), tag))
            return null;

        var existing = await ExecuteAsync(async () => await _tagRepository.GetByNormalizedNameAsync(userId, tag.NormalizedName, ct));
        if (existing is not null)
            return RetornaErroProcessamento<TagResponse>("Já existe uma tag com esse nome!");

        if (!await ExecuteAsync(async () => await _tagRepository.AddAsync(tag, ct)))
            return RetornaErroProcessamento<TagResponse>("Falha ao criar tag!");

        var reloaded = await ExecuteAsync(async () => await _tagRepository.GetByIdAsync(tag.Id, userId, asNoTracking: true, ct));
        return ToResponse(reloaded ?? tag);
    }

    public async Task<TagResponse?> UpdateAsync(string id, UpdateTagRequest request, string userId, CancellationToken ct = default)
    {
        var existing = await ExecuteAsync(async () => await _tagRepository.GetByIdAsync(id, userId, asNoTracking: false, ct));
        if (existing is null)
            return RetornaErroProcessamento<TagResponse>("Tag não encontrada!");

        existing.Rename(request.Name, request.CorId);
        if (!ExecutarValidacao(new TagValidation(), existing))
            return null;

        var duplicate = await ExecuteAsync(async () => await _tagRepository.GetByNormalizedNameAsync(userId, existing.NormalizedName, ct));
        if (duplicate is not null && duplicate.Id != existing.Id)
            return RetornaErroProcessamento<TagResponse>("Já existe outra tag com esse nome!");

        if (!await ExecuteAsync(async () => await _tagRepository.UpdateAsync(existing, ct)))
            return RetornaErroProcessamento<TagResponse>("Falha ao atualizar tag!");

        var reloaded = await ExecuteAsync(async () => await _tagRepository.GetByIdAsync(existing.Id, userId, asNoTracking: true, ct));
        return ToResponse(reloaded ?? existing);
    }

    public async Task<bool> DeleteAsync(string id, string userId, CancellationToken ct = default)
    {
        var existing = await ExecuteAsync(async () => await _tagRepository.GetByIdAsync(id, userId, asNoTracking: false, ct));
        if (existing is null)
            return RetornaErroProcessamento<bool>("Tag não encontrada!");

        if (!await ExecuteAsync(async () => await _tagRepository.DeleteAsync(existing, ct)))
            return RetornaErroProcessamento<bool>("Falha ao excluir tag!");

        return true;
    }

    private static TagResponse ToResponse(Tag tag) => new()
    {
        Id = tag.Id,
        Name = tag.Name,
        CorId = tag.CorId,
        ColorHex = tag.Cor?.Url
    };
}
