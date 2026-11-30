@echo off
setlocal
title CA-PMS Launcher
set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"
call "%ROOT_DIR%\Start-CA-PMS-Server.cmd"
