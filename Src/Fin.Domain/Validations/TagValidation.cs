using Fin.Domain.Models;
using FluentValidation;

namespace Fin.Domain.Validations;

public class TagValidation : AbstractValidator<Tag>
{
    public TagValidation()
    {
        RuleFor(t => t.Name)
            .NotEmpty().WithMessage("O nome da tag é obrigatório.")
            .Length(Tag.MinNameLength, Tag.MaxNameLength)
            .WithMessage($"O nome da tag deve ter entre {Tag.MinNameLength} e {Tag.MaxNameLength} caracteres.");
    }
}
