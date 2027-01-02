# Своя инструкция: правка в настройках, сохранение, отправка, возврат стандартной (подставной Groq отвечает текстом вдвое длиннее)
rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; . /w/init.sh
pulseaudio --start --exit-idle-time=-1 --daemonize 2>/dev/null; sleep 1; pactl load-module module-null-sink sink_name=mic >/dev/null; pactl set-default-source mic.monitor
openbox >/dev/null 2>&1 & echo chatty > /tmp/mode; python3 /w/groq_mock.py > /tmp/mock.txt 2>&1 &
D="$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori | head -1)"; cd /p/drive_c; rm -f "$D"/*
echo '{"PolishUrl": "http://127.0.0.1:8099", "TrailingSpace": false}' > "$D/settings.json"
p(){ echo "$1: $(grep -o '"PolishPrompt": ".\{0,40\}' "$D/settings.json")"; }
(wine 'Z:\new\Govori.exe' >/dev/null 2>&1 &); sleep 5
xdotool mousemove 513 384 click 1; sleep .5; xdotool mousemove 800 418 click 1; sleep .3; xdotool type gsk_test123; xdotool key Return; sleep 1.5
xdotool mousemove 800 560 click 1; sleep .3; xdotool key ctrl+a; xdotool type 'Translate to English'; sleep .5; import -window root -crop 780x600+410+200 /p/p1.png
xdotool key Escape; sleep 1; p "после правки"; (wine notepad >/dev/null 2>&1 &); sleep 3
xdotool search --name otepad windowactivate --sync; xdotool key ctrl+shift+space; sleep .8; paplay -d mic /b/audio/mix/7_enAnd.wav; xdotool key Tab; sleep 2.5
cut -c1-420 /tmp/mock.txt; echo "вставлено знаков: $(grep '"Text"' "$D/history.json" | wc -m)"
wine 'Z:\new\Govori.exe' --settings >/dev/null 2>&1; sleep 2; xdotool mousemove 513 384 click 1; sleep .6; import -window root -crop 780x600+410+200 /p/p2.png
xdotool mousemove ${RX:-1085} ${RY:-437} click 1; sleep .6; p "после возврата"; import -window root -crop 780x600+410+200 /p/p3.png
xdotool key ctrl+z; sleep .4; xdotool key Escape; sleep 1; p "после Ctrl+Z"; cat "$D/log.txt" 2>/dev/null | head -4
