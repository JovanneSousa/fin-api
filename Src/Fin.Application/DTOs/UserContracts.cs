namespace Fin.Application.DTOs;

public record UserProfileResponse
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;

    public static UserProfileResponse? FromLegacy(UsuarioDTO? dto)
    {
        if (dto is null)
            return null;

        return new UserProfileResponse
        {
            Id = dto.Id,
            Name = dto.Nome,
            Email = dto.Email
        };
    }
}
