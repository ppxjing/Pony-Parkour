@echo off
setlocal
if not defined HTTPS_PROXY set "HTTPS_PROXY=http://127.0.0.1:7897"
set "NODE_USE_ENV_PROXY=1"
set "NO_PROXY=localhost,127.0.0.1,::1,%NO_PROXY%"
call ttgame.cmd console
if errorlevel 1 pause
