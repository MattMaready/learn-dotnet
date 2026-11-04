using L05.ModernCSharp;

Console.WriteLine("== Exercise 2: expressions ==");
// (x * 1) + (0 + (2 * 3))
Expr e = new Add(new Mul(new Var("x"), new Num(1)), new Add(new Num(0), new Mul(new Num(2), new Num(3))));
Console.WriteLine($"Original:   {ExprOps.Format(e)}");
Console.WriteLine($"Simplified: {ExprOps.Format(ExprOps.Simplify(e))}");
Console.WriteLine($"Value with x = 4: {ExprOps.Evaluate(e, new Dictionary<string, double> { ["x"] = 4 })}");

Console.WriteLine();
Console.WriteLine("== Exercise 3: command parser ==");
string[][] samples = [["add", "apple", "3"], ["add", "pear", "lots"], ["remove", "apple"], ["list", "--sort", "name"], ["oops"]];
foreach (var sample in samples)
    Console.WriteLine($"{string.Join(' ', sample),-22} => {CommandParser.Parse(sample)}");

Console.WriteLine();
Console.WriteLine("== Exercise 4: extension members ==");
decimal[] prices = [3m, 1m, 4m, 1m, 5m, 9m];
Console.WriteLine($"Median: {prices.Median}, standard deviation: {prices.StandardDeviation():F3}");
