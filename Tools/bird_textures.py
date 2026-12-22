# 三種海鳥的羽毛貼圖（反照率＋翼緣透明、法線、遮罩）。自製，無第三方素材。
# 版面（v 由下往上）：0-.25 身體、.25-.5 尾羽、.5-.75 翼下、.75-1 翼上；u = 身體長度 / 翼展方向
import numpy as np, os, sys
from PIL import Image
from scipy.ndimage import gaussian_filter
W,BH=2048,512; H=BH*4
out=sys.argv[1]; os.makedirs(out,exist_ok=True)
def mix(a,b,t): return a+(b-a)*t[...,None]
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def hash1(i,s): return np.modf(np.abs(np.sin(i*127.1+s*311.7)*43758.5453))[0]
def feathers(u,c,rng):
    """回傳 高度、逐羽亮度、邊緣暗線、是否為飛羽後緣缺口"""
    h=np.zeros_like(u); tone=np.zeros_like(u); edge=np.zeros_like(u)
    # 覆羽：數排重疊的小羽片
    rows=[(.02,.16,64),(.10,.26,54),(.20,.38,46),(.30,.50,38)]
    for r,(c0,c1,n) in enumerate(rows):
        x=u*n+(r%2)*.5; i=np.floor(x); f=x-i-.5; tip=c0+(c1-c0)*(1-(2*np.abs(f))**2.2*.45)
        m=(c<tip)&(c>c0-.02); d=np.clip((tip-c)/(c1-c0),0,1)
        m&=(edge*0==0); lay=m&(h<(4-r)*.2+.05)
        hh=(4-r)*.2+.10*(1-(2*f)**2)-.12*np.clip(1-d*4,0,1); h=np.where(lay,hh,h); tone=np.where(lay,hash1(i,r+1),tone); edge=np.where(lay,np.exp(-(d/.10)**2)+.25*np.exp(-(f/.05)**2),edge)
    # 初級與次級飛羽：沿弦向的長羽，靠翼尖時往外斜
    lean=ss(.45,1,u)*.16; x=(u-lean*(c-.4))*40; i=np.floor(x); f=x-i-.5; m=(h<.05)
    hh=.10*(1-(2*f)**2); h=np.where(m,hh,h); tone=np.where(m,hash1(i,9),tone); edge=np.where(m,np.clip((np.abs(f)-.40)/.10,0,1)+.5*np.exp(-((f+.12)/.03)**2),edge)
    barb=.5+.5*np.sin((c*W/8+np.abs(f)*26)*1.3); h=h+barb*.012
    notch=(np.abs(f)*2)**2.6
    return h,tone,edge,notch
def finish(name,rgb,alpha,h,smooth):
    rgb=np.clip(rgb,0,1); a=np.clip(alpha,0,1); bc=np.dstack([rgb,a]); Image.fromarray((bc[::-1]*255+.5).astype(np.uint8),'RGBA').save(f'{out}/{name}_BC.png')
    gx=np.gradient(gaussian_filter(h,.8),axis=1)*22; gy=np.gradient(gaussian_filter(h,.8),axis=0)*22; n=np.dstack([-gx,-gy,np.ones_like(h)]); n/=np.linalg.norm(n,axis=2,keepdims=True); Image.fromarray(((n[::-1]*.5+.5)*255+.5).astype(np.uint8),'RGB').save(f'{out}/{name}_N.png')
    mk=np.dstack([np.zeros_like(h),np.clip(.78+h*.25,0,1),np.zeros_like(h),smooth]); Image.fromarray((mk[::-1]*255+.5).astype(np.uint8),'RGBA').save(f'{out}/{name}_M.png')
rng=np.random.default_rng(7)
u,vb=np.meshgrid((np.arange(W)+.5)/W,(np.arange(BH)+.5)/BH)
noise=gaussian_filter(rng.random((BH,W)),(3,9)); noise=(noise-noise.mean())/noise.std()*.5
C=lambda *a: np.array(a,float)
for name in ('Gull','Albatross','Frigate'):
    rgb=np.zeros((H,W,3)); al=np.ones((H,W)); ht=np.zeros((H,W)); sm=np.full((H,W),.32)
    h,tone,edge,notch=feathers(u,vb,rng); t3=((tone-.5)*.14+noise*.03)[...,None]
    # ── 翼 ──
    for top in (0,1):
        y0=(2+top)*BH; one=np.ones((BH,W))
        if name=='Gull':
            base=C(.50,.53,.57) if top else C(.86,.86,.85); col=base*one[...,None]*(1+t3); col=mix(col,C(.93,.93,.92),ss(.86,.92,vb)*ss(.98,.80,u)); black=ss(.76,.84,u+.10*(vb-.5)) ; col=mix(col,C(.045,.045,.05),black*(1 if top else .85)); mir=ss(.955,.965,u)*ss(.55,.62,vb); col=mix(col,C(.90,.90,.89),mir)
        elif name=='Albatross':
            if top: col=C(.085,.073,.065)*one[...,None]*(1+2.4*t3); col=mix(col,C(.80,.79,.77),ss(.20,.02,u)*ss(.75,.35,vb)); col=mix(col,C(.17,.145,.125),ss(.30,.10,vb)*.6)
            else: col=C(.84,.83,.81)*one[...,None]*(1+t3); m=np.maximum.reduce([ss(.17,.07,vb),ss(.90,.95,vb),ss(.90,.95,u)]); col=mix(col,C(.075,.065,.06),m)
        else:
            col=C(.030,.030,.034)*one[...,None]*(1+3*t3); 
            if top: col=mix(col,C(.115,.085,.06),ss(.12,.24,vb)*ss(.52,.40,vb)*ss(.75,.45,u)*.8)
        col=col*(1-.30*np.clip(edge,0,1))[...,None]; rgb[y0:y0+BH]=col; ht[y0:y0+BH]=h
        cut=1-(.035+.16*ss(.60,.98,u)*(1.0 if name!='Albatross' else .5))*notch; al[y0:y0+BH]=np.where(vb>cut,0,1); sm[y0:y0+BH]=.30+.10*h+(.12 if name=='Frigate' else 0)
    # ── 尾 ──  u=左右、v=根到尖
    y0=BH; x=u*12; i=np.floor(x); f=x-i-.5; hh=.12*(1-(2*f)**2)+.012*np.sin(vb*900+np.abs(f)*30); base={'Gull':C(.72,.72,.71),'Albatross':C(.10,.085,.075),'Frigate':C(.030,.030,.034)}[name]; col=base*(1+((hash1(i,3)-.5)*.12+noise*.03)[...,None]); col*=(1-.28*np.clip((np.abs(f)-.40)/.1,0,1))[...,None]; rgb[y0:y0+BH]=col; ht[y0:y0+BH]=hh; al[y0:y0+BH]=np.where(vb>1-.08*(np.abs(f)*2)**2.4,0,1)
    rgb[y0:y0+40,W-60:]=1; al[y0:y0+40,W-60:]=1; ht[y0:y0+40,W-60:]=0; sm[y0:y0+40,W-60:]=.62 # 喙、眼、腳用的純白區，顏色取自頂點色
    # ── 身體 ── u: 0 尾 → 1 頭；v: 0 背 → 1 腹
    x=u*70; r=np.floor(vb*46); i=np.floor(x+(r%2)*.5); f=x+(r%2)*.5-i-.5; g=vb*46-r-.5; hh=.05*(1-(2*f)**2)*(1-(2*g)**2); tn=((hash1(i+r*57,5)-.5)*.035+noise*.03)[...,None]
    if name=='Gull': col=C(.70,.70,.69)*(1+tn); col=mix(col,C(.50,.53,.57)*(1+tn),ss(.52,.40,vb)*ss(.20,.30,u)*ss(.74,.62,u))
    elif name=='Albatross': col=C(.70,.69,.67)*(1+tn); col=mix(col,C(.10,.085,.075)*(1+2*tn),ss(.46,.34,vb)*ss(.16,.26,u)*ss(.64,.54,u)); col=mix(col,C(.38,.37,.37),np.exp(-((u-.905)/.022)**2-((vb-.42)/.07)**2)*.85)
    else: col=C(.034,.034,.040)*(1+3*tn); col=mix(col,C(.55,.035,.025)*(1+tn),ss(.66,.76,vb)*ss(.62,.68,u)*ss(.90,.84,u))
    rgb[0:BH]=col; ht[0:BH]=hh; finish(name,rgb,al,ht,sm)
print('ok')
