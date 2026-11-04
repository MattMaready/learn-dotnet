using System.Text;

namespace L02.Fundamentals;

public static class Exercises
{
    // Exercise 1: Celsius -> Fahrenheit, right-aligned with interpolation alignment.
    public static string TemperatureTable()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{"Celsius",8} {"Fahrenheit",11}");
        for (int c = -40; c <= 100; c += 20)
        {
            double f = c * 9.0 / 5 + 32;   // 9.0 forces floating-point division
            sb.AppendLine($"{c,8:F1} {f,11:F1}");
        }
        return sb.ToString();
    }

    // Exercise 2: FizzBuzz with a switch expression on a tuple.
    public static string FizzBuzz(int n) => (n % 3, n % 5) switch
    {
        (0, 0) => "FizzBuzz",
        (0, _) => "Fizz",
        (_, 0) => "Buzz",
        _ => n.ToString()
    };

    // Exercise 3: parse safely with TryParse and ignore bad input.
    // Taking IEnumerable<string> instead of reading the console directly makes this testable.
    public static Stats ComputeStats(IEnumerable<string> lines)
    {
        var numbers = new List<int>();
        foreach (var line in lines)
        {
            if (int.TryParse(line, out int value)) numbers.Add(value);
        }

        if (numbers.Count == 0) return new Stats(0, 0, null, null, null);

        long sum = 0;
        int min = int.MaxValue, max = int.MinValue;
        foreach (var n in numbers)
        {
            sum += n;
            if (n < min) min = n;
            if (n > max) max = n;
        }

        decimal average = Math.Round((decimal)sum / numbers.Count, 2);
        return new Stats(numbers.Count, sum, min, max, average);
    }

    // Exercise 5: ignore case, spaces and punctuation.
    public static bool IsPalindrome(string s)
    {
        int left = 0, right = s.Length - 1;
        while (left < right)
        {
            if (!char.IsLetterOrDigit(s[left])) { left++; continue; }
            if (!char.IsLetterOrDigit(s[right])) { right--; continue; }
            if (char.ToLowerInvariant(s[left]) != char.ToLowerInvariant(s[right])) return false;
            left++;
            right--;
        }
        return true;
    }
}

public sealed record Stats(int Count, long Sum, int? Min, int? Max, decimal? Average)
{
    public override string ToString() => Count == 0
        ? "No valid numbers."
        : $"Count: {Count}, Sum: {Sum}, Min: {Min}, Max: {Max}, Average: {Average:F2}";
}
