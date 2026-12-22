# 下載選定的 CC0 預覽音檔，並逐一打開音效頁確認作者與授權
import json,re,time,urllib.request,urllib.error,os,html
UA={'User-Agent':'OceanRaftAssetFetcher/1.0'}
ids="331435 547222 838666 867645 851577 637206 450256 195193 397620 843241 145721 210220 875997 697217 638434 554439 245839 57280 448975 813328 729395 497193 241196 624645 527658 771981 832559 451152 581125 486557 267551 243782 434359 191992 546677 263786 738675 479595 532092 561797 473794 607912 213404 463669 459970 573654 423811 656818 242867 831928 708225 683102 398039 390391 51436 482857 532890 783813 587177 414671 561009 330967 574153 554595 398032".split()
res=json.load(open('fs_results.json',encoding='utf-8')); url={a[0]:(a[3],a[1],a[2]) for r in res.values() for a in r}
rec=json.load(open('fs_record.json',encoding='utf-8')) if os.path.exists('fs_record.json') else {}
def get(u,h={},n=3):
    for k in range(n):
        try: return urllib.request.urlopen(urllib.request.Request(u,headers={**UA,**h}),timeout=40).read()
        except urllib.error.HTTPError as e: time.sleep(int(e.headers.get('Retry-After') or 25) if e.code==429 else 3)
        except Exception: time.sleep(3)
    return b''
for i in ids:
    if i not in url: print('no url',i); continue
    u,d,t=url[i]; f=f'snd/{i}.ogg'
    if not os.path.exists(f):
        b=get(u.replace('-lq.ogg','-hq.ogg'),{'Range':'bytes=0-5500000'} if d>200 else {}); 
        if b: open(f,'wb').write(b)
        time.sleep(.6)
    if i not in rec:
        p=get(f'https://freesound.org/s/{i}/').decode('utf-8','replace'); lic=re.search(r'creativecommons\.org/(publicdomain/zero|licenses/[\w-]+)/[\d.]+',p); au=re.search(r'/people/([^/"]+)/sounds/'+i,p)
        rec[i]=dict(title=t,author=html.unescape(au.group(1)) if au else '',license=lic.group(0) if lic else '',url=f'https://freesound.org/s/{i}/'); json.dump(rec,open('fs_record.json','w',encoding='utf-8'),ensure_ascii=False,indent=0); time.sleep(3)
    print(i,os.path.getsize(f) if os.path.exists(f) else 0,rec[i]['author'],rec[i]['license'][-14:],flush=True)
