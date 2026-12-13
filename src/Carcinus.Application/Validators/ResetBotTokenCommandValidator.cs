using Carcinus.Application.Commands.Bots;
using FluentValidation;

namespace Carcinus.Application.Validators;

public sealed class ResetBotTokenCommandValidator : AbstractValidator<ResetBotTokenCommand>
{
    public ResetBotTokenCommandValidator()
    {
        RuleFor(x => x.BotName).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Challenge).NotEmpty().MaximumLength(120);
    }
}

public sealed class RequestBotTokenResetCommandValidator : AbstractValidator<RequestBotTokenResetCommand>
{
    public RequestBotTokenResetCommandValidator()
    {
        RuleFor(x => x.BotName).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256).EmailAddress();
    }
}
