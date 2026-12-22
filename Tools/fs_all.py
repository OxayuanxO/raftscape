import re,json,time,urllib.parse,urllib.request,urllib.error,html,sys
UA={'User-Agent':'OceanRaftAssetFetcher/1.0'}
Q=["open sea waves","water lapping hull","water slosh boat hull","storm sea waves","ship creaking wood","rope creak","wind howling loop","light wind ambience","sail flapping","cloth flapping wind","fire crackling loop","torch fire","heavy rain loop","rain on water","rain on roof inside","rain tin roof","thunder distant rumble","thunder close","seagull call","seagulls flock","frigatebird","wooden door creak","door latch","footsteps wood","wooden chest open","match strike","blow out candle","fishing reel","water splash small","bubbling plop water","pouring water","watering can","meat sizzle grill","wing flap bird","rope pull"]
out={}
try: out=json.load(open('fs_results.json',encoding='utf-8'))
except Exception: pass
for q in Q:
    if out.get(q): continue
    u='https://freesound.org/search/?'+urllib.parse.urlencode({'q':q,'f':'license:"Creative Commons 0"'})
    for k in range(3):
        try: t=urllib.request.urlopen(urllib.request.Request(u,headers=UA),timeout=25).read().decode('utf-8','replace'); break
        except urllib.error.HTTPError as e: t=''; time.sleep(int(e.headers.get('Retry-After') or 25) if e.code==429 else 3)
        except Exception: t=''; time.sleep(3)
    r=[]
    for m in re.finditer(r'<div[^>]*class="bw-player"[^>]*>',t,re.S):
        a=dict(re.findall(r'data-([\w-]+)="([^"]*)"',m.group(0))); r.append([a.get('sound-id'),round(float(a.get('duration') or 0),1),html.unescape(a.get('title','')),a.get('ogg','')])
    out[q]=r; json.dump(out,open('fs_results.json','w',encoding='utf-8'),ensure_ascii=False); print(q,len(r),flush=True); time.sleep(5)
