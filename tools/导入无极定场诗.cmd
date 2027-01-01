@echo off
setlocal DisableDelayedExpansion
python -X utf8 -B "%~dp0import_rule_voice.py" "%~1"
if errorlevel 1 pause
