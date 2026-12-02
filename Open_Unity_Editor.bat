@echo off
title Launch Project BOP (Battle of Players) in Unity 6
echo ===================================================
echo   Project BOP (Battle of Players) - Unity 6 HDRP
echo   Launching Unity 6 Editor...
echo ===================================================

set "UNITY_PATH=C:\Program Files\Unity\Hub\Editor\6000.3.8f1\Editor\Unity.exe"
if not exist "%UNITY_PATH%" (
    set "UNITY_PATH=C:\Program Files\Unity\Hub\Editor\6000.1.3f1\Editor\Unity.exe"
)

start "" "%UNITY_PATH%" -projectPath "D:\Project Valgo\Valgo-HDRP"
echo Unity Editor opened.
