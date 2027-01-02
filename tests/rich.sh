# Оформление: в программу уходит HTML и чистый текст, буфер возвращается
rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; . /w/init.sh; openbox >/dev/null 2>&1 &
sleep 1; D="$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori | head -1)"; cd /p/drive_c; rm -f "$D"/* rich.txt*
echo '{"TrailingSpace": false}' > "$D/settings.json"
echo '[{"Time":"2027-01-01T10:00:00","Text":"Тема\n\nСрок пятница.\n\n1. Раз\n2. A & B","Raw":"ну раз","Rich":"## Тема\n\nСрок **пятница**.\n\n1. Раз\n2. A & B","App":"x"}]' > "$D/history.json"
(wine 'Z:\slow\slow.exe' text 0 'C:\rich.txt' >/dev/null 2>&1 &); sleep 4; (wine 'Z:\new\Govori.exe' --background >/dev/null 2>&1 &); sleep 5
xdotool search --name slowbox windowactivate --sync; wine 'Z:\new\Govori.exe' --paste-last >/dev/null 2>&1; sleep 11
echo "--- вставка"; cat rich.txt; echo "--- поле"; cat rich.txt.txt
wine 'Z:\new\Govori.exe' --copy-last >/dev/null 2>&1; sleep 1; xdotool search --name slowbox windowactivate --sync; xdotool key ctrl+v; sleep 1; echo; echo "--- скопировать и Ctrl+V"; tail -n +3 rich.txt | grep -a 'Fragment-->'
echo "--- журнал"; cat "$D/log.txt" 2>/dev/null | head -5
