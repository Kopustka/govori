Target amd64-unicode
!include MUI2.nsh
!include quit.nsh
Name "Говори"
OutFile "dist/Govori-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\Govori"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 64
ManifestDPIAware true
!define MUI_ICON "src/Assets/app.ico"
!define MUI_UNICON "src/Assets/app.ico"
!define UN "Software\Microsoft\Windows\CurrentVersion\Uninstall\Govori"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Говори"
VIAddVersionKey "FileDescription" "Установка Говори"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" ""
!define MUI_FINISHPAGE_RUN "$INSTDIR\Govori.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Запустить Говори"
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

Section
  ; Обновление поверх: просим работающую программу закрыться
  IfFileExists "$INSTDIR\Govori.exe" 0 fresh
    !insertmacro QUIT
  fresh:
  SetOutPath "$INSTDIR"
  File /r "dist/app/*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\Говори.lnk" "$INSTDIR\Govori.exe"
  WriteRegStr HKCU "${UN}" "DisplayName" "Говори"
  WriteRegStr HKCU "${UN}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UN}" "DisplayIcon" "$INSTDIR\Govori.exe"
  WriteRegStr HKCU "${UN}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UN}" "NoModify" 1
  WriteRegDWORD HKCU "${UN}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UN}" "EstimatedSize" $0
  StrCmp $R9 "" +2
    Exec '"$INSTDIR\Govori.exe" $R9'
SectionEnd

Section Uninstall
  ExecWait '"$INSTDIR\Govori.exe" --quit'
  Sleep 1500
  Delete "$SMPROGRAMS\Говори.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "Govori"
  DeleteRegKey HKCU "${UN}"
  RMDir /r "$INSTDIR"
  SetShellVarContext all
  RMDir /r "$APPDATA\Govori"          ; модель в ProgramData
  SetShellVarContext current
  MessageBox MB_YESNO|MB_ICONQUESTION "Удалить также историю и настройки?" /SD IDNO IDNO +2
    RMDir /r "$APPDATA\Govori"
SectionEnd
