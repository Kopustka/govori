# Причёсывание с подставным Groq, а с REAL=файл_с_ключом с настоящим. polish.sh ui | ok 429 | slow chatty   (ui: ключ вводится в окне настроек)
rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; . /w/init.sh; export WINEDLLOVERRIDES="winedbg.exe="
pulseaudio --start --exit-idle-time=-1 --daemonize 2>/dev/null; sleep 1; pactl load-module module-null-sink sink_name=mic >/dev/null; pactl set-default-source mic.monitor
openbox >/dev/null 2>&1 & echo ok > /tmp/mode; python3 /w/groq_mock.py > /tmp/mock.txt 2>&1 &
D="$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori | head -1)"; cd /p/drive_c; rm -f "$D"/*
[ -n "$REAL" ] && echo '{"TrailingSpace": false}' > "$D/settings.json" || echo '{"PolishUrl": "http://127.0.0.1:8099", "TrailingSpace": false}' > "$D/settings.json"
(wine 'Z:\new\Govori.exe' >/dev/null 2>&1 &); sleep 5
xdotool mousemove 513 384 click 1; sleep .5; xdotool mousemove 800 418 click 1; sleep .3
if [ "$1" = ui ]; then shift; xdotool type gsk_wrong; xdotool key Return; sleep 1.5; import -window root -crop 780x600+410+200 /p/u1.png; echo "неверный ключ сохранён: $(grep -c 'PolishKey": "A' "$D/settings.json")"; xdotool key ctrl+a; fi
if [ -n "$REAL" ]; then xdotool type --file "$REAL"; else xdotool type gsk_test123; fi; xdotool key Return; sleep 1.5; import -window root -crop 780x600+410+200 /p/u2.png
echo "верный ключ: $(grep -o 'PolishKey": ".\{12\}' "$D/settings.json")…, открытым текстом: $(grep -c gsk_ "$D/settings.json")"
xdotool key Escape; (wine notepad >/dev/null 2>&1 &); sleep 3; n=0
for m in "$@"; do n=$((n+1)); echo $m > /tmp/mode; xdotool search --name otepad windowactivate --sync; xdotool key ctrl+shift+space; sleep .8; paplay -d mic /b/audio/mix/7_enAnd.wav
  s=$(date +%s%N); xdotool key Tab
  if [ $m = slow ]; then sleep 3; import -window root -crop 1000x300+300+700 /p/m-$m-wait.png; xdotool key Escape; fi
  for i in $(seq ${WAIT:-60}); do sleep .1; [ "$(grep -c '"Text"' "$D/history.json" 2>/dev/null)" = $n ] && break; done; echo "$m: $(( ($(date +%s%N)-s)/1000000 )) мс"; sleep .6; import -window root -crop 1000x300+300+700 /p/m-$m.png; sleep 1; done
xdotool search --name otepad windowactivate --sync; xdotool key Return Tab; sleep .3; xdotool type x; sleep .3
xdotool key ctrl+shift+h; sleep 1.2; xdotool key Up; [ "$1" = ok ] && xdotool key Down; sleep .2; xdotool key shift+Return; sleep 1.5
xdotool search --name otepad windowactivate --sync; import -window root -crop 1000x700+0+0 /p/note.png
echo; echo "--- история"; cat "$D/history.json"; echo "--- сервер"; cat /tmp/mock.txt; echo "--- журнал"; cut -c1-160 "$D/log.txt" 2>/dev/null | head -8
