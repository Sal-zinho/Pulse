Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
CRCCheck force
ManifestDPIAware true

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "Sections.nsh"
!include "FileFunc.nsh"
!include "WinVer.nsh"
!include "x64.nsh"

!define PULSE_VERSION "1.2.2"
!define REGKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Pulse.Desktop"
!define DESKTOP_LINK "$DESKTOP\Pulse.lnk"
!define MENU_LINK "$SMPROGRAMS\Pulse\Pulse.lnk"

Name "Pulse"
BrandingText "Pulse ${PULSE_VERSION}"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\Pulse"
InstallDirRegKey HKCU "${REGKEY}" "InstallLocation"
; Let the directory page accept a drive root so CheckDestination can
; normalize it to a safe C:\Pulse-style child folder.
AllowRootDirInstall true
ShowInstDetails show
ShowUninstDetails show

VIProductVersion "${PULSE_VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "Pulse"
VIAddVersionKey /LANG=1033 "FileDescription" "Pulse Setup"
VIAddVersionKey /LANG=1033 "ProductVersion" "${PULSE_VERSION}"
VIAddVersionKey /LANG=1033 "FileVersion" "${PULSE_VERSION}"
VIAddVersionKey /LANG=1033 "CompanyName" "Pulse"
VIAddVersionKey /LANG=1033 "LegalCopyright" "Pulse"

!define MUI_ICON "${ICON}"
!define MUI_UNICON "${ICON}"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\Pulse.exe"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!define MUI_FINISHPAGE_RUN_TEXT "$(RunPulse)"
!insertmacro MUI_PAGE_WELCOME
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE DirectoryLeave
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "$(UninstallExplanation)"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"
!insertmacro MUI_LANGUAGE "English"

LangString MainName ${LANG_PORTUGUESEBR} "Pulse (obrigatório)"
LangString MainName ${LANG_ENGLISH} "Pulse (required)"
LangString StartName ${LANG_PORTUGUESEBR} "Atalho no Menu Iniciar"
LangString StartName ${LANG_ENGLISH} "Start menu shortcut"
LangString DesktopName ${LANG_PORTUGUESEBR} "Atalho na área de trabalho"
LangString DesktopName ${LANG_ENGLISH} "Desktop shortcut"
LangString RunPulse ${LANG_PORTUGUESEBR} "Abrir o Pulse"
LangString RunPulse ${LANG_ENGLISH} "Launch Pulse"
LangString OnlyWinX64 ${LANG_PORTUGUESEBR} "O Pulse requer Windows 10 ou 11 de 64 bits."
LangString OnlyWinX64 ${LANG_ENGLISH} "Pulse requires 64-bit Windows 10 or 11."
LangString ClosePulse ${LANG_PORTUGUESEBR} "Use Sair do Pulse no menu da bandeja do Windows e tente novamente."
LangString ClosePulse ${LANG_ENGLISH} "Choose Exit Pulse from the notification-area menu and try again."
LangString FolderOwned ${LANG_PORTUGUESEBR} "Existe uma instalação do Pulse em outra pasta. Desinstale-a pelas Configurações do Windows antes de mudar o local."
LangString FolderOwned ${LANG_ENGLISH} "Pulse is installed in a different folder. Uninstall it in Windows Settings before changing the location."
LangString FileConflict ${LANG_PORTUGUESEBR} "Esta pasta já contém um arquivo com nome usado pelo Pulse. Selecione outra pasta para preservar esses arquivos."
LangString FileConflict ${LANG_ENGLISH} "This folder contains a file with a name used by Pulse. Select another folder to preserve your files."
LangString InvalidFolder ${LANG_PORTUGUESEBR} "Escolha uma pasta válida em uma unidade local para instalar o Pulse."
LangString InvalidFolder ${LANG_ENGLISH} "Choose a valid folder on a local drive to install Pulse."
LangString CopyFailed ${LANG_PORTUGUESEBR} "A instalação não pôde gravar todos os arquivos. Confira a permissão e o espaço disponível e feche o Pulse se estiver em execução."
LangString CopyFailed ${LANG_ENGLISH} "Setup could not write all files. Check permissions and free space and close Pulse if it is running."
LangString RecoverFailed ${LANG_PORTUGUESEBR} "Alguns arquivos anteriores ficaram nesta pasta para recuperação:"
LangString RecoverFailed ${LANG_ENGLISH} "Some previous files remain in this folder for recovery:"
LangString ShortcutFailed ${LANG_PORTUGUESEBR} "O Pulse foi instalado. Pelo menos um atalho não pôde ser criado ou atualizado."
LangString ShortcutFailed ${LANG_ENGLISH} "Pulse was installed. At least one shortcut could not be created or updated."
LangString UninstallExplanation ${LANG_PORTUGUESEBR} "O assistente remove os arquivos e atalhos instalados. As preferências, o histórico e os relatórios permanecem. Para voltar aos ajustes anteriores do Windows, use Histórico e reversão no Pulse antes de desinstalar."
LangString UninstallExplanation ${LANG_ENGLISH} "Setup removes the installed files and shortcuts. Preferences, history and reports are kept. To undo Windows tweaks, use History & restore in Pulse before uninstalling."
LangString WrongUninstallFolder ${LANG_PORTUGUESEBR} "O Windows não registrou esta pasta como a instalação atual do Pulse."
LangString WrongUninstallFolder ${LANG_ENGLISH} "Windows does not list this folder as the active Pulse installation."
LangString RemoveFailed ${LANG_PORTUGUESEBR} "Um arquivo do Pulse ainda está em uso ou protegido. Feche o Pulse e tente desinstalar novamente."
LangString RemoveFailed ${LANG_ENGLISH} "A Pulse file is in use or protected. Close Pulse and try uninstalling again."

Var PreviousDir
Var Stage
Var PreviousVersion
Var RestoreFailed
Var InstallProblem
Var LinkProblem

!macro ForPayload Action
  !insertmacro ${Action} "Pulse.exe"
  !insertmacro ${Action} "PresentMon.exe"
  !insertmacro ${Action} "PresentMon-LICENSE.txt"
  !insertmacro ${Action} "LEIA-ME.md"
  !insertmacro ${Action} "README.en.md"
  !insertmacro ${Action} "Uninstall.exe"
!macroend

!macro RejectConflict Name
  ${If} ${FileExists} "$INSTDIR\${Name}"
    StrCpy $InstallProblem "$(FileConflict)"
    Return
  ${EndIf}
!macroend

Function CheckDestination
  StrCpy $InstallProblem ""
  GetFullPathName $INSTDIR "$INSTDIR"
  ${GetRoot} "$INSTDIR" $0
  ${If} $0 == ""
    StrCpy $InstallProblem "$(InvalidFolder)"
    Return
  ${EndIf}
  ; A drive root is not a suitable application folder. Keep the user's
  ; selection, but place Pulse in a predictable child folder automatically.
  ${If} $INSTDIR == $0
    StrCpy $INSTDIR "$0\Pulse"
  ${OrIf} $INSTDIR == "$0\"
    StrCpy $INSTDIR "$0\Pulse"
  ${EndIf}
  ReadRegStr $PreviousDir HKCU "${REGKEY}" "InstallLocation"
  ${If} $PreviousDir != ""
    GetFullPathName $PreviousDir "$PreviousDir"
    ${If} $PreviousDir != $INSTDIR
    ${AndIf} ${FileExists} "$PreviousDir\Uninstall.exe"
      StrCpy $InstallProblem "$(FolderOwned)"
      Return
    ${EndIf}
  ${EndIf}
  ${If} $PreviousDir != $INSTDIR
    !insertmacro ForPayload RejectConflict
  ${EndIf}
FunctionEnd

Function DirectoryLeave
  Call CheckDestination
  ${If} $InstallProblem != ""
    MessageBox MB_OK|MB_ICONEXCLAMATION "$InstallProblem"
    Abort
  ${EndIf}
FunctionEnd

!macro StopIfRunning
  FindWindow $0 "" "Pulse · Windows Performance"
  ${If} $0 == 0
    FindWindow $0 "" "Pulse · Desempenho do Windows"
  ${EndIf}
  ${If} $0 != 0
    System::Call 'user32::GetWindowThreadProcessId(p r0, *i .r1)'
    System::Call 'kernel32::OpenProcess(i 0x1000, i 0, i r1) p.r3'
    ${If} $3 != 0
      StrCpy $5 ${NSIS_MAX_STRLEN}
      System::Call 'kernel32::QueryFullProcessImageNameW(p r3, i 0, w .r4, *i r5) i.r6'
      System::Call 'kernel32::CloseHandle(p r3)'
      ${If} $6 != 0
      ${AndIf} $4 == "$INSTDIR\Pulse.exe"
        MessageBox MB_OK|MB_ICONEXCLAMATION "$(ClosePulse)" /SD IDOK
        SetErrorLevel 2
        Abort
      ${EndIf}
    ${EndIf}
  ${EndIf}
!macroend

!macro CommitPayload Name
  ${If} ${FileExists} "$INSTDIR\${Name}"
    ClearErrors
    Rename "$INSTDIR\${Name}" "$Stage\previous\${Name}"
    IfErrors core_rollback
  ${EndIf}
  ClearErrors
  Rename "$Stage\${Name}" "$INSTDIR\${Name}"
  IfErrors core_rollback
!macroend

!macro RestorePayload Name
  ; A missing staged file means that this copy was moved into the target.
  ${IfNot} ${FileExists} "$Stage\${Name}"
    Delete "$INSTDIR\${Name}"
  ${EndIf}
  ${If} ${FileExists} "$Stage\previous\${Name}"
    ClearErrors
    Rename "$Stage\previous\${Name}" "$INSTDIR\${Name}"
    ${If} ${Errors}
      StrCpy $RestoreFailed 1
    ${EndIf}
  ${EndIf}
!macroend

!macro CleanPayload Name
  Delete "$Stage\${Name}"
  Delete "$Stage\previous\${Name}"
!macroend

Function CleanStage
  ${If} $Stage == ""
    Return
  ${EndIf}
  SetOutPath "$TEMP"
  !insertmacro ForPayload CleanPayload
  RMDir "$Stage\previous"
  RMDir "$Stage"
FunctionEnd

Section "$(MainName)" SecMain
  SectionIn RO
  !insertmacro StopIfRunning
  Call CheckDestination
  ${If} $InstallProblem != ""
    MessageBox MB_OK|MB_ICONEXCLAMATION "$InstallProblem" /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}

  StrCpy $Stage ""
  ClearErrors
  SetOutPath "$INSTDIR"
  IfErrors core_stage_failed
  ClearErrors
  GetTempFileName $Stage "$INSTDIR"
  IfErrors core_stage_failed
  Delete "$Stage"
  ClearErrors
  CreateDirectory "$Stage\previous"
  IfErrors core_stage_failed
  SetOutPath "$Stage"
  File "${PAYLOAD}\Pulse.exe"
  File "${PAYLOAD}\PresentMon.exe"
  File "${PAYLOAD}\PresentMon-LICENSE.txt"
  File "${PAYLOAD}\LEIA-ME.md"
  File "${PAYLOAD}\README.en.md"
  WriteUninstaller "$Stage\Uninstall.exe"
  IfErrors core_stage_failed

  ReadRegStr $PreviousVersion HKCU "${REGKEY}" "DisplayVersion"
  !insertmacro ForPayload CommitPayload
  ClearErrors
  WriteRegStr HKCU "${REGKEY}" "DisplayName" "Pulse"
  WriteRegStr HKCU "${REGKEY}" "Publisher" "Pulse"
  WriteRegStr HKCU "${REGKEY}" "DisplayIcon" '"$INSTDIR\Pulse.exe",0'
  WriteRegStr HKCU "${REGKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${REGKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${REGKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegStr HKCU "${REGKEY}" "InstallerLanguage" "$LANGUAGE"
  WriteRegDWORD HKCU "${REGKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${REGKEY}" "NoRepair" 1
  SectionGetSize ${SecMain} $0
  WriteRegDWORD HKCU "${REGKEY}" "EstimatedSize" $0
  WriteRegStr HKCU "${REGKEY}" "DisplayVersion" "${PULSE_VERSION}"
  IfErrors core_registration_failed
  Call CleanStage
  Goto core_complete

  core_registration_failed:
    ${If} $PreviousDir == $INSTDIR
      WriteRegStr HKCU "${REGKEY}" "DisplayVersion" "$PreviousVersion"
    ${Else}
      DeleteRegKey HKCU "${REGKEY}"
    ${EndIf}
  core_rollback:
    StrCpy $RestoreFailed 0
    !insertmacro ForPayload RestorePayload
    ${If} $RestoreFailed == 1
      MessageBox MB_OK|MB_ICONEXCLAMATION "$(CopyFailed)$\r$\n$(RecoverFailed)$\r$\n$Stage\previous" /SD IDOK
      SetErrorLevel 4
      Abort
    ${EndIf}
  core_stage_failed:
    Call CleanStage
    RMDir "$INSTDIR"
    MessageBox MB_OK|MB_ICONEXCLAMATION "$(CopyFailed)" /SD IDOK
    SetErrorLevel 4
    Abort
  core_complete:
SectionEnd

Section "$(StartName)" SecMenu
SectionEnd

Section /o "$(DesktopName)" SecDesktop
SectionEnd

!macro ApplyShortcut SectionId RegistryName LinkPath
  ReadRegDWORD $1 HKCU "${REGKEY}" "${RegistryName}"
  ${If} ${SectionIsSelected} ${SectionId}
    ${If} ${FileExists} "${LinkPath}"
    ${AndIf} $1 != 1
      StrCpy $LinkProblem 1
    ${Else}
      ClearErrors
      CreateShortCut "${LinkPath}" "$INSTDIR\Pulse.exe" "" "$INSTDIR\Pulse.exe" 0
      ${If} ${Errors}
        StrCpy $LinkProblem 1
      ${Else}
        WriteRegDWORD HKCU "${REGKEY}" "${RegistryName}" 1
      ${EndIf}
    ${EndIf}
  ${ElseIf} $1 == 1
    Delete "${LinkPath}"
    ${If} ${FileExists} "${LinkPath}"
      StrCpy $LinkProblem 1
    ${Else}
      DeleteRegValue HKCU "${REGKEY}" "${RegistryName}"
    ${EndIf}
  ${EndIf}
!macroend

Section "-Shortcuts"
  SetOutPath "$INSTDIR"
  StrCpy $LinkProblem 0
  ${If} ${SectionIsSelected} ${SecMenu}
    CreateDirectory "$SMPROGRAMS\Pulse"
  ${EndIf}
  !insertmacro ApplyShortcut ${SecMenu} ShortcutStart "${MENU_LINK}"
  !insertmacro ApplyShortcut ${SecDesktop} ShortcutDesktop "${DESKTOP_LINK}"
  RMDir "$SMPROGRAMS\Pulse"
  ${If} $LinkProblem == 1
    MessageBox MB_OK|MB_ICONEXCLAMATION "$(ShortcutFailed)" /SD IDOK
  ${EndIf}
SectionEnd

Function .onInit
  SetRegView 64
  SetShellVarContext current
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "$(OnlyWinX64)" /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "$(OnlyWinX64)" /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  !insertmacro MUI_LANGDLL_DISPLAY
  ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
  ${If} $0 != ""
    ReadRegDWORD $1 HKCU "${REGKEY}" "ShortcutStart"
    ${If} $1 != 1
      !insertmacro UnselectSection ${SecMenu}
    ${EndIf}
    ReadRegDWORD $1 HKCU "${REGKEY}" "ShortcutDesktop"
    ${If} $1 == 1
      !insertmacro SelectSection ${SecDesktop}
    ${EndIf}
  ${EndIf}
FunctionEnd

Function un.onInit
  SetRegView 64
  SetShellVarContext current
  ReadRegStr $0 HKCU "${REGKEY}" "InstallerLanguage"
  ${If} $0 != ""
    StrCpy $LANGUAGE $0
  ${EndIf}
  GetFullPathName $INSTDIR "$INSTDIR"
  ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
  ${If} $0 != ""
    GetFullPathName $0 "$0"
  ${EndIf}
  ${If} $0 != $INSTDIR
    MessageBox MB_OK|MB_ICONEXCLAMATION "$(WrongUninstallFolder)" /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
FunctionEnd

!macro DeleteInstalled Name
  Delete "$INSTDIR\${Name}"
  IfFileExists "$INSTDIR\${Name}" uninstall_failed
!macroend

Section "Uninstall"
  !insertmacro StopIfRunning
  SetOutPath "$TEMP"
  !insertmacro DeleteInstalled "Pulse.exe"
  !insertmacro DeleteInstalled "PresentMon.exe"
  !insertmacro DeleteInstalled "PresentMon-LICENSE.txt"
  !insertmacro DeleteInstalled "LEIA-ME.md"
  !insertmacro DeleteInstalled "README.en.md"
  ReadRegDWORD $1 HKCU "${REGKEY}" "ShortcutStart"
  ${If} $1 == 1
    Delete "${MENU_LINK}"
    IfFileExists "${MENU_LINK}" uninstall_failed
    RMDir "$SMPROGRAMS\Pulse"
  ${EndIf}
  ReadRegDWORD $1 HKCU "${REGKEY}" "ShortcutDesktop"
  ${If} $1 == 1
    Delete "${DESKTOP_LINK}"
    IfFileExists "${DESKTOP_LINK}" uninstall_failed
  ${EndIf}
  !insertmacro DeleteInstalled "Uninstall.exe"
  DeleteRegKey HKCU "${REGKEY}"
  RMDir "$INSTDIR"
  Goto uninstall_complete
  uninstall_failed:
    MessageBox MB_OK|MB_ICONEXCLAMATION "$(RemoveFailed)" /SD IDOK
    SetErrorLevel 5
    Abort
  uninstall_complete:
SectionEnd

