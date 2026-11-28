@echo off
setlocal
pushd "%~dp0" || exit /b 1
dotnet pack Hi3Helper.Plugin.Core.Publish.csproj -c NuGet -o artifacts %*
set "_packExitCode=%errorlevel%"
if not "%_packExitCode%" == "0" goto :Fail
goto :Success

:Fail
echo An error occurred while on build/pack process with error code: %_packExitCode%
goto :End

:Success
echo Packing has been successful. Library and symbol packages are located in the "artifacts" folder
goto :End

:End
popd
pause > nul | echo Press any key to quit...
exit /b %_packExitCode%
