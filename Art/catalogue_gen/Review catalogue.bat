@echo off
rem Starts the catalogue review page and opens it. Leave this window open while you review.
title Together catalogue review
cd /d "%~dp0"
start "" http://127.0.0.1:8765/
node review_server.js
pause
