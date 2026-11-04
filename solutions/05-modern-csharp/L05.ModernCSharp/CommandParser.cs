namespace L05.ModernCSharp;

// Exercise 3: parse CLI arguments with list patterns.
public abstract record Command;
public sealed record AddItem(string Name, int Quantity) : Command;
public sealed record RemoveItem(string Name) : Command;
public sealed record ListItems(string? SortBy) : Command;
public sealed record Usage(string Message) : Command;

public static class CommandParser
{
    public static Command Parse(string[] args) => args switch
    {
        ["add", var name, var qty] when int.TryParse(qty, out var q) && q > 0 => new AddItem(name, q),
        ["add", _, var qty] => new Usage($"Quantity must be a positive whole number, got '{qty}'."),
        ["remove", var name] => new RemoveItem(name),
        ["list"] => new ListItems(null),
        ["list", "--sort", var field] => new ListItems(field),
        _ => new Usage("Usage: add <name> <qty> | remove <name> | list [--sort <field>]")
    };
}
