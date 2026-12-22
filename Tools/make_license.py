# 由下載紀錄產生 ASSETS_LICENSE.md，只列實際使用的素材
import json,re,os
R='Assets/OceanRaft/ThirdParty'; ph=json.load(open('Tools/polyhaven_record.json',encoding='utf-8')); fs=json.load(open('Tools/fs_record.json',encoding='utf-8')); src=open('Tools/build_audio.py',encoding='utf-8').read()
used=set(re.findall(r"'(\d{5,6})'",src)); mods=set(os.listdir(R+'/Models')); tex=set(os.listdir(R+'/Textures')); o=['# 素材授權清單','','除了特別註明的項目，下列外部素材都是 CC0 1.0（公眾領域貢獻），可自由使用，不需要標示作者。這裡仍然列出作者，以表感謝。','']
def row(x): return f"| {x['name']} | {', '.join(x['authors'])} | {x['url']} |"
def grp(t,k):
    L=[x for x in ph if x['kind']==k and (k!='model' or x['id'] in mods)]
    if L: o.extend([f'## {t}（{len(L)} 項）','','| 名稱 | 作者 | 來源 |','|---|---|---|']+[row(x) for x in sorted(L,key=lambda x:x['name'])]+[''])
print({k:sum(x['kind']==k for x in ph) for k in {x['kind'] for x in ph}},sorted({x['license'] for x in ph}))
missing=[m for m in mods if not m.endswith('.meta') and m not in {x['id'] for x in ph}]; print('模型沒有紀錄:',missing); print('貼圖資料夾:',[t for t in sorted(tex) if not t.endswith('.meta')][:60])
grp('3D 模型：Poly Haven，CC0 1.0','model')
for k in sorted({x['kind'] for x in ph}-{'model'}): grp({'texture':'材質貼圖：CC0 1.0','hdri':'環境貼圖：CC0 1.0'}.get(k,k),k)
acg=sorted({re.sub(r'_(BC|N|M)\..*','',t) for t in tex if re.match(r'^[A-Z][A-Za-z]+\d{3}[A-Z]?_',t)}); o+= [f'## 材質貼圖：ambientCG，CC0 1.0（{len(acg)} 項）','','| 名稱 | 作者 | 來源 |','|---|---|---|']+[f'| {t} | ambientCG（Lennart Demes） | https://ambientcg.com/view?id={t} |' for t in acg]+['']; print('ambientCG',acg)
S=[(i,fs[i]) for i in sorted(used,key=int) if i in fs]; bad=[i for i in used if i not in fs]; print('聲音',len(S),'缺紀錄',bad)
o+= [f'## 聲音：Freesound，CC0 1.0（{len(S)} 項）','','下載時逐一讀取每個音檔頁面，確認授權是 CC0 1.0。原始音檔經過裁切、濾波、混合，並做成無縫循環，處理程式是 `Tools/build_audio.py`。','','| 名稱 | 作者 | 來源 |','|---|---|---|']+[f"| {v['title'].replace('|','/')} | {v['author']} | {v['url']} |" for i,v in S]+['']
o+=['## 字型：SIL Open Font License 1.1','','- **Noto Sans TC**（Regular、SemiBold），© Google／Adobe，https://fonts.google.com/noto/specimen/Noto+Sans+TC 。由可變字型轉成固定字重，並依授權規定改名為「OceanRaft Noto Sans TC」。授權全文：https://openfontlicense.org','','## Unity','','- `ThirdParty/UnityWater` 內的檔案取自 Unity HDRP 17.7.0 內附的 Water Samples。`RaftLit.shader` 與 `BirdLit.shader` 由 HDRP 的 `Lit.shader` 修改而來。兩者都依 Unity Companion License 授權，只能搭配 Unity 使用：https://unity.com/legal/licenses/unity-companion-license','','## 本專案自製','','木筏結構、小房間、船帆、繩索、鳥類、魚、釣具、火把、曬魚架、小熔爐、望遠鏡、銀河、月面、海圖、羽毛與魚鱗貼圖，都由專案內的 C# 與 Python 程式產生，沒有使用外部素材。','']
open('ASSETS_LICENSE.md','w',encoding='utf-8').write('\n'.join(o))
