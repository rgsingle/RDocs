# Tests

`RDocs.Tests` is the MSTest project and references the application project.
Every production class requires functional unit tests as behavior is added.
Test input fixtures are checked in under `RDocs.Tests/Fixtures` and copied to
the test output directory.

Run tests for all targets with `dotnet test RDocs.sln`; the .NET 6, 8, and 10
runtimes must be installed. To run one target, add `--framework net6.0`,
`--framework net8.0`, or `--framework net10.0`. The test project has NuGet dependencies;
the application does not.
