@echo off
rem Starts Fish Audio Drama 3 (in llama.cpp) for Together's "speak what I type", on port 8005.
rem Leave this window open while you play. Close it to stop.
rem
rem Settings for this computer go in local-settings.bat next to this file (it isn't kept in git), for example:
rem   set DRAMA3_PYTHON=python
rem   set DRAMA3_LLAMA=C:\AI\llama.cpp
rem   set DRAMA3_MODELS=C:\AI\Drama3\models
rem   set DRAMA3_VOICE=C:\path\to\a-reference-voice.wav
set DRAMA3_PYTHON=python
set DRAMA3_LLAMA=C:\AI\llama.cpp
set DRAMA3_MODELS=C:\AI\Drama3\models
set DRAMA3_VOICE=
if exist "%~dp0local-settings.bat" call "%~dp0local-settings.bat"
set VOICE_ARG=
if not "%DRAMA3_VOICE%"=="" set VOICE_ARG=--voice "%DRAMA3_VOICE%"
"%DRAMA3_PYTHON%" "%~dp0drama3_server.py" --llama "%DRAMA3_LLAMA%" --model "%DRAMA3_MODELS%\drama-3-Q4_K_M.gguf" %VOICE_ARG% --port 8005
pause
