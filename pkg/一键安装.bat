@echo off
chcp 936 >nul
rem 上面这行要放在最前面：系统开了“UTF-8 支持”的电脑也按中文编码读这个文件，不会乱码
setlocal
title 圣诞桌面 - 一键安装
cd /d "%~dp0"
echo.
echo   ==== 圣诞桌面 一键安装 ====
echo.
set "DEST=%LOCALAPPDATA%\XmasDesk"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto nonet
if not exist "files\src\Panel.cs" goto nofiles
if not exist "files\christmas.jpg" goto nofiles
tasklist /fi "imagename eq XmasDesk.exe" 2>nul | find /i "XmasDesk.exe" >nul
if not errorlevel 1 if exist "%DEST%\XmasDesk.exe" start "" /wait "%DEST%\XmasDesk.exe" --quit
taskkill /im XmasDesk.exe /f >nul 2>&1
if not exist "%DEST%" mkdir "%DEST%"
if not exist "%DEST%" goto nodest
echo   [1/3] 正在生成程序，大约 10 秒……
del /f /q "%DEST%\XmasDesk.exe" >nul 2>&1
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:"%DEST%\XmasDesk.exe" /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /win32icon:"files\xmas.ico" "files\src\Sim.cs" "files\src\Draw.cs" "files\src\Extras.cs" "files\src\Win.cs" "files\src\Panel.cs" > "%DEST%\build.log" 2>&1
if errorlevel 1 goto buildfail
if not exist "%DEST%\XmasDesk.exe" goto buildfail
echo   [2/3] 复制圣诞壁纸……
set "COPYBAD="
copy /y "files\christmas.jpg" "%DEST%\christmas.jpg" >nul
if errorlevel 1 set "COPYBAD=1"
if not exist "%DEST%\christmas.jpg" set "COPYBAD=1"
echo   [3/3] 换壁纸、设置开机自启、启动……
del /f /q "%DEST%\install_result.txt" >nul 2>&1
start "" "%DEST%\XmasDesk.exe" --install
set /a WAITED=0
:waitres
if exist "%DEST%\install_result.txt" goto gotres
if %WAITED% GEQ 30 goto appfail
timeout /t 1 /nobreak >nul
set /a WAITED+=1
goto waitres

:gotres
set "R=%DEST%\install_result.txt"
findstr /c:"app=ok" "%R%" >nul || goto appfail
set "BAD_WP=" & set "BAD_ST=" & set "BAD_SC="
findstr /c:"wallpaper=ok" "%R%" >nul || set "BAD_WP=1"
findstr /c:"startup=ok" "%R%" >nul || set "BAD_ST=1"
findstr /c:"shortcut=ok" "%R%" >nul || set "BAD_SC=1"
if defined COPYBAD set "BAD_WP=1"
echo.
if not defined BAD_WP if not defined BAD_ST if not defined BAD_SC goto allok
echo   程序已经装好、正在运行，屏幕上开始下雪了，但下面几项没做成：
if defined BAD_WP echo     × 换圣诞壁纸（不影响下雪；可以在控制窗口里点“换成圣诞壁纸”再试）
if defined BAD_ST echo     × 开机自动启动（可以在控制窗口“其他”里再勾一次）
if defined BAD_SC echo     × 桌面上的“圣诞桌面”图标（双击右下角托盘的雪花图标也能打开控制窗口）
echo   常见原因是安全软件拦住了，点“允许”后再双击一次“一键安装.bat”就行。
echo   还不行的话，把 %APPDATA%\XmasDesk\error.log 发过来。
echo.
pause
exit /b 2

:allok
echo   装好啦！屏幕上开始下雪了。
echo   会弹出“控制窗口”，可以开关下雪、选屏幕等；关掉它会藏到右下角托盘。
echo   桌面上多了个“圣诞桌面”图标，双击就能再打开控制窗口。
echo   原来的壁纸已备份到“图片\圣诞桌面-原壁纸备份”。
echo   鼠标贴着积雪左右划就能滚雪球，点一下雪球拿起来。
echo   想卸载就双击“卸载.bat”。
echo.
pause
exit /b 0

:appfail
echo.
echo   [出错] 程序没能启动起来。请把这个窗口截图发过来。
if exist "%APPDATA%\XmasDesk\error.log" echo   错误记录：& type "%APPDATA%\XmasDesk\error.log"
echo.
pause
exit /b 1

:nonet
echo   [出错] 这台电脑找不到 .NET Framework 4，没法安装。
echo   Windows 10/11 一般自带。可以在“控制面板 - 程序 - 启用或关闭 Windows 功能”里勾上 .NET Framework 4.8 再试。
echo.
pause
exit /b 1

:nofiles
echo   [出错] 找不到 files 文件夹里的东西。请先把整个压缩包解压出来，再双击“一键安装.bat”，不要在压缩软件里直接打开。
echo.
pause
exit /b 1

:nodest
echo   [出错] 没法创建安装文件夹 %DEST%，可能被安全软件拦住了。
echo.
pause
exit /b 1

:buildfail
echo   [出错] 生成程序失败，详细信息如下，请截图发给我：
echo.
type "%DEST%\build.log"
echo.
pause
exit /b 1
