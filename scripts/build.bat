@echo off
setlocal DisableDelayedExpansion

set "output=%~dp0..\build"

:build
pushd "%~dp0.." || exit /b 1
dotnet restore src\RDocs.slnx -r win-x64 --locked-mode
if not "%errorlevel%"=="0" goto failed
dotnet test src\RDocs.slnx -c Release --no-restore
if not "%errorlevel%"=="0" goto failed
dotnet publish src\RDocs\RDocs.csproj -c Release -r win-x64 --self-contained true --no-restore -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o "%output%"
if not "%errorlevel%"=="0" goto failed
popd
exit /b 0

:failed
echo Build failed. 1>&2
popd
exit /b 1
