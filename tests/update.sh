# Автообновление. update.sh папка_с_новой_версией версия [bad]; текущая версия ставится из /dist/Govori-Setup.exe. С REAL=1 обновляется с настоящего GitHub.
rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; . /w/init.sh; export WINEDLLOVERRIDES="winedbg.exe="; openbox >/dev/null 2>&1 &
sleep 1; R="$(dirname "$(dirname "$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori | head -1)")")"; D="$R/Local/Programs/Govori"; C="$R/Roaming/Govori"
rm -rf "$D" "$C"/*; wine "${SETUP:-Z:\\dist\\Govori-Setup.exe}" /S; cd "$D"; cp Govori.dll /tmp/before.dll
echo '{"TrailingSpace": false}' > "$C/settings.json"; echo '[{"Time":"2026-12-26T10:00:00","Text":"старая запись","App":"x"}]' > "$C/history.json"
[ -n "$REAL" ] || { python3 /w/update_server.py "$@" > /tmp/srv.txt 2>&1 & export GOVORI_UPDATE_URL=http://127.0.0.1:8098/; }
v(){ grep -a '"DisplayVersion"' "$WINEPREFIX/user.reg" | tail -1; }
(wine Govori.exe --background >/dev/null 2>&1 &)
for i in $(seq ${WAIT:-28}); do sleep 1; pgrep -f 'Govori.exe --updated' >/dev/null && { echo "новая версия запущена на $i с"; break; }; done; sleep 4
cmp -s Govori.dll /tmp/before.dll && echo "файлы прежние" || echo "файлы обновлены"
echo "процессы: старый $(pgrep -fc 'Govori.exe --background'), новый $(pgrep -fc 'Govori.exe --updated')"; grep -o '"UpdateTried.*' "$C/settings.json"; grep -c 'старая запись' "$C/history.json"; ls "$C/update" 2>/dev/null
wine Govori.exe --settings >/dev/null 2>&1; sleep 2.5; xdotool mousemove 513 452 click 1; sleep .8; import -window root -crop 780x600+410+200 /p/upd.png
cat /tmp/srv.txt 2>/dev/null; cut -c1-200 "$C/log.txt" 2>/dev/null | head -6; wineserver -w & sleep 1; v
