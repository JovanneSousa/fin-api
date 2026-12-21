using System.ComponentModel.DataAnnotations;
using Fin.Domain.Models;

namespace Fin.Application.DTOs;

public class TagResponse
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? CorId { get; set; }
    public string? ColorHex { get; set; }
}

public record CreateTagRequest
{
    [Required(ErrorMessage = "O nome da tag é obrigatório.")]
    [StringLength(Tag.MaxNameLength, MinimumLength = Tag.MinNameLength)]
    public string Name { get; set; } = string.Empty;

    public string? CorId { get; set; }
}

public record UpdateTagRequest
{
    [Required(ErrorMessage = "O nome da tag é obrigatório.")]
    [StringLength(Tag.MaxNameLength, MinimumLength = Tag.MinNameLength)]
    public string Name { get; set; } = string.Empty;

    public string? CorId { get; set; }
}
