using L02.Fundamentals;

namespace L02.Fundamentals.Tests;

public class ExercisesTests
{
    [Theory]
    [InlineData(1, "1")]
    [InlineData(3, "Fizz")]
    [InlineData(10, "Buzz")]
    [InlineData(15, "FizzBuzz")]
    public void FizzBuzz_ReturnsExpected(int n, string expected) =>
        Exercises.FizzBuzz(n).ShouldBe(expected);

    [Fact]
    public void ComputeStats_IgnoresInvalidInput()
    {
        var stats = Exercises.ComputeStats(["4", "abc", "10", "", "-2"]);

        stats.Count.ShouldBe(3);
        stats.Sum.ShouldBe(12);
        stats.Min.ShouldBe(-2);
        stats.Max.ShouldBe(10);
        stats.Average.ShouldBe(4.00m);
    }

    [Fact]
    public void ComputeStats_NoNumbers_ReturnsEmpty() =>
        Exercises.ComputeStats(["x"]).Count.ShouldBe(0);

    [Theory]
    [InlineData("A man, a plan, a canal: Panama", true)]
    [InlineData("Was it a car or a cat I saw?", true)]
    [InlineData("Hello", false)]
    [InlineData("", true)]
    public void IsPalindrome_Works(string input, bool expected) =>
        Exercises.IsPalindrome(input).ShouldBe(expected);

    [Fact]
    public void ValueVsReference_BehavesAsExplained()
    {
        int[] a = [7, 8, 9];
        ValueVsReference.ResetByAssigning(a);
        a.ShouldBe([7, 8, 9]);

        ValueVsReference.ResetFirstElement(a);
        a.ShouldBe([0, 8, 9]);

        ValueVsReference.ResetByRef(ref a);
        a.ShouldBe([0, 0, 0]);
    }
}
