@echo off
chcp 65001 > nul
title Hado Print - Build & Chay thu nhanh
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0dev.ps1"
if errorlevel 1 pause
