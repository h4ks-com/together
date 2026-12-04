@echo off
rem Makes the build-mode catalogue with Hunyuan3D 2.1 on the graphics card, item after item (it takes many hours).
rem Safe to close and start again: finished items are kept and skipped. Progress: Art\catalogue\generate.log
title Together catalogue (Hunyuan3D)
set "CUDA_PATH=C:\Program Files\NVIDIA GPU Computing Toolkit\CUDA\v12.8"
set "PATH=%CUDA_PATH%\bin;%PATH%"
set "PYTHONIOENCODING=utf-8"
cd /d C:\AI\Hunyuan3D-2.1
venv\Scripts\python.exe "%~dp0generate_catalogue.py" %*
pause
