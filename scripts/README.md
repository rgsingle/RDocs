# Building the CLI

Install the exact .NET SDK specified in `global.json` (10.0.404). On Windows
x64, run from Command Prompt at the repository root:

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
unsigned. SDK and dependency pins make the build process repeatable but do not
guarantee bit-for-bit identical output across environments.

When intentionally changing dependencies or the SDK, update the pin and run
`dotnet restore src\RDocs.slnx --use-lock-file --force-evaluate`, review the
lock-file changes and rerun `scripts\build.bat`. The solution-wide runtime
identifier keeps ordinary and Windows build restores consistent.
