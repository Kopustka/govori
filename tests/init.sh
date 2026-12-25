export WINEDEBUG=-all WINEPREFIX=/p LIBGL_ALWAYS_SOFTWARE=1
Xvfb :9 -screen 0 1600x1000x24 >/dev/null 2>&1 & export DISPLAY=:9; sleep 1
[ -f /p/system.reg ] || (wineboot -i >/dev/null 2>&1; wineserver -w)
mkdir -p "/p/drive_c/ProgramData/Govori"
