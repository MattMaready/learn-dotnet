# Lesson 10: Projects, Solutions, NuGet, and MSBuild

**Goal:** Structure multi-project solutions the way enterprise teams do. Manage packages centrally, share build settings, and enforce code quality with analyzers and `.editorconfig`.

**Prerequisites:** Lesson 09
**Time:** about 2.5 hours

---

## 1. Anatomy of a `.csproj`

Modern project files are short because the **SDK** supplies sensible defaults. All `.cs` files under the folder are included automatically.

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Library</OutputType>          <!-- or Exe -->
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RootNamespace>Contoso.Orders.Domain</RootNamespace>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Ardalis.GuardClauses" Version="5.0.0" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\Contoso.SharedKernel\Contoso.SharedKernel.csproj" />
  </ItemGroup>

</Project>
```

### SDKs

| SDK | For |
|---|---|
| `Microsoft.NET.Sdk` | Console apps, class libraries, tests |
| `Microsoft.NET.Sdk.Web` | ASP.NET Core apps (adds the web framework reference, implicit usings for ASP.NET) |
| `Microsoft.NET.Sdk.Worker` | Background worker services |
| `Microsoft.NET.Sdk.Razor` | Razor class libraries |
| `Aspire.AppHost.Sdk` | Aspire orchestration (Lesson 25) |

### Useful properties

```xml
<TreatWarningsAsErrors>true</TreatWarningsAsErrors>
<GenerateDocumentationFile>true</GenerateDocumentationFile>
<InvariantGlobalization>true</InvariantGlobalization>   <!-- smaller containers; no culture data -->
<UserSecretsId>...</UserSecretsId>                       <!-- Lesson 12 -->
<InternalsVisibleTo Include="Contoso.Orders.Tests" />   <!-- (inside ItemGroup) let tests see internals -->
```

In Visual Studio, double-click a project to edit its `.csproj` directly. Most settings are also in **Project > Properties**.

---

## 2. Solutions and a typical enterprise layout

A solution (`.slnx`) lists the projects that belong together.

```
Contoso.Orders/
├─ Contoso.Orders.slnx
├─ Directory.Build.props        # shared MSBuild settings for every project
├─ Directory.Packages.props     # central package versions
├─ .editorconfig                # code style rules
├─ global.json                  # pins the SDK version
├─ src/
│  ├─ Contoso.Orders.Api/               # ASP.NET Core host (entry point)
│  ├─ Contoso.Orders.Application/       # use cases
│  ├─ Contoso.Orders.Domain/            # entities, business rules (no dependencies)
│  └─ Contoso.Orders.Infrastructure/    # EF Core, external services
└─ tests/
   ├─ Contoso.Orders.Domain.Tests/
   ├─ Contoso.Orders.Application.Tests/
   └─ Contoso.Orders.Api.IntegrationTests/
```

You'll study *why* it's split this way in Lesson 22. For now, focus on the mechanics.

### Create it from the CLI

```powershell
mkdir Contoso.Orders; cd Contoso.Orders
dotnet new sln -n Contoso.Orders
dotnet new globaljson --sdk-version 10.0.100 --roll-forward latestFeature
dotnet new editorconfig
dotnet new gitignore
dotnet new buildprops          # creates Directory.Build.props
dotnet new packagesprops       # creates Directory.Packages.props

dotnet new webapi    -o src/Contoso.Orders.Api
dotnet new classlib  -o src/Contoso.Orders.Application
dotnet new classlib  -o src/Contoso.Orders.Domain
dotnet new classlib  -o src/Contoso.Orders.Infrastructure
dotnet new xunit3    -o tests/Contoso.Orders.Domain.Tests

dotnet sln add (Get-ChildItem -Recurse -Filter *.csproj)

dotnet add src/Contoso.Orders.Application reference src/Contoso.Orders.Domain
dotnet add src/Contoso.Orders.Infrastructure reference src/Contoso.Orders.Application
dotnet add src/Contoso.Orders.Api reference src/Contoso.Orders.Infrastructure
dotnet add tests/Contoso.Orders.Domain.Tests reference src/Contoso.Orders.Domain
```

(If `xunit3` isn't installed as a template, run `dotnet new install xunit.v3.templates`, or use `dotnet new xunit`.)

In Visual Studio, **Solution Folders** (`src`, `tests`) help organize Solution Explorer. Right-click the solution > **Add > New Solution Folder**.

### `global.json`

Pins the SDK version so every developer and the CI server build with the same compiler:

```json
{
  "sdk": {
    "version": "10.0.100",
    "rollForward": "latestFeature"
  },
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

The `test` section matters with the .NET 10 SDK: xUnit v3 test projects run on the new **Microsoft.Testing.Platform**, and `dotnet test` refuses to run them in the old VSTest mode unless you opt in here. If `dotnet test` fails with *"Testing with VSTest target is no longer supported"*, this is the fix.

---

## 3. `Directory.Build.props`: shared settings

MSBuild automatically imports `Directory.Build.props` from the project folder or any parent. Put settings shared by all projects here, and remove them from individual `.csproj` files.

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <Company>Contoso</Company>
  </PropertyGroup>
</Project>
```

There is also `Directory.Build.targets` for things that must run *after* project settings are evaluated. You can place another `Directory.Build.props` in `tests/` for test-only settings (import the parent with `<Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />`).

---

## 4. NuGet and Central Package Management

**NuGet** is .NET's package manager. Browse packages at https://www.nuget.org or in Visual Studio: right-click a project > **Manage NuGet Packages**.

With many projects, versions drift. **Central Package Management (CPM)** puts all versions in one file:

`Directory.Packages.props`:

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.0" />
    <PackageVersion Include="Serilog.AspNetCore" Version="9.0.0" />
    <PackageVersion Include="xunit.v3" Version="3.1.0" />
    <PackageVersion Include="NSubstitute" Version="5.3.0" />
    <PackageVersion Include="Shouldly" Version="4.3.0" />
  </ItemGroup>
</Project>
```

Projects then reference packages **without** versions:

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" />
```

> The version numbers in these lessons were current when written. Use the latest stable versions shown in the NuGet Package Manager.

### Package hygiene for enterprises

- **Audit for vulnerabilities**: `dotnet list package --vulnerable --include-transitive`. NuGet Audit also warns during restore automatically.
- **Find outdated packages**: `dotnet list package --outdated`.
- **Lock files** for reproducible restores: `<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>`, and `dotnet restore --locked-mode` in CI.
- **Private feeds**: Azure Artifacts, GitHub Packages, or others, configured in a `nuget.config` at the repo root. Use **package source mapping** so internal package names can only come from your internal feed (prevents dependency confusion attacks).
- **Check licenses** of what you pull in.

### Creating your own package

```powershell
dotnet pack src/Contoso.SharedKernel -c Release -o ./artifacts
```

Set `<PackageId>`, `<Version>`, `<Authors>`, `<Description>`, and `<PackageReadmeFile>` in the project. Many teams version automatically from Git tags with tools like **MinVer** or **Nerdbank.GitVersioning**.

---

## 5. Code quality: `.editorconfig` and analyzers

### `.editorconfig`

Defines formatting and style rules that Visual Studio, `dotnet format`, and the build all honor:

```ini
root = true

[*.cs]
indent_style = space
indent_size = 4
csharp_style_namespace_declarations = file_scoped:warning
csharp_style_var_for_built_in_types = true:suggestion
dotnet_style_qualification_for_field = false:warning
csharp_prefer_braces = true:warning

# Naming: private fields start with _
dotnet_naming_rule.private_fields_underscore.symbols = private_fields
dotnet_naming_rule.private_fields_underscore.style = underscore_camel
dotnet_naming_rule.private_fields_underscore.severity = warning
dotnet_naming_symbols.private_fields.applicable_kinds = field
dotnet_naming_symbols.private_fields.applicable_accessibilities = private
dotnet_naming_style.underscore_camel.capitalization = camel_case
dotnet_naming_style.underscore_camel.required_prefix = _

# Analyzer severity tweaks
dotnet_diagnostic.CA2007.severity = none      # ConfigureAwait: not needed in ASP.NET Core apps
dotnet_diagnostic.CA1848.severity = warning   # use LoggerMessage for performance
```

Run `dotnet format` locally and `dotnet format --verify-no-changes` in CI.

### Analyzers

.NET ships **Roslyn analyzers** (the `CAxxxx` and `IDExxxx` rules) built into the SDK. `<AnalysisLevel>latest-recommended</AnalysisLevel>` turns on a good set. Popular extra analyzer packages:

- **Meziantou.Analyzer**: lots of practical correctness/performance rules
- **SonarAnalyzer.CSharp**: bugs and code smells
- **Roslynator**: hundreds of refactorings and analyzers

Add analyzers to every project via `Directory.Build.props`:

```xml
<ItemGroup>
  <PackageReference Include="Meziantou.Analyzer" PrivateAssets="all" />
</ItemGroup>
```

### Build configurations and conditional compilation

`Debug` and `Release` are the default configurations. You can branch on them:

```xml
<PropertyGroup Condition="'$(Configuration)' == 'Release'">
  <DebugType>portable</DebugType>
</PropertyGroup>
```

```csharp
#if DEBUG
    Console.WriteLine("Debug build");
#endif
```

Prefer configuration (Lesson 12) over `#if` for behavior differences between environments.

---

## 6. Multi-targeting (for libraries)

Libraries consumed by older apps can target several frameworks:

```xml
<TargetFrameworks>net10.0;net8.0;netstandard2.0</TargetFrameworks>
```

`netstandard2.0` makes a library usable from .NET Framework 4.6.1+. Applications target a single framework.

> **Coming from Java:** `Directory.Build.props` ≈ a Maven parent POM. CPM ≈ `<dependencyManagement>` / Gradle version catalogs. Analyzers ≈ Error Prone / SpotBugs, built into the compiler.
>
> **Coming from JavaScript:** `.csproj` ≈ `package.json`, `packages.lock.json` ≈ `package-lock.json`, analyzers + `.editorconfig` ≈ ESLint + Prettier.

---

## Exercises

> **Worked solutions:** [solutions/10-projects](solutions/10-projects/README.md). Try each exercise yourself before you look.

1. **Scaffold the enterprise layout** in section 2 from scratch using only the CLI. Open it in Visual Studio and confirm it builds.
2. **Centralize:** Move `TargetFramework`, `Nullable`, `ImplicitUsings`, and `TreatWarningsAsErrors` into `Directory.Build.props`, and delete them from every `.csproj`. Enable CPM and add `Shouldly` to the test project without a version in the `.csproj`.
3. **Break the build on style:** Add the `.editorconfig` above. Write a class with a namespace block (not file-scoped) and a private field without `_`. Confirm the build fails. Fix with `dotnet format`.
4. **Package audit:** Add an old version of a package with a known vulnerability (e.g., `System.Text.Json` 8.0.0) and observe NuGet Audit warnings. Upgrade to fix.
5. **Pack a library:** Create `Contoso.SharedKernel` with a `Result<T>` type from Lesson 06, `dotnet pack` it to a local folder, add that folder as a package source in `nuget.config`, and consume it from another solution.

## Check yourself

1. What is the difference between `Directory.Build.props` and `Directory.Packages.props`?
2. Why pin the SDK with `global.json`?
3. What problem does package source mapping solve?
4. Where do analyzer rules and their severities get configured?
5. When should a project multi-target?

## Further reading

- MSBuild project SDKs: https://learn.microsoft.com/dotnet/core/project-sdk/overview
- Central Package Management: https://learn.microsoft.com/nuget/consume-packages/central-package-management
- Customize your build: https://learn.microsoft.com/visualstudio/msbuild/customize-by-directory
- Code analysis overview: https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview
