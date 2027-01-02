!include FileFunc.nsh
; Закрыть работающую программу и дождаться, пока она отпустит файлы.
; $R9: команда из /UPDATE=..., с которой программа откроется снова. Пусто, если запустили вручную.
!macro QUIT
  ${GetParameters} $R8
  ClearErrors
  ${GetOptions} $R8 "/UPDATE=" $R9
  ExecWait '"$INSTDIR\Govori.exe" --quit'
  StrCpy $0 0
  wait:
    ClearErrors
    FileOpen $1 "$INSTDIR\Govori.dll" a
    IfErrors 0 free
    IntOp $0 $0 + 1
    Sleep 250
    IntCmp $0 40 0 wait
    MessageBox MB_OK|MB_ICONEXCLAMATION "Не удалось закрыть Говори. Закройте её через значок возле часов и запустите обновление ещё раз." /SD IDOK
    StrCmp $R9 "" +2
      Exec '"$INSTDIR\Govori.exe" $R9'   ; обновление не вышло, но программа должна остаться под рукой
    SetErrorLevel 3
    Quit
  free:
  FileClose $1
!macroend
