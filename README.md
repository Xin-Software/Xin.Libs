# Xin.Libs

Shared .NET 10 and .NET 11 libraries from Xin Software.

See the [shared C# lint profile](lint/README.md) for analyzer settings and workspace commands.

| Package | Purpose |
| --- | --- |
| Xin.Libs.Results | Represent success, failure and domain decisions without external dependencies. |
| Xin.Libs.Framework | Dispatch commands and queries, collect events and manage units of work. Depends on Xin.Libs.Results. On .NET 10 it also references the Microsoft.Extensions.DependencyInjection.Abstractions and Microsoft.Extensions.Logging.Abstractions packages. |

## Identifiers

Starting with `0.1.0-preview.3`, `Xin.Libs.Framework.GuidFactory.New()` creates version 7 UUIDs on both targets. Earlier previews generated version 4 UUIDs.

## Example

```csharp
using Xin.Libs.Results;

var result = Result<int>.Success(42);
var message = result.Match(value => $"Found {value} items", error => error.Message);
```

## Pattern matching on .NET 11

C# 15 callers can switch on the native union returned by `AsUnion()`.
The existing factories, typed `Value` property and `Match` work on both targets.

```csharp
using Xin.Libs.Results;

static string Describe(Result<int> result) => result.AsUnion() switch
{
    Success<int>(var value) => $"Found {value} items",
    Error error => error.Message
};

static string Explain(Decision decision) => decision.AsUnion() switch
{
    Allowed => "Allowed",
    Denied(var reason) => reason ?? "Denied"
};
```

`Success<T>` wraps the payload so a successful null or error remains distinguishable from a failure.
A default result maps to `UnknownError`. A default decision maps to `Denied(null)`.
The conversion boxes value-type cases. Use the original properties for allocation-sensitive paths.

## Build from source

Install the .NET 11 SDK, both the .NET 10 and .NET 11 runtimes, and Python 3.10 or later. Run these commands from the repository root.

```sh
python3 lint/test_profile.py
dotnet test -c Release
dotnet pack -c Release --no-build -o artifacts
```

The pack command writes both NuGet packages to the local `artifacts` directory.
The initial preview follows the API of [Cylon's shared libraries](https://github.com/Xin-Software/Cylon/tree/f234956617a392f3f13ae929407a4caa01021de1/libs).
See the [Apache 2.0 license](LICENSE).
