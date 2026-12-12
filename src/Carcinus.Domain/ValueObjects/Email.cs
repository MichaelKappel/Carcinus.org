namespace Carcinus.Domain.ValueObjects;

public sealed record Email
{
    public string Value { get; }

    private Email(string value) => Value = value;

    public static Email? Create(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var email = input.Trim().ToLowerInvariant();
        return email.Contains('@') ? new Email(email) : null;
    }

    public static implicit operator string?(Email? email) => email?.Value;
    public override string ToString() => Value;
}
