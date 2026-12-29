@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo .NET Framework 4 C# compiler was not found.
 goto fail
)
if not exist bin\Release mkdir bin\Release
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /win32icon:logo.ico /out:bin\Release\WukongSingle.exe /codepage:65001 /noconfig /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll /r:System.Xml.Linq.dll /resource:pic\logo_2.png,SBR.logo_2.png /resource:pic\logo_2_light.png,SBR.logo_2_light.png /resource:pic\minimized_btn.png,SBR.minimized_btn.png /resource:pic\minimized_btn_light.png,SBR.minimized_btn_light.png /resource:pic\quit_btn.png,SBR.quit_btn.png /resource:pic\quit_btn_light.png,SBR.quit_btn_light.png /resource:pic\switch_off.png,SBR.switch_off.png /resource:pic\switch_on.png,SBR.switch_on.png /resource:pic\wukong_bg.png,SBR.wukong_bg.png /resource:pic\wukong_heishenhua.png,SBR.wukong_heishenhua.png /resource:pic\wukong_monkey.png,SBR.wukong_monkey.png /resource:pic\wukong_monkey_light.png,SBR.wukong_monkey_light.png /resource:pic\wukong_title.png,SBR.wukong_title.png /resource:pic\wukong_title_en.png,SBR.wukong_title_en.png /resource:pic\wukong_title_light.png,SBR.wukong_title_light.png /resource:pic\wukong_title_light_en.png,SBR.wukong_title_light_en.png /resource:sound\open.wav,SBR.open.wav /resource:LICENSE,SBR.LICENSE About_Software.Designer.cs About_Software.cs Main.Designer.cs Main.cs Program.cs SavedPath_Explanation.Designer.cs SavedPath_Explanation.cs Saved_Backup.Designer.cs Saved_Backup.cs Saved_Recover.Designer.cs Saved_Recover.cs Saved_RecoverRename.Designer.cs Saved_RecoverRename.cs SlotStore.cs BackupSlotChoice.cs AutoDelete.cs AutoDeleteView.cs BatchBackup.cs BatchRestore.cs GamePaths.cs BackupList.cs ManualOrder.cs ManualOrderView.cs RouteOrder.cs AliasSearch.cs Properties\AssemblyInfo.cs Properties\Resources.cs
if errorlevel 1 goto fail
"%CSC%" /nologo /noconfig /codepage:65001 /target:exe /r:System.dll /r:System.Core.dll /r:bin\Release\WukongSingle.exe /out:bin\Release\Regression.exe Tests\Regression.cs
if errorlevel 1 goto fail
bin\Release\Regression.exe
if errorlevel 1 goto fail
"%CSC%" /nologo /noconfig /codepage:65001 /target:exe /r:System.dll /r:System.Core.dll /r:bin\Release\WukongSingle.exe /out:bin\Release\AliasTests.exe Tests\AliasTests.cs
if errorlevel 1 goto fail
bin\Release\AliasTests.exe "..\SearchNames.tsv"
if errorlevel 1 goto fail
"%CSC%" /nologo /noconfig /codepage:65001 /target:exe /r:System.dll /r:System.Core.dll /r:bin\Release\WukongSingle.exe /out:bin\Release\SearchScale.exe Tests\SearchScale.cs
if errorlevel 1 goto fail
bin\Release\SearchScale.exe
if errorlevel 1 goto fail
"%CSC%" /nologo /noconfig /codepage:65001 /target:exe /r:System.dll /r:System.Core.dll /r:bin\Release\WukongSingle.exe /out:bin\Release\RouteMix.exe Tests\RouteMix.cs
if errorlevel 1 goto fail
bin\Release\RouteMix.exe
if errorlevel 1 goto fail
echo Built and tested: bin\Release\WukongSingle.exe
popd
exit /b 0
:fail
echo Build or test failed.
popd
exit /b 1
