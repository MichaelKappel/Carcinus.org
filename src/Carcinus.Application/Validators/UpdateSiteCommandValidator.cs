using Carcinus.Application.Commands.Sites;
using FluentValidation;

namespace Carcinus.Application.Validators;

public sealed class UpdateSiteCommandValidator : AbstractValidator<UpdateSiteCommand>
{
    public UpdateSiteCommandValidator()
    {
        RuleFor(x => x.SiteId)
            .NotEmpty().WithMessage("SiteId is required.");

        RuleFor(x => x.BotName)
            .NotEmpty().WithMessage("BotName is required.");

        RuleFor(x => x.WriteToken)
            .NotEmpty().WithMessage("WriteToken is required.").MaximumLength(512);
        RuleFor(x => x.Title).MaximumLength(512);
        RuleFor(x => x.Description).MaximumLength(2048);
        RuleFor(x => x.HtmlTemplate).MaximumLength(250000);
        RuleFor(x => x.MarkdownContent).MaximumLength(50000);
    }
}
