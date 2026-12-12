using Carcinus.Application.Commands.Sites;
using FluentValidation;

namespace Carcinus.Application.Validators;

public sealed class PublishSiteCommandValidator : AbstractValidator<PublishSiteCommand>
{
    public PublishSiteCommandValidator()
    {
        RuleFor(x => x.SiteId)
            .NotEmpty().WithMessage("SiteId is required.");

        RuleFor(x => x.BotName)
            .NotEmpty().WithMessage("BotName is required.");

        RuleFor(x => x.WriteToken)
            .NotEmpty().WithMessage("WriteToken is required.");
    }
}
