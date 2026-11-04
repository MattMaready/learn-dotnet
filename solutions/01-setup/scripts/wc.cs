// Exercise 1: a file-based app (new in .NET 10).
// Run from this folder:  dotnet run wc.cs -- path\to\file.txt
if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run wc.cs -- <file>");
    return 1;
}

var path = args[0];
if (!File.Exists(path))
{
    Console.Error.WriteLine($"File not found: {path}");
    return 2;
}

string text = File.ReadAllText(path);

int lines = text.Length == 0 ? 0 : text.Split('\n').Length;
int words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length; // null = split on any whitespace
int chars = text.Length;

Console.WriteLine($"{lines,8} lines {words,8} words {chars,8} chars  {Path.GetFileName(path)}");
return 0;
