rm -f /tmp/.X9-lock /tmp/.X11-unix/X9
. /w/init.sh; export WINEDLLOVERRIDES="winedbg.exe="
rm -rf /tmp/pulse-* /root/.config/pulse /run/user/0/pulse /run/pulse; pulseaudio --start --exit-idle-time=-1 --daemonize 2>/dev/null; sleep 1
pactl load-module module-null-sink sink_name=mic >/dev/null; pactl set-default-source mic.monitor; pactl load-module module-null-sink sink_name=spk >/dev/null; pactl set-default-sink spk
pactl info >/dev/null 2>&1 && xdpyinfo >/dev/null 2>&1 || { echo STAND BROKEN; exit 1; }
openbox >/dev/null 2>&1 &
wine reg add 'HKCU\Software\Wine\Drivers' /v Audio /d pulse /f >/dev/null 2>&1
rm -f /p/drive_c/users/*/AppData/Roaming/Govori/*
cd /p/drive_c/G; (wine Govori.exe --background >/tmp/g.txt 2>&1 &) ; sleep 5
echo -n > /p/drive_c/t.txt; (wine notepad 'C:\t.txt' >/dev/null 2>&1 &); sleep 4
xdotool search --name otepad windowactivate --sync; xdotool search --name otepad windowsize 900 500 windowmove 300 100; sleep .5
P=$(pgrep -f 'Govori.exe --background' | tail -1); echo "RSS idle: $(ps -o rss= -p $P) KB"
say(){ paplay -d mic "$1"; }
echo "== hold"; xdotool keydown ctrl keydown shift keydown space; sleep .8; say /b/audio/mix/7_enAnd.wav; sleep .3; xdotool keyup space keyup shift keyup ctrl; sleep 3
echo "== esc"; xdotool key ctrl+shift+space; sleep .7; say /b/audio/mix/0_ruSve.wav; xdotool key Escape; sleep 1
echo "== cli toggle"; wine Govori.exe --toggle; sleep .7; say /b/audio/mix/0_ruSve.wav; wine Govori.exe --toggle; sleep 2.5
import -window root /w/live2.png
echo "== history enter (2nd item)"; xdotool key ctrl+shift+h; sleep 1.3; xdotool key Down; xdotool key Return; sleep 1.5
echo "== copy from history + ctrl+v"; xdotool key ctrl+shift+h; sleep 1.3; xdotool key ctrl+c; sleep 1.5; xdotool key ctrl+v; sleep .7
echo "== silence"; xdotool key ctrl+shift+space; sleep 1.5; xdotool key ctrl+shift+space; sleep 1; import -window root /w/live3.png; sleep 1.5
xdotool key ctrl+s; sleep 1; import -window root /w/live4.png
echo "-- notepad:"; iconv -c -f utf-16 -t utf-8 /p/drive_c/t.txt 2>/dev/null | head -c 1500; echo; head -c 60 /p/drive_c/t.txt | od -c | head -3
echo "-- history:"; grep Text /p/drive_c/users/*/AppData/Roaming/Govori/history.json; cat /p/drive_c/users/*/AppData/Roaming/Govori/log.txt 2>/dev/null | head; head -c 600 /tmp/g.txt
