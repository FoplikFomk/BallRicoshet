@echo off
set OUT=D:\Builds\BallRicoshet

if exist "%OUT%" rmdir /s /q "%OUT%"
dotnet publish рбни_опнейр\рбни_опнейр.csproj -c Release -o "%OUT%"

echo.
echo цНРНБН: %OUT%
del /q "%OUT%\*.pdb"
pause