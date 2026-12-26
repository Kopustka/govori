; Маленькое обновление: только файлы самой программы. Подходит, пока не менялись .NET и библиотеки.
Target amd64-unicode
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
  ExecWait '"$INSTDIR\Govori.exe" --quit'
  StrCpy $0 0
  wait:                                  ; ждём, пока программа отпустит файл
    ClearErrors
    FileOpen $1 "$INSTDIR\Govori.dll" a
    IfErrors 0 free
    IntOp $0 $0 + 1
    Sleep 250
    IntCmp $0 40 0 wait
    MessageBox MB_OK|MB_ICONEXCLAMATION "Не удалось закрыть Говори. Закройте её через значок возле часов и запустите обновление ещё раз." /SD IDOK
    SetErrorLevel 3
    Quit
  free:
  FileClose $1
  SetOutPath "$INSTDIR"
  File "dist/app/Govori.*"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Govori" "DisplayVersion" "${VERSION}"
  Exec '"$INSTDIR\Govori.exe" --settings'
SectionEnd
