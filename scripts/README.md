# Building the CLI

Install any stable .NET 10 SDK. On Windows x64, run from Command Prompt at the
repository root:

```cmd
scripts\build.bat
build\RDocs.exe --help
```

The script writes to the repository root `build` directory and can overwrite
existing build outputs there. The script restores locked
dependencies, runs the solution tests, and produces a self-contained
`RDocs.exe` and its editable `templates` directory. Building requires the SDK,
but not PowerShell; running the executable does not require an installed .NET
runtime.

Releases are manual; no GitHub Actions workflow publishes them. Executables are
unsigned. Dependency lock files keep package resolution consistent; different
SDK versions or environments can produce different build output.

Procedure tests are organized under `src\RDocs.Tests\Unit`, `Integration`, and
`Browser`. Run the complete suite with `dotnet test src\RDocs.Tests\RDocs.Tests.csproj`.
To run only browser checks, add `--filter TestCategory=Browser`. They use an
installed Chromium-based browser; set `RDOCS_BROWSER` to its executable to select
one explicitly. Browser checks are skipped when no browser is found.

When intentionally changing dependencies, run
`dotnet restore src\RDocs.slnx --use-lock-file --force-evaluate`, review the
lock-file changes and rerun `scripts\build.bat`. The solution-wide runtime
identifier keeps ordinary and Windows build restores consistent.
