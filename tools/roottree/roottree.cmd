@echo off
setlocal EnableExtensions
set "SCRIPT=%~dp0roottree.py"

py -3 -c "import sys" >nul 2>nul
if not errorlevel 1 (
  py -3 "%SCRIPT%" %*
  exit /b %errorlevel%
)

python -c "import sys" >nul 2>nul
if not errorlevel 1 (
  python "%SCRIPT%" %*
  exit /b %errorlevel%
)

python3 -c "import sys" >nul 2>nul
if not errorlevel 1 (
  python3 "%SCRIPT%" %*
  exit /b %errorlevel%
)

if exist "%USERPROFILE%\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe" (
  "%USERPROFILE%\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe" "%SCRIPT%" %*
  exit /b %errorlevel%
)

echo [roottree] Python 3 not found. Install Python 3.8+ or add python.exe to PATH.
echo [roottree] Or run: python "%~dp0roottree.py" --help
exit /b 9009
