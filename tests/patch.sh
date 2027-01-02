# Обновление патчем поверх запущенной старой версии: /w/old.exe, /w/patch.exe
rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; . /w/init.sh; export WINEDLLOVERRIDES="winedbg.exe="
R="$(dirname "$(dirname "$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori | head -1)")")"; D="$R/Local/Programs/Govori"
rm -rf "$D"; timeout 10 wine 'Z:\w\patch.exe' /S; echo "без программы: код $? (ждём 2)"
wine 'Z:\w\old.exe' /S; cd "$D"; sha256sum Govori.dll
echo '{"TrailingSpace": false}' > "$R/Roaming/Govori/settings.json"; echo '[{"Time":"2026-12-26T10:00:00","Text":"старая запись","App":"x"}]' > "$R/Roaming/Govori/history.json"
(wine Govori.exe --background >/dev/null 2>&1 &); sleep 5; echo "запущена до: $(pgrep -fc 'Govori.exe --background')"
wine 'Z:\w\patch.exe' /S; echo "патч: код $?"; sleep 5
sha256sum Govori.dll /dist/app/Govori.dll; echo "старая: $(pgrep -fc 'Govori.exe --background'), новая: $(pgrep -fc 'Govori.exe --settings')"
import -window root /w/patched.png; cat "$R"/Roaming/Govori/{settings,history}.json
