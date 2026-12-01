# Tests

`RDocs.Tests` is the MSTest project and references the application project.
Every production class requires functional unit tests as behavior is added.
The only current production class is the empty entry point, which has no
behavior to test. No placeholder test has been added.

Run tests with `dotnet test RDocs.sln`. The test project has NuGet dependencies;
the application does not.
