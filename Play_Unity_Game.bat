@echo off
title Play Project BOP (Battle of Players)
echo ===================================================
echo   Project BOP (Battle of Players) - Unity 6 HDRP
echo ===================================================

if exist "D:\Project Valgo\Valgo-HDRP\Builds\ProjectBOP.exe" (
    echo Starting Standalone Windows Build...
    start "" "D:\Project Valgo\Valgo-HDRP\Builds\ProjectBOP.exe"
) else (
    echo Standalone build not found yet.
    echo Launching Unity 6 Editor to play in editor or build...
    call "D:\Project Valgo\Open_Unity_Editor.bat"
)
