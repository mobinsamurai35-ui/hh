import os;HERE=os.path.dirname(os.path.abspath(__file__))
import shutil; shutil.copy(HERE + "/../../Assets/Resources/LampForge.hlsl", HERE)
import http.server,threading,sys
from playwright.sync_api import sync_playwright
class Q(http.server.SimpleHTTPRequestHandler):
    def __init__(s,*a,**k): super().__init__(*a,directory=HERE,**k)
    def log_message(s,*a): pass
threading.Thread(target=http.server.ThreadingHTTPServer(('127.0.0.1',8140),Q).serve_forever,daemon=True).start()
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--use-gl=swiftshader','--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader'])
    g=b.new_page(viewport={'width':1500,'height':1080}); g.on('console',lambda m:print(m.text[:900]) if m.type in('error','warning') and '404' not in m.text else None); g.on('pageerror',lambda e:print(e))
    for q in sys.argv[1:]:
        g.goto('http://127.0.0.1:8140/test.html?'+q); g.wait_for_function("document.title=='ok'",timeout=90000); g.screenshot(path=f"{HERE}/{q.replace('=','').replace('&','_')}.png")
