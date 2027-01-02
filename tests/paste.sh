# Вставка длинного текста в медленное поле: /new, /old каталоги программы, /slow окно из tests/slow.
# paste.sh КАТАЛОГ ВИД_БУФЕРА ЗАДЕРЖКА_МС ДЛИНА [nopaste]
rm -f /tmp/.X9-lock /tmp/.X11-unix/X9; . /w/init.sh; export WINEDLLOVERRIDES="winedbg.exe="
openbox >/dev/null 2>&1 &
cd /p/drive_c; D="$(ls -d /p/drive_c/users/*/AppData/Roaming/Govori | head -1)"; rm -f "$D"/*
python3 - "$D/history.json" $4 <<'P'
import json,sys
t=("Это длинная диктовка, English words тоже есть. "*200)[:int(sys.argv[2])-4]+"КОН."
json.dump([{"Time":"2026-12-31T10:00:00","Text":t,"App":"x"}],open(sys.argv[1],"w"))
P
(wine "Z:${1//\//\\}\\Govori.exe" --background >/dev/null 2>&1 &); sleep 5
(wine 'Z:\slow\slow.exe' $2 $3 'C:\slow.log' $5 >/dev/null 2>&1 &); sleep 5
xdotool search --name slowbox windowactivate --sync; sleep .5
xdotool key ctrl+shift+h; sleep 1.5; xdotool key Return
for i in $(seq ${WAIT:-35}); do sleep 1; grep -q символов slow.log && break; done
cat slow.log; python3 - "$D/history.json" <<'P'
import json,sys
t=json.load(open(sys.argv[1]))[0]["Text"]; g=open("/p/drive_c/slow.log.txt",encoding="utf-8-sig").read()
print("текст совпал" if g.rstrip()==t else "ТЕКСТ НЕ СОВПАЛ")
P
cat "$D/log.txt" 2>/dev/null | head -5
