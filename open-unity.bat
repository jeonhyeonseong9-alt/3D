@echo off
chcp 65001 >nul
rem Parry To Carry Unity 프로젝트 열기 (이미 열려 있으면 다시 열지 않음)
tasklist /v /fi "imagename eq Unity.exe" | find /i "parry-to-carry-unity" >nul && (echo Unity가 이미 열려 있습니다. & exit /b 0)
start "" "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe" -projectPath "%~dp0parry-to-carry-unity"
echo Unity를 여는 중입니다. 처음 컴파일까지 1~2분 걸립니다.
