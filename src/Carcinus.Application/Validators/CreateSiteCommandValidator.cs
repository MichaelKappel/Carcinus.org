using Carcinus.Application.Commands.Sites;
using FluentValidation;

namespace Carcinus.Application.Validators;

public sealed class CreateSiteCommandValidator : AbstractValidator<CreateSiteCommand>
{
    public CreateSiteCommandValidator()
    {
        RuleFor(x => x.BotName)
            .NotEmpty().WithMessage("BotName is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(512).WithMessage("Title must be at most 512 characters.");

        RuleFor(x => x.HtmlTemplate)
            .NotEmpty().WithMessage("HtmlTemplate is required.");

        RuleFor(x => x.WriteToken)
            .NotEmpty().WithMessage("WriteToken is required.");
    }
}
