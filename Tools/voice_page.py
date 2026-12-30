import json
roles=[('kian','کیان','قهرمان بازی. آرام، کم‌حرف، خودمانی. بیشترِ کار اوست.'),('king','شاه','کند و بم. هیچ‌وقت داد نمی‌زند. بازی خودش صدا را بزرگ‌تر می‌کند.'),('auctioneer','حراجچی','چرب‌زبان و تند، مثل حراجیِ واقعی.'),('appraiser','ارزیاب','حسابدارِ بی‌حوصله. هر آدم برایش یک عدد است.'),('latch','خانم کلون','پیرزنِ مؤدب و یخ. صدای زن.'),('flicker','سوسو','اولین موجود. ریز و بازیگوش. بازی صدایش را زیرتر می‌کند.'),('tara','تارا','خواهر بزرگ کیان، پرستار شیفت شب. صدای زن.'),('adaeze','آدایزه','ستاره‌شناسِ اخراجی. تیز و دقیق. صدای زن.'),('ilse','ایلزه','مکانیکِ رک. صدای زن.'),('sable','سیبل','مأمورِ فراری دربار. مغرور. صدای زن.'),('mina','مینا','روغن‌فروشِ شیطان. صدای زن.'),('pim','پیم','گوینده‌ی رادیوی مخفی.'),('yun','یون','چای‌فروشِ پیر و شوخ.'),('man','مردم کوچه، مرد','هر جمله می‌تواند یک آدم متفاوت باشد.'),('woman','مردم کوچه، زن','صدای زن.'),('teller','راوی پایان‌ها','آخرین جمله‌های بازی.')]
L=[l.rstrip('\n').split(' | ') for l in open('/home/claude/lamplit/Assets/Resources/Voice/lines.txt',encoding='utf8') if l.strip() and l[0]!='#']
data=[dict(id=p[0],w=p[1],n=int(p[2]),fa=p[4],how=p[5]) for p in L]
tot=sum(d['n'] for d in data); k=sum(d['n'] for d in data if d['w']=='kian'); fem={'latch','tara','adaeze','ilse','sable','mina','woman'}; f=sum(d['n'] for d in data if d['w'] in fem)
fa=lambda n:str(n).translate(str.maketrans('0123456789','۰۱۲۳۴۵۶۷۸۹'))
html=f'''<!DOCTYPE html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Lamplit voice lines</title>
<meta name="claude:search" content="Persian voice-over script for the game Lamplit: every line to record, grouped by character, with the number of takes and a note on how to say it. The reader ticks off takes as they are recorded. Black page, brass and ember colours, right-to-left. Also a dubbing script or recording checklist.">
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Vazirmatn:wght@400;600;800&display=swap">
<style>
:root{{color-scheme:dark;--bg:#0b0908;--up:#17120e;--ink:#f1e7d6;--dim:#ab9d88;--brass:#d6ae68;--ember:#e8622a;--rule:#33281d}}
*{{box-sizing:border-box;min-width:0}}html{{scroll-padding-top:64px}}
body{{margin:0;background:var(--bg);color:var(--ink);font:17px/1.75 Vazirmatn,Tahoma,"Segoe UI",sans-serif;overflow-x:clip}}
.band{{padding:clamp(24px,4vw,52px) max(5vw,16px)}}.in{{max-width:980px;margin:auto}}
header{{background:radial-gradient(60% 120% at 82% 0,#5a2a10 0,#24130a 45%,#0b0908 100%)}}
h1{{font-size:clamp(30px,6vw,50px);font-weight:800;line-height:1.25;margin:0 0 10px;text-wrap:balance}}header p{{max-width:62ch;margin:0;color:#dccdb5}}
.bar{{height:14px;background:#0006;margin:22px 0 6px;border:1px solid #6d5230}}.bar i{{display:block;height:100%;width:0;background:linear-gradient(90deg,#f7c26b,var(--ember))}}
nav{{position:sticky;top:0;z-index:2;background:#0b0908f2;border-bottom:1px solid var(--rule);display:flex;gap:6px;overflow-x:auto;padding:8px max(5vw,16px)}}
nav a{{flex:none;color:var(--dim);text-decoration:none;padding:9px 13px;min-height:44px;font-size:15px}}nav a:hover,nav a:focus-visible{{color:var(--ink);background:var(--up)}}nav b{{color:var(--brass);font-weight:600}}
.two{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,290px),1fr));gap:8px 40px}}h2{{font-size:28px;font-weight:800;margin:0;line-height:1.4}}.two p,.two ol{{margin:6px 0;color:#dccdb5}}ol{{padding-inline-start:22px}}
kbd,code{{direction:ltr;unicode-bidi:isolate;font:14px Consolas,monospace;background:var(--up);color:var(--brass);padding:2px 7px;display:inline-block}}
section{{padding:34px max(5vw,16px);border-top:1px solid var(--rule)}}section p.who{{margin:2px 0 14px;color:var(--dim)}}
.l{{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:4px 18px;padding:16px 0;border-top:1px solid #221a13}}.l q{{quotes:none;font-size:21px;font-weight:600;line-height:1.7}}.l small{{color:var(--brass);font-size:15px;grid-column:1}}.l .t{{grid-column:2;grid-row:1/3;display:flex;flex-wrap:wrap;gap:6px;max-width:154px;align-content:start;justify-content:flex-end}}
.t button{{width:44px;height:44px;border:1px solid #6d5230;background:none;color:var(--dim);font:600 16px Vazirmatn,Tahoma;cursor:pointer}}.t button[aria-pressed=true]{{background:var(--ember);border-color:var(--ember);color:#160a04}}.t button:focus-visible{{outline:2px solid var(--ink);outline-offset:2px}}
.all q{{color:var(--dim)}}@media(max-width:560px){{.l q{{font-size:19px}}.l .t{{max-width:98px}}}}
</style></head><body>
<header class="band"><div class="in"><h1>{fa(len(data))} جمله، {fa(tot)} ضبط</h1><p>از کیان شروع کن: {fa(k)} ضبط، یعنی نصفِ کل کار. همین یکی که تمام شود، بازی زنده می‌شود. {fa(f)} ضبط برای صدای زن است؛ اگر کسی را داری، بسپار به او.</p><div class="bar"><i id="fill"></i></div><span id="sum"></span></div></header>
<nav id="nav"></nav>
<div class="band"><div class="in two"><div><h2>ضبط داخل یونیتی</h2><ol><li>از منوی بالا باز کن: <code>Lamplit &gt; Voice Booth</code></li><li>جمله را بلند نشان می‌دهد. <kbd>Space</kbd> ضبط را شروع و تمام می‌کند.</li><li><kbd>P</kbd> پخش می‌کند، <kbd>Enter</kbd> می‌رود بعدی.</li></ol><p>خودش سکوت اول و آخر را می‌برد، صدا را تمیز و هم‌اندازه می‌کند و با اسم درست ذخیره می‌کند. اجرای بعدی، بازی با همان حرف می‌زند.</p></div>
<div><h2>برای صدای بهتر</h2><ol><li>اتاق کوچک با فرش و پرده؛ کولر و پنکه خاموش.</li><li>یک وجب و نیم از میکروفون، کمی کنارتر از دهان.</li><li>پیش از هر جمله یک ثانیه سکوت کن.</li><li>عدد کنار جمله یعنی چند بار، و هر بار کمی متفاوت.</li></ol><p>خنده و تته‌پته مهم نیست؛ همان را دوباره بگیر.</p></div></div></div>
<main id="main"></main>
<script>{{
const R={json.dumps(roles,ensure_ascii=False)},D={json.dumps(data,ensure_ascii=False,separators=(',',':'))},K='lamplit-voices',fa=n=>String(n).replace(/\\d/g,d=>'۰۱۲۳۴۵۶۷۸۹'[d]);
let S={{}};try{{S=JSON.parse(localStorage.getItem(K))||{{}}}}catch(e){{}}
const m=document.getElementById('main'),nav=document.getElementById('nav');
for(const [w,name,who] of R){{const s=document.createElement('section');s.id=w;s.innerHTML='<div class="in"><h2></h2><p class="who"></p></div>';const box=s.firstChild;box.children[0].textContent=name;box.children[1].textContent=who;
for(const l of D.filter(l=>l.w===w)){{const r=document.createElement('div');r.className='l';r.innerHTML='<q></q><small></small><div class="t"></div>';r.children[0].textContent=l.fa;r.children[1].textContent=l.how;
for(let i=1;i<=l.n;i++){{const b=document.createElement('button'),k=l.id+'_'+i;b.id=k;b.textContent=fa(i);b.setAttribute('aria-pressed',!!S[k]);b.setAttribute('aria-label','ضبط '+fa(i));b.onclick=()=>{{S[k]=!S[k];b.setAttribute('aria-pressed',!!S[k]);try{{localStorage.setItem(K,JSON.stringify(S))}}catch(e){{}}count()}};r.children[2].append(b)}}box.append(r)}}m.append(s);
const a=document.createElement('a');a.href='#'+w;a.innerHTML='<span></span> <b></b>';a.firstChild.textContent=name;nav.append(a)}}
function count(){{let all=0,got=0;R.forEach(([w],i)=>{{let n=0,g=0;for(const l of D)if(l.w===w)for(let k=1;k<=l.n;k++){{n++;if(S[l.id+'_'+k])g++}}all+=n;got+=g;nav.children[i].lastChild.textContent=fa(g)+'/'+fa(n)}});document.getElementById('fill').style.width=got/all*100+'%';document.getElementById('sum').textContent=fa(got)+' از '+fa(all)+' ضبط شده';}}
count();}}</script></body></html>'''
open('/home/claude/lamplit/Web/voices/index.html','w',encoding='utf8').write(html); print(len(html),len(data),tot,k,f)
