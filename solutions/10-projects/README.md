# Lesson 10 solutions

The `solutions` folder itself is a worked example of this lesson. Look at these files in its root:

| File | What it shows |
|---|---|
| [global.json](../global.json) | Pins the SDK, and opts in to the new `dotnet test` runner |
| [Directory.Build.props](../Directory.Build.props) | Shared settings for every project, plus automatic test packages for any project ending in `.Tests` |
| [Directory.Packages.props](../Directory.Packages.props) | Central Package Management: every package version in one place |
| [.editorconfig](../.editorconfig) | Code style and analyzer severity |

## Exercises

| Exercise | Solution |
|---|---|
| 1. Scaffold the layout with the CLI | [scaffold.ps1](scaffold.ps1) |
| 2. Centralize settings and enable CPM | The second half of [scaffold.ps1](scaffold.ps1), and this repo's root files |
| 3. Break the build on style | See below |
| 4. Package audit | See below |
| 5. Pack and consume a library | [Contoso.SharedKernel](Contoso.SharedKernel) and [nuget.config.example](nuget.config.example) |

### Exercise 3: break the build on style

In the `.editorconfig` above, change these two rules from `suggestion` to `warning`:

```ini
csharp_style_namespace_declarations = file_scoped:warning
dotnet_naming_rule.private_fields_underscore.severity = warning
```

Because `EnforceCodeStyleInBuild` and `TreatWarningsAsErrors` are on, a class written with a block namespace or a private field without `_` now fails the build. `dotnet format` fixes both automatically.

### Exercise 4: package audit

Add `<PackageVersion Include="System.Text.Json" Version="8.0.0" />` to `Directory.Packages.props` and reference it from any project. `dotnet restore` reports a known vulnerability (NU1903), which fails the build here because warnings are errors. Upgrading the version fixes it. You can also run:

```powershell
dotnet list package --vulnerable --include-transitive
```

### Exercise 5: pack and consume

```powershell
dotnet pack Contoso.SharedKernel -c Release -o artifacts
```

Then in another solution, copy [nuget.config.example](nuget.config.example) as `nuget.config`, fix the path, and run `dotnet add package Contoso.SharedKernel`. Lesson 22's solution references this project directly.
