# Exercises 1 and 2: scaffold the enterprise layout from Lesson 10 using only the CLI.
# Usage (from an empty folder outside this repo):  pwsh path\to\scaffold.ps1 -Name Contoso.Orders
param(
    [string]$Name = "Contoso.Orders"
)

$ErrorActionPreference = "Stop"

New-Item -ItemType Directory -Force $Name | Out-Null
Set-Location $Name

dotnet new sln -n $Name
dotnet new globaljson --sdk-version 10.0.100 --roll-forward latestFeature
dotnet new editorconfig
dotnet new gitignore
dotnet new buildprops
dotnet new packagesprops

dotnet new webapi   -o "src/$Name.Api"
dotnet new classlib -o "src/$Name.Application"
dotnet new classlib -o "src/$Name.Domain"
dotnet new classlib -o "src/$Name.Infrastructure"
dotnet new xunit    -o "tests/$Name.Domain.Tests"

Get-ChildItem -Recurse -Filter *.csproj | ForEach-Object { dotnet sln add $_.FullName }

dotnet add "src/$Name.Application"    reference "src/$Name.Domain"
dotnet add "src/$Name.Infrastructure" reference "src/$Name.Application"
dotnet add "src/$Name.Api"            reference "src/$Name.Infrastructure"
dotnet add "tests/$Name.Domain.Tests" reference "src/$Name.Domain"

# Exercise 2: move shared settings into Directory.Build.props.
@"
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
"@ | Set-Content -Encoding utf8 Directory.Build.props

# ...and remove them from each project file.
Get-ChildItem -Recurse -Filter *.csproj | ForEach-Object {
    (Get-Content $_.FullName) |
        Where-Object { $_ -notmatch '<(TargetFramework|Nullable|ImplicitUsings)>' } |
        Set-Content -Encoding utf8 $_.FullName
}

# Central Package Management: the template creates Directory.Packages.props with
# ManagePackageVersionsCentrally=true. "dotnet add package" then writes the version there,
# and the .csproj gets a PackageReference with no version.
dotnet add "tests/$Name.Domain.Tests" package Shouldly

dotnet build
Write-Host "Done. Open $Name.slnx in Visual Studio."
