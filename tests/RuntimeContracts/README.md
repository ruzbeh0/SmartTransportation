# Installed metadata smoke check

This small executable links the production `VehicleCountSectionCompatibility.Validate` implementation and references the installed Game/Unity/Colossal assemblies with `Private=false`. It resolves dependencies from the installed Managed folder and does not construct a game system or Unity object.

```powershell
dotnet run --project tests/RuntimeContracts/RuntimeContracts.csproj --configuration Release --framework net11.0
```

The default installation is the local Steam copy. For another installation, set the build's `ManagedPath` property and pass the corresponding directory as the executable's first argument.

Observed on the installed 1.6.5f1 assemblies: **the .NET 11 metadata smoke passes**. The production validation finds all four target method signatures, scalar and inherited properties, the writable `Dependency` property and all nine generated lookup fields in the actual installed assemblies.

The harness also targets net48. That target compiles with zero warnings/errors, but running its executable on Windows .NET Framework throws `TypeLoadException: Non-abstract, non-.cctor method in an interface` when loading the Game/Unity type graph. The game's Unity Mono runtime supports interface features this CLR does not; .NET 11 supports them too.

The successful smoke establishes the metadata contracts under .NET 11. It does not execute Harmony patches, Unity jobs, native calls or actual UI/game behavior. The in-game preflight and gameplay validation remain necessary.
