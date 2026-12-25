namespace Arena.Updates
{
    /// <summary>
    /// What replaces the files of the game while it is closed, because Windows does not allow it while it runs.
    /// It works inside the update folder. Every file is moved aside before the new one takes its place: if anything
    /// goes wrong, for example because another copy of the game is open, the old files go back and the old game opens.
    /// The names of the files that did not exist before are kept in a list, to remove them in that case.
    /// Only the files that are in the new version are touched.
    /// </summary>
    public static class SwapScript
    {
        public const string FileName = "applica.cmd";
        public const string NewFolder = "nuovo";
        public const string UpdatedArgument = "-arena-aggiornato";
        public const string FailedArgument = "-arena-aggiornamento-fallito";

        /// <summary>Arguments: name of the game file, name of its data folder, number of the running process.</summary>
        public static string Text => Lines.Replace("\r\n", "\n").Replace("\n", "\r\n");

        // The data folder goes first: it is the one that a running game keeps busy. The game file goes last,
        // so that the old one stays in place as long as possible.
        private const string Lines = @"@echo off
setlocal EnableExtensions DisableDelayedExpansion
set ""GAME=%~1""
set ""DATA=%~2""
set ""RUNNING=%~3""
set ""SYSTEM=%SystemRoot%\System32""
set /a TRIES=0

:waiting
""%SYSTEM%\tasklist.exe"" /fi ""PID eq %RUNNING%"" /nh 2>nul | ""%SYSTEM%\find.exe"" ""%RUNNING%"" >nul
if errorlevel 1 goto swap
set /a TRIES+=1
if %TRIES% geq 60 goto failed
""%SYSTEM%\ping.exe"" -n 2 127.0.0.1 >nul
goto waiting

:swap
mkdir vecchio 2>nul
call :replace ""%DATA%""
if errorlevel 1 goto restore
for /f ""delims="" %%F in ('dir /b /a " + NewFolder + @"') do (
    if /i not ""%%F""==""%GAME%"" (
        call :replace ""%%F""
        if errorlevel 1 goto restore
    )
)
call :replace ""%GAME%""
if errorlevel 1 goto restore
cd ..
start """" ""%GAME%"" " + UpdatedArgument + @"
exit /b 0

:restore
mkdir scartato 2>nul
for /f ""delims="" %%F in ('dir /b /a vecchio') do call :putback ""%%F""
if exist aggiunti.txt for /f ""delims="" %%F in (aggiunti.txt) do move /y ""..\%%F"" scartato\ >nul 2>&1

:failed
cd ..
start """" ""%GAME%"" " + FailedArgument + @"
exit /b 1

:replace
if not exist ""..\%~1"" >>aggiunti.txt echo %~1
set /a TRIES=0
:replacing
if not exist ""vecchio\%~1"" if exist ""..\%~1"" move /y ""..\%~1"" vecchio\ >nul 2>&1
if not exist ""..\%~1"" move /y """ + NewFolder + @"\%~1"" ..\ >nul 2>&1
if not exist """ + NewFolder + @"\%~1"" exit /b 0
set /a TRIES+=1
if %TRIES% geq 15 exit /b 1
""%SYSTEM%\ping.exe"" -n 2 127.0.0.1 >nul
goto replacing

:putback
if exist ""..\%~1"" move /y ""..\%~1"" scartato\ >nul 2>&1
move /y ""vecchio\%~1"" ..\ >nul 2>&1
exit /b 0
";
    }
}
