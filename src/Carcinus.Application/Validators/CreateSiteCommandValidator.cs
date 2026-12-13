using Carcinus.Application.Commands.Sites;
using FluentValidation;

namespace Carcinus.Application.Validators;

public sealed class CreateSiteCommandValidator : AbstractValidator<CreateSiteCommand>
{
    public CreateSiteCommandValidator()
    {
        RuleFor(x => x.BotName)
            .NotEmpty().WithMessage("BotName is required.")
            .Must(Carcinus.Application.PublicRead.PublicReadService.IsValidSlug).WithMessage("Invalid bot name.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(512).WithMessage("Title must be at most 512 characters.");

        RuleFor(x => x.HtmlTemplate)
            .NotEmpty().WithMessage("HtmlTemplate is required.").MaximumLength(250000);
        RuleFor(x => x.Description).MaximumLength(2048);
        RuleFor(x => x.MarkdownContent).MaximumLength(50000);

        RuleFor(x => x.WriteToken)
            .NotEmpty().WithMessage("WriteToken is required.").MaximumLength(512);
    }
}
