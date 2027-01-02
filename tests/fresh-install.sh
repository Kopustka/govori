rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; rm -rf /tmp/pulse-* /root/.config/pulse /p2
export WINEDEBUG=-all WINEPREFIX=/p2 DISPLAY=:9 LIBGL_ALWAYS_SOFTWARE=1 WINEDLLOVERRIDES="winedbg.exe=" LANG=C.UTF-8 LC_ALL=C.UTF-8
grep -q Иван /etc/passwd || echo 'Иван:x:0:0::/root:/bin/bash' | cat - /etc/passwd > /tmp/pw && cp /tmp/pw /etc/passwd
export USER=Иван LOGNAME=Иван
Xvfb :9 -screen 0 1600x1000x24 >/dev/null 2>&1 & sleep 1
pulseaudio --start --exit-idle-time=-1 2>/dev/null; sleep 1; pactl info >/dev/null || echo NOPULSE; pactl load-module module-null-sink sink_name=mic >/dev/null; pactl set-default-source mic.monitor; pactl load-module module-null-sink sink_name=spk >/dev/null; pactl set-default-sink spk
WINEDLLOVERRIDES='mscoree,mshtml,winedbg.exe=' timeout 45 wineboot -i >/dev/null 2>&1; echo boot $?; openbox >/dev/null 2>&1 &
wine reg add 'HKCU\Software\Wine\Drivers' /v Audio /d pulse /f >/dev/null 2>&1
ls /p2/drive_c/users
wine /dist/Govori-Setup.exe /S; D=$(ls -d /p2/drive_c/users/*/AppData/Local/Programs/Govori); echo "installed: $D $(ls "$D" | wc -l)"
cd "$D"; (wine Govori.exe >/tmp/g.txt 2>&1 &); sleep 6; import -window root /w/f1.png
xdotool search --name '^Говори$' windowactivate --sync; xdotool key Return; sleep 2; import -window root /w/f2.png
for i in $(seq 25); do sleep 1; [ -f /p2/drive_c/ProgramData/Govori/gigaam-v4-ru-en/encoder.int8.onnx ] && break; done; echo "download ~$i s"; sleep 1.5
xdotool key ctrl+shift+space; sleep .7; paplay -d mic /b/audio/mix/7_enAnd.wav; xdotool key ctrl+shift+space; sleep 3.5; import -window root /w/f3.png
cat /p2/drive_c/users/*/AppData/Roaming/Govori/{history.json,log.txt} 2>/dev/null | head -20
wine "$D/Uninstall.exe" /S; sleep 5; ls "$D" /p2/drive_c/ProgramData/Govori 2>&1 | head -4; pgrep -fa 'Govori.exe' | head -3
