using L02.Fundamentals;

// Run one exercise: dotnet run -- 1   (1 to 5)
switch (args.FirstOrDefault())
{
    case "1":
        Console.WriteLine(Exercises.TemperatureTable());
        break;
    case "2":
        for (int n = 1; n <= 30; n++) Console.WriteLine(Exercises.FizzBuzz(n));
        break;
    case "3":
        Console.WriteLine("Enter numbers, one per line. Type 'done' to finish.");
        Console.WriteLine(Exercises.ComputeStats(ReadUntilDone()));
        break;
    case "4":
        ValueVsReference.Demo();
        break;
    case "5":
        foreach (var s in new[] { "A man, a plan, a canal: Panama", "Hello" })
            Console.WriteLine($"\"{s}\" palindrome? {Exercises.IsPalindrome(s)}");
        break;
    default:
        Console.WriteLine("Usage: dotnet run -- <exercise 1-5>");
        break;
}

static IEnumerable<string> ReadUntilDone()
{
    while (Console.ReadLine() is { } line && !line.Equals("done", StringComparison.OrdinalIgnoreCase))
        yield return line;
}
