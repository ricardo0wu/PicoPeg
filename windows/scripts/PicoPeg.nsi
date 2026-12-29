; build-installer.py supplies the version, size, ZIP payload and uninstall manifest.
Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
SetCompressorDictSize 32
Name "PicoPeg ${VERSION}"
OutFile "PicoPeg-v${VERSION}-Windows-x64-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\PicoPeg"
BrandingText "PicoPeg  •  Windows x64"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "PicoPeg"
VIAddVersionKey "FileDescription" "PicoPeg Setup (Windows x64)"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "PicoPeg contributors"
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"
!define UninstKey "Software\Microsoft\Windows\CurrentVersion\Uninstall\PicoPeg-x64"
!define MUI_ICON "PicoPeg.ico"
!define MUI_UNICON "PicoPeg.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TEXT "$(Welcome)"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\PicoPeg.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "SimpChinese"
LangString Welcome ${LANG_ENGLISH} "This wizard installs PicoPeg for your Windows account and creates a Start menu shortcut.$\r$\n$\r$\nQuit any running copy from the system tray first. Use a new folder or your previous PicoPeg installation folder.$\r$\n$\r$\nScreen recording requires the Microsoft Visual C++ x64 runtime, available separately."
LangString Welcome ${LANG_SIMPCHINESE} "安装程序将为当前 Windows 用户安装 PicoPeg 小木夹，并创建开始菜单快捷方式。$\r$\n$\r$\n请先从系统托盘退出正在运行的 PicoPeg，再选择新文件夹或原安装目录。$\r$\n$\r$\n录屏需要 Microsoft Visual C++ x64 运行库，需另行安装。"
LangString Occupied ${LANG_ENGLISH} "This folder contains other files. Select an empty folder for PicoPeg."
LangString Occupied ${LANG_SIMPCHINESE} "目标文件夹中已有其他文件，请选择空文件夹安装 PicoPeg。"
LangString Failed ${LANG_ENGLISH} "Setup could not complete. Quit PicoPeg and check that your installation folder is writable."
LangString Failed ${LANG_SIMPCHINESE} "未能完成安装。请退出 PicoPeg，并检查安装目录是否可写。"
LangString Need64 ${LANG_ENGLISH} "PicoPeg requires a 64-bit version of Windows."
LangString Need64 ${LANG_SIMPCHINESE} "PicoPeg 需要 64 位 Windows。"
Var SkipIntegration
Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "$(Need64)" /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/NOINTEGRATION" $1
  IfErrors normal
  StrCpy $SkipIntegration 1
  normal:
FunctionEnd
Section
  SetShellVarContext current
  IfFileExists "$INSTDIR\.picopeg-install-v1" owned
  IfFileExists "$INSTDIR\*.*" occupied owned
  occupied:
    MessageBox MB_ICONSTOP "$(Occupied)" /SD IDOK
    SetErrorLevel 2
    Abort
  owned:
  ClearErrors
  SetOutPath "$INSTDIR"
  IfErrors failed
  FileOpen $0 "$INSTDIR\.picopeg-install-v1" w
  IfErrors failed
  FileWrite $0 "PicoPeg ${VERSION} Windows x64"
  FileClose $0
  SetOverwrite on
  File /r "payload/*"
  IfErrors failed
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  IfErrors failed
  StrCmp $SkipIntegration 1 done
  SetOutPath "$INSTDIR"
  CreateShortcut "$SMPROGRAMS\PicoPeg.lnk" "$INSTDIR\PicoPeg.exe" "" "$INSTDIR\PicoPeg.exe" 0
  IfErrors failed
  SetRegView 64
  WriteRegStr HKCU "${UninstKey}" "DisplayName" "PicoPeg (x64)"
  WriteRegStr HKCU "${UninstKey}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UninstKey}" "DisplayIcon" "$INSTDIR\PicoPeg.exe"
  WriteRegStr HKCU "${UninstKey}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UninstKey}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UninstKey}" "URLInfoAbout" "https://github.com/ricardo0wu/PicoPeg"
  WriteRegDWORD HKCU "${UninstKey}" "NoModify" 1
  WriteRegDWORD HKCU "${UninstKey}" "NoRepair" 1
  WriteRegDWORD HKCU "${UninstKey}" "EstimatedSize" ${SIZE_KB}
  IfErrors failed
  Goto done
  failed:
    MessageBox MB_ICONSTOP "$(Failed)" /SD IDOK
    SetErrorLevel 3
    Abort
  done:
SectionEnd
Section "Uninstall"
  SetShellVarContext current
  IfFileExists "$INSTDIR\.picopeg-install-v1" +3
    SetErrorLevel 2
    Abort
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/NOINTEGRATION" $1
  IfErrors integrate
  Goto removefiles
  integrate:
    SetRegView 64
    ReadRegStr $0 HKCU "${UninstKey}" "InstallLocation"
    StrCmp $0 "$INSTDIR" 0 removefiles
    Delete "$SMPROGRAMS\PicoPeg.lnk"
    DeleteRegKey HKCU "${UninstKey}"
    ; LoginStartup.cs shares the original Run value across upgrades.
    ReadRegStr $1 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "ScreenMark"
    StrCmp $1 '"$INSTDIR\PicoPeg.exe"' 0 removefiles
    DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "ScreenMark"
  removefiles:
    !include "remove-files.nsh"
    Delete "$INSTDIR\.picopeg-install-v1"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
SectionEnd
