@echo off
rem Starts the Chatterbox speech server that Together's "speak what I type" talks to.
rem Leave this window open while you play. Close it to stop.
rem
rem Settings for this computer go in local-settings.bat next to this file (it isn't kept in git), for example:
rem   set CHATTERBOX_PYTHON=C:\AI\Chatterbox\.venv\Scripts\python.exe
rem   set CHATTERBOX_VOICE=C:\path\to\a-reference-voice.wav
set CHATTERBOX_PYTHON=C:\AI\Chatterbox\.venv\Scripts\python.exe
set CHATTERBOX_VOICE=
if exist "%~dp0local-settings.bat" call "%~dp0local-settings.bat"
set VOICE_ARG=
if not "%CHATTERBOX_VOICE%"=="" set VOICE_ARG=--voice "%CHATTERBOX_VOICE%"
"%CHATTERBOX_PYTHON%" "%~dp0chatterbox_server.py" %VOICE_ARG% --exaggeration 1 --port 8004
pause
