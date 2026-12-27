@echo off
setlocal
cd /d "%~dp0"
for /f "delims=" %%d in ('"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -property installationPath') do set "VS=%%d"
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
if not exist bin mkdir bin
cd bin
set flags=/nologo /EHsc /O2 /MT /std:c++17 /utf-8 /guard:cf /D_WIN32_WINNT=0x0A00
cl %flags% /LD ..\capture.cpp /Fe:RippleCapture.dll /link ole32.lib mmdevapi.lib uuid.lib || exit /b 1
cl %flags% /LD ..\mic.cpp /Fe:RippleMic.dll /link /EXPORT:DllGetClassObject,PRIVATE /EXPORT:DllCanUnloadNow,PRIVATE ole32.lib uuid.lib || exit /b 1
cl %flags% /DTEST_READER ..\mic.cpp /Fe:reader_test.exe /link ole32.lib uuid.lib || exit /b 1
reader_test.exe || exit /b 1
echo Native tests passed
