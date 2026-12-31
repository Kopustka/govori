# Ctrl+Alt+V: последний текст в медленное поле. paste-last.sh ВИД_БУФЕРА ДЛИНА [команда]
rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; . /w/init.sh; export WINEDLLOVERRIDES="winedbg.exe="
openbox >/dev/null 2>&1 &
cd /p/drive_c; D="$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori | head -1)"; rm -f "$D"/* slow.log*
(wine 'Z:\slow\slow.exe' $1 15 'C:\slow.log' >/dev/null 2>&1 &); sleep 4
(wine 'Z:\new\Govori.exe' --background >/dev/null 2>&1 &); sleep 5
xdotool search --name slowbox windowactivate --sync; sleep .3
xdotool key ctrl+alt+v; sleep 1; echo "без истории: лог пуст $([ -s slow.log ] && echo нет || echo да)"; import -window root -crop 1600x300+0+700 /p/p0.png
wine 'Z:\new\Govori.exe' --quit; sleep 1
python3 - "$D/history.json" $2 <<'P'
import json,sys
t=("Последняя диктовка, latest words. "*200)[:int(sys.argv[2])-4]+"КОН."
json.dump([{"Time":"2026-12-31T10:00:00","Text":t,"App":"x"},{"Time":"2026-12-30T10:00:00","Text":"СТАРАЯ","App":"x"}],open(sys.argv[1],"w"))
P
(wine 'Z:\new\Govori.exe' --background >/dev/null 2>&1 &); sleep 5; xdotool search --name slowbox windowactivate --sync; sleep .3
if [ -n "$3" ]; then wine 'Z:\new\Govori.exe' $3; else xdotool key ctrl+alt+v; sleep .15; xdotool key ctrl+alt+v; fi
for i in $(seq 20); do sleep 1; grep -q символов slow.log && break; done; import -window root -crop 1600x300+0+700 /p/p1.png
cat slow.log; python3 - "$D/history.json" <<'P'
import json,sys
h=json.load(open(sys.argv[1])); g=open("/p/drive_c/slow.log.txt",encoding="utf-8-sig").read()
print("вставок последнего текста:",g.count(h[0]["Text"]),"лишнее:",repr(g.replace(h[0]["Text"],"")),"записей в истории:",len(h))
P
cat "$D/log.txt" 2>/dev/null | head -5
