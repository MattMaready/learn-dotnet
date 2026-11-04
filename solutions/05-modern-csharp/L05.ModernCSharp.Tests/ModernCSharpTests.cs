using L05.ModernCSharp;

namespace L05.ModernCSharp.Tests;

public class ExpressionTests
{
    private static readonly Dictionary<string, double> X4 = new() { ["x"] = 4 };

    [Fact]
    public void Evaluate_Works() =>
        ExprOps.Evaluate(new Add(new Var("x"), new Neg(new Num(1))), X4).ShouldBe(3);

    [Fact]
    public void Evaluate_UnknownVariable_Throws() =>
        Should.Throw<KeyNotFoundException>(() => ExprOps.Evaluate(new Var("y"), X4));

    [Fact]
    public void Simplify_RemovesIdentities() =>
        ExprOps.Simplify(new Mul(new Var("x"), new Num(1))).ShouldBe(new Var("x"));

    [Fact]
    public void Simplify_FoldsConstantsAndZero() =>
        ExprOps.Simplify(new Add(new Num(0), new Mul(new Num(2), new Num(3)))).ShouldBe(new Num(6));

    [Fact]
    public void Simplify_MultiplyByZero() =>
        ExprOps.Simplify(new Mul(new Var("x"), new Num(0))).ShouldBe(new Num(0));

    [Fact]
    public void Simplify_DoubleNegation() =>
        ExprOps.Simplify(new Neg(new Neg(new Var("x")))).ShouldBe(new Var("x"));
}

public class CommandParserTests
{
    [Fact]
    public void Add() => CommandParser.Parse(["add", "apple", "3"]).ShouldBe(new AddItem("apple", 3));

    [Fact]
    public void Add_BadQuantity_IsUsage() => CommandParser.Parse(["add", "apple", "x"]).ShouldBeOfType<Usage>();

    [Fact]
    public void ListSorted() => CommandParser.Parse(["list", "--sort", "name"]).ShouldBe(new ListItems("name"));

    [Fact]
    public void Unknown_IsUsage() => CommandParser.Parse([]).ShouldBeOfType<Usage>();
}

public class StatisticsTests
{
    [Fact]
    public void Median_OddAndEven()
    {
        new[] { 3m, 1m, 2m }.Median.ShouldBe(2m);
        new[] { 4m, 1m, 3m, 2m }.Median.ShouldBe(2.5m);
    }

    [Fact]
    public void StandardDeviation_Population() =>
        new[] { 2m, 4m, 4m, 4m, 5m, 5m, 7m, 9m }.StandardDeviation().ShouldBe(2.0, tolerance: 1e-9);
}
