@echo off
setlocal DisableDelayedExpansion
python -X utf8 -B "%~dp0import_qi_voice.py" "%~1"
pause
