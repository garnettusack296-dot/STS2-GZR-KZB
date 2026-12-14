@echo off
setlocal
set "PY=%USERPROFILE%\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe"
if not exist "%PY%" set "PY=python"
"%PY%" -X utf8 -B "%~dp0tools\repaint_paths.py" --pilot --interactive
pause
