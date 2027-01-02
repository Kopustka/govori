"""Прогон промпта причёсывания на текстах.  run.py ПРОМПТ ПАПКА_РЕЗУЛЬТАТОВ [тексты...]
Ключ: файл из переменной GROQ_KEY_FILE. Сервер: GROQ_URL. Считает потерянные детали; остальное читать глазами."""
import json, os, re, sys, time, urllib.request, urllib.error, pathlib
here = pathlib.Path(__file__).parent; prompt = open(sys.argv[1], encoding="utf-8").read().strip(); out = pathlib.Path(sys.argv[2]); out.mkdir(parents=True, exist_ok=True)
key = open(os.environ["GROQ_KEY_FILE"]).read().strip(); url = os.environ.get("GROQ_URL", "https://api.groq.com/openai/v1"); model = os.environ.get("MODEL", "qwen/qwen3.8-27b"); effort = os.environ.get("EFFORT", "low")
facts = json.load(open(here / "facts.json", encoding="utf-8")); texts = [pathlib.Path(p) for p in sys.argv[3:]] or sorted((here / "texts").glob("*.txt"))
for p in texts:
    raw = p.read_text(encoding="utf-8").strip()
    n = len(raw.split()); hint = f"\n\nВ диктовке {n} слов. В готовом тексте обычно остаётся {n//2}–{n*9//10}: чем сбивчивее речь, тем меньше, но мысли и детали остаются все." if n >= 60 else ""
    cyr, lat = len(re.findall("[а-яё]", raw, re.I)), len(re.findall("[a-z]", raw, re.I))
    if cyr * 10 < lat: hint += "\n\nThe dictation is in English. Write the whole answer in English, headings included. Do not translate it into Russian."
    elif lat * 5 > cyr: hint += "\n\nВ диктовке смешаны русский и английский. Каждое предложение оставь на том языке, на котором оно сказано: Russian sentences stay in Russian, English sentences stay in English."
    body = dict(model=model, messages=[dict(role="system", content=prompt), dict(role="user", content=f"<диктовка>\n{raw}\n</диктовка>" + hint)], max_completion_tokens=min(16000, len(raw) // 3 + 400), temperature=0.2, **(dict(reasoning_effort=effort, include_reasoning=False) if "gpt-oss" in model else dict(reasoning_effort=os.environ.get("EFFORT", "none")) if "qwen" in model else {}))
    for _ in range(4):
        t = time.time()
        try:
            r = json.load(urllib.request.urlopen(urllib.request.Request(url + "/chat/completions", json.dumps(body).encode(), {"Authorization": "Bearer " + key, "Content-Type": "application/json", "User-Agent": "govori-eval"}), timeout=60)); break
        except urllib.error.HTTPError as e:
            if e.code != 429: sys.exit(f"{p.stem}: HTTP {e.code} {e.read()[:300]}")
            w = float(e.headers.get("retry-after") or 30); print(f"  лимит, жду {w:.0f} с", flush=True); time.sleep(min(w, 65) + 1)
    else: sys.exit("лимит не отпустил")
    dt = time.time() - t; c = r["choices"][0]; g = c["message"]["content"].strip(); (out / (p.stem + ".txt")).write_text(g, encoding="utf-8")
    fs = facts.get(p.stem, []); lost = [f for f in fs if not re.search(f, g.replace("\u202f", " ").replace("\u00a0", " ").replace("\u2011", "-").replace("’", "'"), re.I)]
    u = r.get("usage", {})
    print(f"{p.stem:12} {len(raw)}→{len(g)} ({len(g)*100//len(raw)}%) {dt:.1f}с  детали {len(fs)-len(lost)}/{len(fs)}  ##{len(re.findall('^## ', g, re.M))} 1.{len(re.findall(r'^[0-9]+[.] ', g, re.M))} -{len(re.findall('^- ', g, re.M))} **{g.count('**')//2}  ток {u.get('prompt_tokens')}+{u.get('completion_tokens')} {c['finish_reason']}" + (f"\n    нет: {lost}" if lost else ""), flush=True)
