import os;HERE=os.path.dirname(os.path.abspath(__file__))
import http.server,threading,sys,time,os
from playwright.sync_api import sync_playwright
class Q(http.server.SimpleHTTPRequestHandler):
    def __init__(s,*a,**k): super().__init__(*a,directory=HERE,**k)
    def log_message(s,*a): pass
threading.Thread(target=http.server.ThreadingHTTPServer(('127.0.0.1',8124),Q).serve_forever,daemon=True).start()
os.makedirs('/tmp/fall',exist_ok=True); fr=[int(x) for x in sys.argv[1:]] or range(228)
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--use-gl=swiftshader','--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader'])
    g=b.new_page(viewport={'width':1280,'height':720}); g.on('console',lambda m:print(m.text[:500]) if m.type=='error' and 'ERR_' not in m.text and '404' not in m.text else None); g.on('pageerror',lambda e:print(e))
    g.goto('http://127.0.0.1:8124/city.html?p=-150,70,250,-10,185,760,58&n=1&k=2&w=0&f=.0034&v=&m=gold&l=6,5.2,102'); g.wait_for_function("document.title=='ok'",timeout=180000)
    for i in fr:
        t=i/24; f=max(0,(t-1.8)/5.2); f=min(1,f*f*(3-2*f)) if f<1 else 1; a=time.time()
        g.evaluate('([f,t])=>new Promise(r=>requestAnimationFrame(()=>{fall(f,t);r()}))',[f,t]); g.screenshot(path=f'/tmp/fall/{i:04d}.png')
        if len(fr)<9: print(i,round(f,2),round(time.time()-a,2))
