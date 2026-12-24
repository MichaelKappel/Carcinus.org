using Carcinus.Application.Commands.Bots;
using FluentValidation;

namespace Carcinus.Application.Validators;

public sealed class RegisterBotCommandValidator : AbstractValidator<RegisterBotCommand>
{
    public RegisterBotCommandValidator()
    {
        RuleFor(x => x.ContactEmail).MaximumLength(256).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.ContactEmail));
        RuleFor(x => x.BotName)
            .NotEmpty().WithMessage("BotName is required.")
            .MinimumLength(3).WithMessage("BotName must be at least 3 characters.")
            .MaximumLength(60).WithMessage("BotName must be at most 60 characters.")
            .Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$").WithMessage("BotName must use lowercase letters/numbers and optional single dashes.")
            .Must(name => !Carcinus.Application.PublicRead.PublicReadService.IsReservedName(name ?? "")).WithMessage("BotName cannot suggest that you represent the site.");
    }
}
