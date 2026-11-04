# Lesson 01 solutions

| Exercise | Where |
|---|---|
| 1. File-based `wc` script | [scripts/wc.cs](scripts/wc.cs). Run: `cd scripts; dotnet run wc.cs -- ..\README.md` |
| 2. Project + library | [L01.Calc.Core](L01.Calc.Core) and [L01.Calc.App](L01.Calc.App) |
| 3. Debugger drill | [L01.Debugging/Program.cs](L01.Debugging/Program.cs) (steps are in the comments) |
| 4. Explore templates | No code. Run `dotnet new list` and try a few. |

## Exercise 2 from the CLI

These are the commands that create the same structure in an empty folder:

```powershell
dotnet new sln -n Calc
dotnet new console -o Calc.App
dotnet new classlib -o Calc.Core
dotnet sln add Calc.App Calc.Core
dotnet add Calc.App reference Calc.Core
dotnet run --project Calc.App
```

(In this repo the projects are prefixed `L01.` so names don't clash with other lessons.)
