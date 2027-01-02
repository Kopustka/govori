<p align="center"><img src="docs/icon.png" width="96" alt=""></p>
<h1 align="center">Govori</h1>
<p align="center">Mac-style voice typing for Windows.<br>Russian and English with no language switch, recognized on your own computer.</p>
<p align="center"><a href="https://github.com/Kopustka/govori/releases/latest"><b>Download</b></a> · <a href="README.md">Русский</a></p>

![Dictation capsule in dark and light themes](docs/capsule.png)

Press Ctrl+Shift+Space, speak, press Enter. Punctuated text appears at the cursor in whatever app is open.

- Audio never leaves the computer and is never written to disk.
- Optional cleanup: press Tab instead of Enter and a language model removes filler and structures long text. It needs your own free [Groq](https://console.groq.com/keys) key and sends only the text, only when you ask.
- CPU only. The model loads when you start speaking and unloads after 5 idle minutes.
- Searchable history: Ctrl+Shift+H, then Enter to insert or Ctrl+C to copy.
- Scriptable from the command line, for example `Govori.exe --toggle`.

The interface and the guides are in Russian.

## Install

Windows 10 or 11, 64-bit, about 450 MB of disk space.

1. Get `Govori-Setup.exe` from the [latest release](https://github.com/Kopustka/govori/releases/latest). No admin rights needed.
2. The app is not code-signed, so Windows may warn you. Choose "More info", then "Run anyway".
3. On first launch it downloads the speech model once, 247 MB. After that dictation works offline.

To update, run the small `Govori-Patch-<version>.exe` from the release.

The app has been tested under Wine 12 and has had almost no testing on real Windows yet. Bug reports are welcome in [Issues](https://github.com/Kopustka/govori/issues).

## Accuracy

Word error rate on small samples of the FLEURS dataset, so treat it as a rough guide: Russian 1.5 % (30 clips), English 7.3 % (30 clips), a Russian and an English phrase back to back 6.9 % (14 clips). Switching language mid-phrase without a pause is noticeably worse.

## License

[MIT](LICENSE). The GigaAM model and the bundled libraries keep their own licenses, see [Govori.licenses.txt](src/Govori.licenses.txt).
