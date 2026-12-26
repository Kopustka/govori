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
W=/b/audio/mix
shot(){ import -window root -crop 900x560+300+80 /w/k$1.png; }
echo "== enter"; xdotool key ctrl+shift+space; sleep .8; say $W/0_ruSve.wav; xdotool key Return; sleep 2.5; shot 1
echo "== space"; xdotool key ctrl+shift+space; sleep .8; say $W/7_enAnd.wav; xdotool key space; sleep 2.5; shot 2
echo "== enter held 2s"; xdotool key ctrl+shift+space; sleep .8; say $W/7_enAva.wav; xdotool keydown Return; sleep 2; xdotool keyup Return; sleep 2; shot 3
echo "== keys are free again"; xdotool type "a b"; xdotool key Return; xdotool type "c"; sleep .5; shot 4
echo "-- history"; grep Text /p/drive_c/users/*/AppData/Roaming/Govori/history.json
sed -i 's/"AutoSend": false/"AutoSend": true/' /p/drive_c/users/*/AppData/Roaming/Govori/settings.json 2>/dev/null; ls /p/drive_c/users/*/AppData/Roaming/Govori
wine Govori.exe --quit; sleep 2; echo '{"AutoSend": true}' > "$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori)/settings.json"
(wine Govori.exe --background >/tmp/g.txt 2>&1 &) ; sleep 4; xdotool search --name otepad windowactivate --sync
echo "== autosend"; xdotool key ctrl+shift+space; sleep .8; say $W/0_ruSve.wav; xdotool key Return; sleep 3; xdotool type "END"; sleep .5; shot 5
cat /p/drive_c/users/*/AppData/Roaming/Govori/log.txt 2>/dev/null | head; head -c 500 /tmp/g.txt
