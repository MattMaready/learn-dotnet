# Lesson 01: Setup, Tooling, and Your First Programs

**Goal:** Install the tools, understand what the pieces of .NET are, and get fluent at creating, running, and debugging programs in Visual Studio and from the command line.

**Time:** about 2 hours

---

## 1. The big picture: what is ".NET"?

.NET is three things working together:

| Piece | What it is | Rough equivalent elsewhere |
|---|---|---|
| **Runtime (CLR)** | Runs compiled code. Manages memory (garbage collection), loads code, JIT-compiles it to machine code. | JVM, V8, CPython interpreter |
| **Base Class Library (BCL)** | The standard library: collections, I/O, networking, JSON, threading, crypto, etc. | Java's `java.*`, Python's stdlib |
| **SDK** | Compilers (C#, F#, VB), the `dotnet` CLI, MSBuild, templates, NuGet client. | JDK + Maven/Gradle, Node + npm |

C# source code compiles to **IL** (Intermediate Language) stored in a `.dll` file called an **assembly**. At runtime, the **JIT** compiler turns IL into native machine code. You can also compile ahead of time to a native executable with **Native AOT** (Lesson 09).

```
  .cs files ──(Roslyn C# compiler)──> .dll (IL + metadata) ──(CLR JIT at runtime)──> machine code
```

**Release cadence:** a new major version every November. Even numbers (8, 10, 12) are **LTS** (3 years of support). Odd numbers (9, 11) are **STS** (2 years). Enterprises usually standardize on LTS.

> **Coming from Java:** CLR ≈ JVM, IL ≈ bytecode, assembly (`.dll`) ≈ `.jar`, NuGet ≈ Maven Central, MSBuild/`.csproj` ≈ Maven/Gradle. C# and Java look similar, but C# has value types (`struct`), real generics (no type erasure), properties, LINQ, `async`/`await`, and much richer pattern matching.
>
> **Coming from Python/JS:** C# is statically typed and compiled, but modern C# reads surprisingly lightly: type inference (`var`), top-level statements, lambdas, and records remove most of the ceremony you might expect.

---

## 2. Install the tools

1. **Visual Studio 2026** (Community edition is free): https://visualstudio.microsoft.com/
   In the installer, select these workloads:
   - **ASP.NET and web development** (includes the .NET 10 SDK)
   - **.NET desktop development** (optional but handy)
   - **Azure development** and **.NET Aspire** components (optional, used in Lesson 25)
2. **Verify the SDK** from a terminal (PowerShell or Windows Terminal):
   ```powershell
   dotnet --info
   dotnet --list-sdks
   ```
   You should see a `10.0.x` SDK.
3. **Docker Desktop** (you'll need it later): https://www.docker.com/products/docker-desktop/
4. **Git**, if you don't already have it.

### Recommended Visual Studio settings

- **Tools > Options > Text Editor > C# > Advanced**: turn on *"Show inline parameter name hints"* and *"Display inline type hints"* while learning. They show you what `var` really is.
- **Tools > Options > Text Editor > Code Cleanup**: set up a profile and enable *"Run Code Cleanup profile on Save"*.
- Learn these shortcuts now. You'll use them hundreds of times a day:

| Shortcut | Action |
|---|---|
| `Ctrl+.` | Quick Actions (fix errors, refactor, add `using`) |
| `F12` / `Alt+F12` | Go to Definition / Peek Definition |
| `Shift+F12` | Find All References |
| `Ctrl+T` | Go to anything (files, types, members) |
| `Ctrl+R, Ctrl+R` | Rename symbol |
| `F5` / `Ctrl+F5` | Run with / without debugger |
| `F9` | Toggle breakpoint |
| `F10` / `F11` | Step over / step into |
| `Ctrl+K, Ctrl+D` | Format document |
| `Ctrl+Q` | Search Visual Studio features |

---

## 3. Your first program (three ways)

### 3a. File-based app (new in .NET 10)

The fastest way to try C#. No project file needed.

Create `hello.cs`:

```csharp
Console.WriteLine("Hello, .NET!");
Console.WriteLine($"Running on .NET {Environment.Version} on {Environment.OSVersion}");
```

Run it:

```powershell
dotnet run hello.cs
```

File-based apps can even reference NuGet packages with directives at the top of the file:

```csharp
#:package Humanizer@2.14.1

using Humanizer;

Console.WriteLine(TimeSpan.FromMinutes(90).Humanize()); // "1 hour, 30 minutes"
```

Great for scripts and experiments. When the script grows, convert it to a real project with `dotnet project convert hello.cs`.

### 3b. The CLI with a project

```powershell
mkdir HelloApp; cd HelloApp
dotnet new console
dotnet run
```

This creates two files:

- `HelloApp.csproj`, the project file (MSBuild XML):
  ```xml
  <Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
      <OutputType>Exe</OutputType>
      <TargetFramework>net10.0</TargetFramework>
      <ImplicitUsings>enable</ImplicitUsings>
      <Nullable>enable</Nullable>
    </PropertyGroup>
  </Project>
  ```
- `Program.cs`, which contains a single line: `Console.WriteLine("Hello, World!");`

Two settings to notice:
- **`ImplicitUsings`** automatically imports common namespaces (`System`, `System.IO`, `System.Linq`, `System.Collections.Generic`, `System.Threading.Tasks`, ...).
- **`Nullable`** turns on nullable reference type checking (Lesson 05). Always keep it on.

### 3c. Visual Studio

1. **File > New > Project**, choose **Console App** (the C# one, not ".NET Framework").
2. Name it `HelloVs`. Choose **.NET 10.0 (Long Term Support)**.
3. Leave **"Do not use top-level statements"** unchecked.
4. Press `F5`.

Visual Studio creates a **solution** (`.slnx`) that contains your **project** (`.csproj`). A solution is a container for multiple projects; a real app usually has several (web API, class libraries, test projects). .NET 10 uses the new XML-based `.slnx` format by default instead of the older `.sln`.

---

## 4. Top-level statements vs. `Main`

The one-line `Program.cs` uses **top-level statements**. The compiler generates the `Main` method for you. This is the full equivalent:

```csharp
namespace HelloApp;

internal class Program
{
    private static int Main(string[] args)
    {
        Console.WriteLine("Hello, World!");
        return 0; // process exit code
    }
}
```

With top-level statements you still get `args`, and you can still `return` an exit code or use `await`:

```csharp
if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: HelloApp <name>");
    return 1;
}

await Task.Delay(100);
Console.WriteLine($"Hello, {args[0]}!");
return 0;
```

Pass arguments: `dotnet run -- Alice`. In Visual Studio: **Project > Properties > Debug > Open debug launch profiles UI**, set *Command line arguments*.

Only **one** file per project can have top-level statements.

---

## 5. The `dotnet` CLI cheat sheet

```powershell
dotnet new list                     # list templates
dotnet new console -n MyApp         # new console app in folder MyApp
dotnet new classlib -n MyLib        # new class library
dotnet new xunit -n MyApp.Tests     # new test project
dotnet new webapi -n MyApi          # new ASP.NET Core Web API
dotnet new sln -n MySolution        # new solution (.slnx)
dotnet sln add MyApp/MyApp.csproj   # add project to solution
dotnet add MyApp reference MyLib    # project reference
dotnet add package Serilog          # add NuGet package
dotnet build                        # compile
dotnet run                          # build + run
dotnet watch                        # run with hot reload on file changes
dotnet test                         # run tests
dotnet publish -c Release           # produce deployable output
dotnet format                       # apply code style rules
dotnet tool install -g <tool>       # install a global CLI tool
```

Everything Visual Studio does, the CLI can do. CI/CD pipelines use the CLI, so learn both.

---

## 6. Debugging in Visual Studio

Debugging well is the single highest-leverage skill in a new ecosystem. Practice on this program:

```csharp
var numbers = new List<int> { 5, 3, 8, 1, 9, 2 };
var total = 0;

foreach (var n in numbers)
{
    total += Square(n);
}

Console.WriteLine($"Sum of squares: {total}");

static int Square(int x)
{
    var result = x * x;
    return result;
}
```

Try each of these:

1. **Breakpoint**: click in the left margin on `total += Square(n);` (or press `F9`). Press `F5`.
2. **Step into** (`F11`) `Square`, then **step out** (`Shift+F11`).
3. **Hover** over `numbers` to inspect it. Pin the tooltip.
4. **Locals / Autos / Watch windows**: Debug > Windows. Add `total * 2` to Watch.
5. **Conditional breakpoint**: right-click the breakpoint > Conditions > `n == 8`.
6. **Tracepoint**: right-click > Actions > log `n={n}, total={total}` without stopping. This beats `Console.WriteLine` debugging.
7. **Immediate Window** (`Ctrl+Alt+I`): evaluate `Square(12)` while paused.
8. **Edit and Continue / Hot Reload**: while paused, change `x * x` to `x * x * x`, then continue.
9. **Exception settings** (`Ctrl+Alt+E`): tick *Common Language Runtime Exceptions* to break the moment any exception is thrown, even if it's caught.

---

## 7. Where things live

| Folder/File | Purpose |
|---|---|
| `bin/Debug/net10.0/` | Build output: your `.dll`, an `.exe` launcher, dependencies |
| `obj/` | Intermediate build files. Safe to delete. Never commit. |
| `*.csproj` | Project definition |
| `*.slnx` | Solution: list of projects |
| `Properties/launchSettings.json` | How VS/`dotnet run` launch the app (env vars, URLs, args) |

Add a `.gitignore` with `dotnet new gitignore`.

---

## Exercises

> **Worked solutions:** [solutions/01-setup](solutions/01-setup/README.md). Try each exercise yourself before you look.

1. **File-based script:** Write `wc.cs` that takes a file path argument and prints the line, word, and character counts. Run it with `dotnet run wc.cs -- somefile.txt`. (Hint: `File.ReadAllText`, `string.Split`.)
2. **Project + library:** From the CLI only, create a solution `Calc.slnx` with a console project `Calc.App` and a class library `Calc.Core`. Put an `Add(int a, int b)` method in a `public static class Calculator` in the library, reference the library from the app, and call it. Then open the solution in Visual Studio.
3. **Debugger drill:** In the debugging program above, use a conditional breakpoint to stop only when `total > 50`. Use a tracepoint to log every value of `result`.
4. **Explore:** Run `dotnet new list` and pick three templates you don't recognize. Create each in a scratch folder and read the generated files.

## Check yourself

1. What is the difference between the SDK and the runtime?
2. What does `<Nullable>enable</Nullable>` do, at a high level?
3. What is IL, and when does it become machine code?
4. What's the difference between a solution and a project?
5. Which .NET versions are LTS, and why do enterprises care?

## Further reading

- .NET CLI overview: https://learn.microsoft.com/dotnet/core/tools/
- File-based apps: https://learn.microsoft.com/dotnet/core/sdk/file-based-apps
- Debugging in Visual Studio: https://learn.microsoft.com/visualstudio/debugger/debugger-feature-tour
