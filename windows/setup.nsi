Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
Name "Cloud Simulator 2.2.0"
OutFile "CloudSimulator-Setup-2.2.0-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\CloudSimulator"
RequestExecutionLevel user
ShowInstDetails show
!define MUI_WELCOMEPAGE_TITLE "Cloud Simulator for Windows x64"
!define MUI_WELCOMEPAGE_TEXT "Setup checks your local copy of QEMU. If it is complete and compatible, setup will reuse it.$\r$\n$\r$\nA first installation or repair requires internet access, about 192 MiB of downloads and 500 MiB of disk space."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\CloudSimulator.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\CloudSimulator"
Function .onInit
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "CloudSimulatorManager") p .r0'
  ${If} $0 != 0
    MessageBox MB_OK "Close Cloud Simulator before updating."
    Abort
  ${EndIf}
  ${IfNot} ${RunningX64}
    MessageBox MB_OK "Windows x64 is required."
    Abort
  ${EndIf}
FunctionEnd
Section
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File Fetch.exe
  DetailPrint "Checking local QEMU files..."
  IfFileExists "$INSTDIR\runtime\qemu-system-x86_64.exe" 0 fetch
  nsExec::ExecToLog '"$PLUGINSDIR\Fetch.exe" --verify "$INSTDIR\runtime"'
  Pop $0
  StrCmp $0 0 reuse fetch
  reuse:
  DetailPrint "Compatible QEMU found. Skipping download."
  Goto installed
  fetch:
  DetailPrint "No compatible copy found. Downloading and verifying QEMU..."
  nsExec::ExecToLog '"$PLUGINSDIR\Fetch.exe"'
  Pop $0
  StrCmp $0 0 ok
  MessageBox MB_ICONSTOP "Could not prepare QEMU. Check your connection and the installation details."
  Abort
  ok:
  SetOutPath "$INSTDIR"
  CreateDirectory "$INSTDIR\runtime"
  ClearErrors
  CopyFiles /SILENT "$PLUGINSDIR\runtime\*.*" "$INSTDIR\runtime"
  IfErrors failed
  nsExec::ExecToLog '"$PLUGINSDIR\Fetch.exe" --verify "$INSTDIR\runtime"'
  Pop $0
  StrCmp $0 0 installed failed
  failed:
  Abort "Could not copy QEMU files."
  installed:
  SetOutPath "$INSTDIR"
  File ApplyUpdate.exe
  File CloudSimulator.exe
  File cloudctl.exe
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "Cloud Simulator"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "2.2.0"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  CreateShortcut "$SMPROGRAMS\Cloud Simulator.lnk" "$INSTDIR\CloudSimulator.exe"
SectionEnd
Section "Uninstall"
  Delete "$SMPROGRAMS\Cloud Simulator.lnk"
  Delete "$INSTDIR\CloudSimulator.exe"
  Delete "$INSTDIR\cloudctl.exe"
  Delete "$INSTDIR\ApplyUpdate.exe"
  Delete "$INSTDIR\CloudSimulator.exe.bak"
  Delete "$INSTDIR\pending.bin"
  Delete "$INSTDIR\pending.bin.tmp"
  Delete "$INSTDIR\CloudSimulator.exe.new"
  Delete "$INSTDIR\Uninstall.exe"
  !include "runtime-files.nsh"
  RMDir "$INSTDIR\runtime"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${KEY}"
SectionEnd
