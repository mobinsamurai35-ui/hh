import sys,http.server,threading,functools
from playwright.sync_api import sync_playwright
h=functools.partial(http.server.SimpleHTTPRequestHandler,directory='/home/claude/shot2'); h.log_message=lambda *a:None
class Q(http.server.SimpleHTTPRequestHandler):
    def __init__(s,*a,**k): super().__init__(*a,directory='/home/claude/shot2',**k)
    def log_message(s,*a): pass
srv=http.server.ThreadingHTTPServer(('127.0.0.1',8123),Q); threading.Thread(target=srv.serve_forever,daemon=True).start()
import os;KK=os.environ.get('KK','0')
V={'g_porch':'-583,3.4,-14,-604,7,8,64','g_dusk':'-470,14,30,-600,4,-6,46','g_gate':'-366,3.2,-4,-392,8,0,60','g_axis':'-405,3.0,0.0,-520,4,0,60','g_pool':'-486,4.2,17,-530,5,-8,62','g_pav':'-545,2.4,0,-600,8,0,58','g_over':'-340,120,-150,-520,0,0,52','g_axis_n':'-405,3.0,0.0,-520,4,0,60','g_pav_n':'-545,2.4,0,-600,8,0,58','g_gate':'-366,3.2,-4,-392,8,0,60','g_axis':'-405,3.0,0.0,-520,4,0,60','g_pool':'-486,4.2,17,-530,5,-8,62','g_pav':'-545,2.4,0,-600,8,0,58','g_over':'-340,120,-150,-520,0,0,52','g_axis_n':'-405,3.0,0.0,-520,4,0,60','g_pav_n':'-545,2.4,0,-600,8,0,58','g_over_n':'-340,120,-150,-520,0,0,52','park2':'-46,2.4,153,-40,5.2,190,58','hud_n':'3.6,2.6,84,2,9,200,62','over':'-330,230,-330,20,0,20,55','over_night':'-300,150,-300,40,10,60,55','docks':'217,12,40,330,12,140,65','front':'-20,150,60,-20,150,700,46','near':'-150,70,250,-10,170,760,58','near_n':'-150,70,250,-10,170,760,58','front_n':'-20,150,60,-20,150,700,46','vista':'3.5,1.8,84,-22,52,300,60','vista_n':'3.5,1.8,84,-22,52,300,60','far':'-120,60,-150,-60,95,300,60','street':'-83.2,1.5,-141,-80.6,2.4,-120,58','street_n':'5.6,1.6,92,0,2.6,120,56','park':'-38.5,9,150,-38,5,200,65','oldtown':'-80,3,-150,-81,7,-60,68','uptown_n':'4,4,86,60,26,190,68','works':'70,16,-300,20,8,-240,65','heights':'-212,9,40,-262,3,75,65'}
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--use-gl=swiftshader','--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader'])
    for k,v in [(a+x,b) for a,b in V.items() for x in ('','_dead')]:
        if len(sys.argv)>1 and k.replace('_dead','') not in sys.argv[1:]: continue
        g=b.new_page(viewport={'width':1600,'height':900}); g.on('console',lambda m:print(k,m.text) if m.type=='error' else None); g.on('pageerror',lambda e:print(k,e))
        n='1' if '_n' in k else '0'
        g.goto(f'http://127.0.0.1:8123/city.html?p={v}&n={n}&k={KK}&w={1 if k.endswith('_dead') else 0}&f={'.0011' if k.startswith('over') else '.0034'}&v={'MeridianGT,-81.2,-132,200,1b5566;Dayrunner,-77.6,-119,0,5a5f66;TramTug,-83.6,-112,180,2a2c30' if k.startswith('street') and '_n' not in k else 'MeridianGT,2.6,100.5,205,1b5566;Dayrunner,-3.2,112,0,8a8579' if k.startswith('street') else ''}&m={'ash' if k.endswith('_dead') else 'gold'}&l=6,5.2,102;6,5.2,125;-6,5.2,102;-6,5.2,125;6,5.2,172;-6,5.2,172;24,5.2,83;-24,5.2,83'); g.wait_for_function("document.title=='ok'",timeout=180000); g.screenshot(path=f'/home/claude/shot2/{k}.png'); g.close()
