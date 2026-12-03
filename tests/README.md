# Tests

`RDocs.Tests` is the MSTest project and references the application project.
Every production class requires functional unit tests as behavior is added.
Test input fixtures are checked in under `RDocs.Tests/Fixtures` and copied to
the test output directory.

Run tests for all targets with `dotnet test RDocs.sln`; the .NET 6, 8, and 10
runtimes must be installed. To run one target, add `--framework net6.0`,
`--framework net8.0`, or `--framework net10.0`. The test project has NuGet dependencies;
the application does not.

# Browser interaction checks

Run `python tests/browser/procedure_test.py` from the repository root with
Python, `websocket-client`, Microsoft Edge and the .NET SDK installed. Set
`EDGE_PATH` if Edge is installed elsewhere. The script generates the checked-in
procedure example and drives the real offline page in headless Edge, including
button sizing, hover, focus and contrast, keyboard progression, verification
gates, final completion, input, file, unavailable workers, invalid acceptance
and failure patterns, timeout and read-error paths. Files in
`tests/browser` are checked-in upload fixtures.

Run `python tests/browser/sidebar_test.py` with the same prerequisites to
exercise the generated two-page sidebar, independent pane/document scrolling,
nested disclosures, keyboard focus, responsive layout, and page navigation.
Add `--screenshots` to regenerate the
HTMLKit sidebar screenshots from the actual rendered example.

Run `python tests/browser/htmlkit_visual_test.py` to check the showcase and
procedure layouts and contrast. Add `--screenshots` to regenerate the
component and procedure screenshots from the rendered examples.
