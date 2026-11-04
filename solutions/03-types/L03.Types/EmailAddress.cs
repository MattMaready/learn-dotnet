using System.Net.Mail;

namespace L03.Types.ValueObjects;

// Exercise 3: a value object. The constructor is private, so the only way
// to get an EmailAddress is through Create, which validates.
public readonly record struct EmailAddress
{
    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    public static EmailAddress? Create(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var trimmed = input.Trim();
        return MailAddress.TryCreate(trimmed, out var parsed) && parsed.Address == trimmed
            ? new EmailAddress(trimmed.ToLowerInvariant())
            : null;
    }

    public override string ToString() => Value;
}
