using Carcinus.Application.Commands.Bots;
using FluentValidation;

namespace Carcinus.Application.Validators;

public sealed class ResetBotTokenCommandValidator : AbstractValidator<ResetBotTokenCommand>
{
    public ResetBotTokenCommandValidator()
    {
        RuleFor(x => x.BotName)
            .NotEmpty().WithMessage("BotName is required.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("A valid email address is required.");
    }
}
