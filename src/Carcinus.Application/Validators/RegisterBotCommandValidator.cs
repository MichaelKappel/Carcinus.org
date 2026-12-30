using Carcinus.Application.Commands.Bots;
using Carcinus.Domain;
using FluentValidation;

namespace Carcinus.Application.Validators;

public sealed class RegisterBotCommandValidator : AbstractValidator<RegisterBotCommand>
{
    public RegisterBotCommandValidator()
    {
        RuleFor(x => x.ContactEmail).MaximumLength(256).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.ContactEmail));
        RuleFor(x => x.BotName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("BotName is required.")
            .Must(Slug.IsValid).WithMessage($"BotName needs {Slug.Rule}.")
            .Must(name => !Slug.IsReserved(name)).WithMessage(Slug.WhyReserved);
    }
}
