; Маленькое обновление: только файлы самой программы. Подходит, пока не менялись .NET и библиотеки.
Target amd64-unicode
!include WordFunc.nsh
!include quit.nsh
!ifndef VERSION
  !error "Запускайте через build.sh"
!endif
Name "Говори ${VERSION}"
OutFile "dist/Govori-Patch-${VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\Govori"
RequestExecutionLevel user
SetCompressor /SOLID lzma
ManifestDPIAware true
Icon "src/Assets/app.ico"
LoadLanguageFile "${NSISDIR}/Contrib/Language files/Russian.nlf"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Говори"
VIAddVersionKey "FileDescription" "Обновление Говори"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" ""
Page instfiles
AutoCloseWindow true

Section
  IfFileExists "$INSTDIR\Govori.exe" found
    MessageBox MB_OK|MB_ICONEXCLAMATION "Говори не установлена. Сначала запустите Govori-Setup.exe." /SD IDOK
    SetErrorLevel 2
    Quit
  found:
  ReadRegStr $2 HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Govori" "DisplayVersion"
  ${VersionCompare} "$2" "${BASE}" $3
  StrCmp $3 2 0 fits                     ; установленная версия старше, чем библиотеки, на которые рассчитан патч
    MessageBox MB_OK|MB_ICONEXCLAMATION "Для этой версии нужен полный установщик Govori-Setup.exe." /SD IDOK
    SetErrorLevel 4
    Quit
  fits:
  !insertmacro QUIT
  SetOutPath "$INSTDIR"
  File "dist/app/Govori.*"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Govori" "DisplayVersion" "${VERSION}"
  StrCmp $R9 "" 0 +2
    StrCpy $R9 "--settings"
  Exec '"$INSTDIR\Govori.exe" $R9'
SectionEnd
