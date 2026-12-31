# Первая диктовка сразу после запуска: короткое нажатие, затем удержание. cold.sh КАТАЛОГ СКОЛЬКО_РАЗ
rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; . /w/init.sh; export WINEDLLOVERRIDES="winedbg.exe="
pulseaudio --start --exit-idle-time=-1 --daemonize 2>/dev/null; sleep 1; pactl load-module module-null-sink sink_name=mic >/dev/null; pactl set-default-source mic.monitor
openbox >/dev/null 2>&1 &
D="$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori | head -1)"; cd /p/drive_c
(wine notepad >/dev/null 2>&1 &); sleep 4   # Wine видит глобальные клавиши, только когда открыто его окно
for n in $(seq $2); do rm -f "$D"/*; (wine "Z:$1\\Govori.exe" --background >/dev/null 2>&1 &); sleep 5
  xdotool search --name otepad windowactivate --sync; xdotool key ctrl+shift+space; sleep .8; paplay -d mic /b/audio/mix/7_enAnd.wav; xdotool key Return; sleep 2.5
  a=$(grep -c '"Text"' "$D/history.json" 2>/dev/null)
  xdotool keydown ctrl keydown shift keydown space; sleep .5; paplay -d mic /b/audio/mix/7_enAnd.wav; xdotool keyup space keyup shift keyup ctrl; sleep 2.5
  echo "запуск $n: нажатие ${a:-0}, всего $(grep -c '"Text"' "$D/history.json" 2>/dev/null) (ждём 1 и 2)"; wine "Z:$1\\Govori.exe" --quit; sleep 1; done
grep Text "$D/history.json"
