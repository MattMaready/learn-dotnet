namespace L06.Functional;

// Exercise 1: a validator built from a list of rule functions.
public sealed class Validator<T>
{
    private readonly List<Func<T, Error?>> _rules = [];

    // Fluent: returns this so rules can be chained.
    public Validator<T> Rule(Func<T, bool> isValid, string code, string message)
    {
        _rules.Add(x => isValid(x) ? null : new Error(code, message));
        return this;
    }

    public IReadOnlyList<Error> Validate(T value) =>
        _rules.Select(rule => rule(value)).OfType<Error>().ToList();
}

public sealed record CustomerRegistration(string Name, string Email, int Age, string Password);

public static class CustomerRegistrationRules
{
    public static readonly Validator<CustomerRegistration> Validator = new Validator<CustomerRegistration>()
        .Rule(c => !string.IsNullOrWhiteSpace(c.Name), "name.required", "Name is required")
        .Rule(c => c.Email.Contains('@'), "email.invalid", "Email must contain '@'")
        .Rule(c => c.Age >= 18, "age.too_young", "You must be at least 18")
        .Rule(c => c.Password.Length >= 12, "password.too_short", "Password must be at least 12 characters");
}
