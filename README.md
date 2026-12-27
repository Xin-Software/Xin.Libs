# Xin.Libs

Shared .NET 10 libraries from Xin Software.

| Package | Purpose |
| --- | --- |
| Xin.Libs.Results | Represent success, failure and domain decisions without external dependencies. |
| Xin.Libs.Framework | Dispatch commands and queries, collect events and manage units of work. Depends on Xin.Libs.Results. |

## Example

```csharp
using Xin.Libs.Results;

var result = Result<int>.Success(42);
var message = result.Match(value => $"Found {value} items", error => error.Message);
```

## Build from source

Use the .NET 10 SDK. Run these commands from the repository root.

```sh
dotnet test -c Release
dotnet pack -c Release --no-build -o artifacts
```

The pack command writes both NuGet packages to the local `artifacts` directory.
The initial preview follows the API of [Cylon's shared libraries](https://github.com/Xin-Software/Cylon/tree/f234956617a392f3f13ae929407a4caa01021de1/libs).
See the [Apache 2.0 license](LICENSE).
