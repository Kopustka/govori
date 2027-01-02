"""Подставной Groq для проверок. Режим берётся из файла /tmp/mode: ok, 429, 404, slow, chatty."""
import json, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
class H(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def out(self, code, d):
        b = json.dumps(d, ensure_ascii=False).encode(); self.send_response(code)
        self.send_header("Content-Type", "application/json"); self.send_header("Content-Length", str(len(b))); self.end_headers(); self.wfile.write(b)
    def good(self): return self.headers.get("Authorization") == "Bearer gsk_test123"
    def do_GET(self): self.out(200, {"data": []}) if self.good() else self.out(401, {"error": {"code": "invalid_api_key"}})
    def do_POST(self):
        q = json.loads(self.rfile.read(int(self.headers["Content-Length"]))); mode = open("/tmp/mode").read().strip()
        print(mode, self.path, self.good(), {k: v for k, v in q.items() if k != "messages"}, repr(q["messages"][0]["content"][:60]), repr(q["messages"][-1]["content"]), flush=True)
        if mode == "429": return self.out(429, {"error": {}})
        if mode == "404": return self.out(404, {"error": {"code": "model_not_found"}})
        if mode == "slow": time.sleep(40)
        text = "Вот ваш текст! " * 60 if mode == "chatty" else "## Доклад\n\nLet's start with **the introduction**.\n\n1. Основная часть\n2. A & B"
        try: self.out(200, {"choices": [{"message": {"content": text}, "finish_reason": "stop"}]})
        except OSError: pass
ThreadingHTTPServer(("127.0.0.1", 8099), H).serve_forever()
