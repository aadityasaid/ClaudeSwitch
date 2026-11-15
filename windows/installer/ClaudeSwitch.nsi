; Claude Switch - Windows installer (per user, no admin rights needed).
; Built by ../../build.sh with:
;   makensis -DVERSION=2.1.0 -DAPPDIR=<folder with ClaudeSwitch.exe>
;            -DKIROCCDIR=<folder with kirocc-amd64.exe, kirocc-arm64.exe, kirocc-LICENSE.txt>
;            -DICON=<ClaudeSwitch.ico> -DOUTFILE=<ClaudeSwitchSetup.exe> ClaudeSwitch.nsi

Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"

!ifndef VERSION
  !define VERSION "0.0.0"
!endif
!define APPNAME   "Claude Switch"
!define EXENAME   "ClaudeSwitch.exe"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClaudeSwitch"
!define RUNKEY    "Software\Microsoft\Windows\CurrentVersion\Run"

Name "${APPNAME}"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\ClaudeSwitch"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "${APPNAME} ${VERSION}"

VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName"     "${APPNAME}"
VIAddVersionKey "FileDescription" "${APPNAME} Setup"
VIAddVersionKey "FileVersion"     "${VERSION}"
VIAddVersionKey "ProductVersion"  "${VERSION}"
VIAddVersionKey "CompanyName"     "Innoctive"
VIAddVersionKey "LegalCopyright"  ""

; ----------------------------------------------------------------- pages
!define MUI_ICON   "${ICON}"
!define MUI_UNICON "${ICON}"
!define MUI_ABORTWARNING

!define MUI_WELCOMEPAGE_TITLE "Install ${APPNAME}"
!define MUI_WELCOMEPAGE_TEXT "${APPNAME} switches Claude Code between your normal Claude account and your Kiro API key - one click from the system tray.$\r$\n$\r$\nIt installs for your Windows user only. No admin rights are needed.$\r$\n$\r$\nClick Install to continue."
!define MUI_FINISHPAGE_TITLE "${APPNAME} is installed"
!define MUI_FINISHPAGE_TEXT "${APPNAME} runs in the system tray, next to the clock (click the ^ arrow if you don't see its icon).$\r$\n$\r$\nThe first time, a small window asks for your Kiro API key."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXENAME}"
!define MUI_FINISHPAGE_RUN_TEXT "Start ${APPNAME} now"

!define MUI_PAGE_CUSTOMFUNCTION_SHOW WelcomeShow
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

Function WelcomeShow
  ; The welcome page's Next button installs straight away.
  GetDlgItem $0 $HWNDPARENT 1
  SendMessage $0 ${WM_SETTEXT} 0 "STR:&Install"
FunctionEnd

; ----------------------------------------------------------------- install
Section "Install"
  ; Close a running copy (upgrade) - its files would be locked otherwise.
  nsExec::Exec 'taskkill /f /im ${EXENAME}'
  nsExec::Exec 'taskkill /f /im kirocc.exe'
  Sleep 800

  SetOutPath "$INSTDIR"
  File "${APPDIR}\${EXENAME}"
  File "/oname=ClaudeSwitch.ico" "${ICON}"
  File "${KIROCCDIR}\kirocc-LICENSE.txt"
  ${If} ${IsNativeARM64}
    File "/oname=kirocc.exe" "${KIROCCDIR}\kirocc-arm64.exe"
  ${Else}
    File "/oname=kirocc.exe" "${KIROCCDIR}\kirocc-amd64.exe"
  ${EndIf}

  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateShortcut "$SMPROGRAMS\${APPNAME}.lnk" "$INSTDIR\${EXENAME}" "" "$INSTDIR\ClaudeSwitch.ico"
  CreateShortcut "$DESKTOP\${APPNAME}.lnk"    "$INSTDIR\${EXENAME}" "" "$INSTDIR\ClaudeSwitch.ico"

  ; Settings > Apps entry
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegStr   HKCU "${UNINSTKEY}" "DisplayName"          "${APPNAME}"
  WriteRegStr   HKCU "${UNINSTKEY}" "DisplayVersion"       "${VERSION}"
  WriteRegStr   HKCU "${UNINSTKEY}" "Publisher"            "Innoctive"
  WriteRegStr   HKCU "${UNINSTKEY}" "DisplayIcon"          "$INSTDIR\ClaudeSwitch.ico"
  WriteRegStr   HKCU "${UNINSTKEY}" "InstallLocation"      "$INSTDIR"
  WriteRegStr   HKCU "${UNINSTKEY}" "UninstallString"      '"$INSTDIR\Uninstall.exe"'
  WriteRegStr   HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize"        $0
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify"             1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair"             1
SectionEnd

; ----------------------------------------------------------------- uninstall
Section "Uninstall"
  ; Stop the tray app first (so its watchdog doesn't restart kirocc),
  ; then switch Claude Code back to normal and stop kirocc.
  nsExec::Exec 'taskkill /f /im ${EXENAME}'
  Sleep 500
  ExecWait '"$INSTDIR\${EXENAME}" --cleanup'
  nsExec::Exec 'taskkill /f /im kirocc.exe'
  Sleep 500

  DeleteRegValue HKCU "${RUNKEY}" "ClaudeSwitch"
  Delete "$SMPROGRAMS\${APPNAME}.lnk"
  Delete "$DESKTOP\${APPNAME}.lnk"
  RMDir /r "$INSTDIR"   ; app, saved key and logs
  DeleteRegKey HKCU "${UNINSTKEY}"
SectionEnd
