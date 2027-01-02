"""Подставные релизы GitHub: update_server.py папка версия [bad]. bad: контрольная сумма не сходится."""
import hashlib, json, os, sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
d, v, bad = sys.argv[1], sys.argv[2], "bad" in sys.argv; B = "http://127.0.0.1:8098/"
class H(BaseHTTPRequestHandler):
    def log_message(self, *a): print(self.path, flush=True)
    def do_GET(self):
        if self.path == "/":
            sha = lambda n: "0" * 64 if bad else hashlib.sha256(open(f"{d}/{n}", "rb").read()).hexdigest()
            b = json.dumps({"tag_name": "v" + v, "assets": [{"name": n, "browser_download_url": B + n, "digest": "sha256:" + sha(n)} for n in sorted(os.listdir(d)) if n.endswith(".exe")]}).encode()
        else: b = open(d + "/" + os.path.basename(self.path), "rb").read()
        self.send_response(200); self.send_header("Content-Length", str(len(b))); self.end_headers(); self.wfile.write(b)
ThreadingHTTPServer(("127.0.0.1", 8098), H).serve_forever()
