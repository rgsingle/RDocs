# Tests

`RDocs.Tests` is the MSTest project and references the application project.
Every production class requires functional unit tests as behavior is added.
Test input fixtures are checked in under `RDocs.Tests/Fixtures` and copied to
the test output directory.

Run tests with `dotnet test RDocs.sln`. The test project has NuGet dependencies;
the application does not.
