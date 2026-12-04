@echo off
chcp 936 >nul
rem 上面这行要放在最前面：系统开了“UTF-8 支持”的电脑也按中文编码读这个文件，不会乱码
setlocal
title 圣诞桌面 - 卸载
cd /d "%~dp0"
set "DEST=%LOCALAPPDATA%\XmasDesk"
set "EXE=%DEST%\XmasDesk.exe"
set "TMPEXE="
set "NOEXE="
echo.
echo   正在关闭圣诞桌面……
tasklist /fi "imagename eq XmasDesk.exe" 2>nul | find /i "XmasDesk.exe" >nul
if not errorlevel 1 if exist "%EXE%" start "" /wait "%EXE%" --quit
taskkill /im XmasDesk.exe /f >nul 2>&1
if exist "%EXE%" goto haveexe

rem 程序文件不见了（被删或被安全软件隔离）：用安装包里的源码临时生成一个，专门用来换回壁纸
echo   程序文件已经不在了，用安装包里的源码临时生成一个来做清理……
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto noexe
if not exist "files\src\Win.cs" goto noexe
set "EXE=%TEMP%\XmasDesk_uninst.exe"
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:"%EXE%" /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /win32icon:"files\xmas.ico" "files\src\Sim.cs" "files\src\Draw.cs" "files\src\Extras.cs" "files\src\Win.cs" "files\src\Panel.cs" >nul 2>&1
if not exist "%EXE%" goto noexe
set "TMPEXE=1"

:haveexe
echo   正在恢复原来的壁纸、取消开机自启、删除桌面图标……
start "" /wait "%EXE%" --uninstall
set "RC=%errorlevel%"
goto cleanup

:noexe
set "NOEXE=1"
set "RC=1"

:cleanup
rem 不靠程序也能做的：取消开机自启、删桌面图标（程序做过了再做一遍也没关系）
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v XmasDesk /f >nul 2>&1
set "DESK="
for /f "usebackq delims=" %%d in (`powershell -NoProfile -Command "[Environment]::GetFolderPath('Desktop')" 2^>nul`) do set "DESK=%%d"
if not defined DESK set "DESK=%USERPROFILE%\Desktop"
if exist "%DESK%\圣诞桌面.lnk" del /f /q "%DESK%\圣诞桌面.lnk" >nul 2>&1
if exist "%USERPROFILE%\Desktop\圣诞桌面.lnk" del /f /q "%USERPROFILE%\Desktop\圣诞桌面.lnk" >nul 2>&1
if defined TMPEXE del /f /q "%EXE%" >nul 2>&1
timeout /t 1 /nobreak >nul
rmdir /s /q "%DEST%" 2>nul
rmdir /s /q "%APPDATA%\XmasDesk" 2>nul

rem 逐项核对，如实报告
set "LEFT_ST=" & set "LEFT_SC=" & set "LEFT_DIR="
reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v XmasDesk >nul 2>&1 && set "LEFT_ST=1"
if exist "%DESK%\圣诞桌面.lnk" set "LEFT_SC=1"
if exist "%USERPROFILE%\Desktop\圣诞桌面.lnk" set "LEFT_SC=1"
if exist "%DEST%" set "LEFT_DIR=1"
set /a "WPBAD=RC & 1"
echo.
if "%WPBAD%"=="0" if not defined LEFT_ST if not defined LEFT_SC if not defined LEFT_DIR goto allclean
echo   卸载做完了，但下面几项没做成：
if defined NOEXE echo     × 程序文件不见了、也没法临时生成，壁纸没法自动换回。如果桌面还是圣诞壁纸，原来的壁纸备份在“图片\圣诞桌面-原壁纸备份”，右键那张图选“设置为桌面背景”就行
if not defined NOEXE if not "%WPBAD%"=="0" echo     × 壁纸没有自动换回（原来的图片可能被删掉或挪走了，所以没乱改）。原来的壁纸备份在“图片\圣诞桌面-原壁纸备份”，右键那张图选“设置为桌面背景”就行
if defined LEFT_ST echo     × 开机自启没取消：任务管理器 → 启动，把 XmasDesk 禁用
if defined LEFT_SC echo     × 桌面上的“圣诞桌面”图标没删掉，可以手动删
if defined LEFT_DIR echo     × 程序文件夹没删干净，可以手动删：%DEST%
echo.
pause
exit /b 1

:allclean
echo   已卸载干净：开机自启已取消、桌面图标和程序文件已删除。
echo   如果桌面还是圣诞壁纸，已经换回原来的；你自己换过的壁纸不会动。
echo   原壁纸的备份还留在“图片\圣诞桌面-原壁纸备份”，不需要的话可以自己删掉。
echo.
pause
exit /b 0
