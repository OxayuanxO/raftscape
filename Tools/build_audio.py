# 把 Freesound CC0 原始音檔裁切、濾波、混層成無縫循環與單次音效。用法：build_audio.py <原始音檔資料夾> <輸出資料夾>
import sys,os,numpy as np,soundfile as sf
from scipy.signal import butter,sosfiltfilt,resample_poly
from concurrent.futures import ProcessPoolExecutor
SRC,OUT=sys.argv[1],sys.argv[2]; SR=44100
def rd(i,t0=0,dur=None):
    with sf.SoundFile(f'{SRC}/{i}.ogg') as h:
        sr=h.samplerate; h.seek(int(t0*sr)); x=h.read(int(dur*sr) if dur else -1,always_2d=True,dtype='float32')
    if x.shape[1]==1: x=np.repeat(x,2,1)
    if sr!=SR: g=np.gcd(sr,SR); x=resample_poly(x,SR//g,sr//g,axis=0).astype('float32')
    return x[:,:2]
def filt(x,lo=None,hi=None,o=2):
    if lo: x=sosfiltfilt(butter(o,lo,'hp',fs=SR,output='sos'),x,axis=0)
    if hi: x=sosfiltfilt(butter(o,hi,'lp',fs=SR,output='sos'),x,axis=0)
    return x.astype('float32')
rms=lambda x: float(np.sqrt((x**2).mean())+1e-9)
def even(x,win=3.0,amt=.6,lim=3.5):
    """慢速自動增益：壓平大起伏，循環時才不會聽出固定的那一下"""
    k=int(win*SR); e=np.sqrt(np.maximum(np.convolve(np.pad((x**2).mean(1)[::441],(150,150),'reflect'),np.ones(int(win*100))/int(win*100),'same')[150:-150],1e-10)); g=(rms(x)/e)**amt; g=np.clip(g,1/lim,lim); return x*np.interp(np.arange(len(x)),np.arange(len(g))*441,g)[:,None].astype('float32')
def eq(n): t=np.linspace(0,np.pi/2,n)[:,None].astype('float32'); return np.sin(t),np.cos(t)
def shuffle(x,T,seed,seg=(5,9),xf=1.8):
    """由短素材隨機抽段、等功率交疊，組成較長且不重複的底噪"""
    r=np.random.default_rng(seed); n=int(T*SR); f=int(xf*SR); out=np.zeros((n+int(12*SR),2),'float32'); p=0; a,b=eq(f); last=-1
    while p<n+f:
        L=min(int(r.uniform(*seg)*SR),len(x)-1); s=int(r.integers(0,max(1,len(x)-L))); c=x[s:s+L].copy(); 
        if r.random()<.5: c=c[:,::-1].copy()
        c[:f]*=a; c[-f:]*=b; e=min(len(out),p+L); out[p:e]+=c[:e-p]; p+=L-f
    return out[f:n+f]
def loop(x,xf=4.0):
    f=int(xf*SR); a,b=eq(f); y=x[:-f].copy(); y[:f]=x[:f]*a+x[-f:]*b; return y
def norm(x,db=-19,peak=.93):
    x=x*(10**(db/20)/rms(x)); return np.where(np.abs(x)>.7,np.sign(x)*(.7+(peak-.7)*np.tanh((np.abs(x)-.7)/(peak-.7))),x).astype('float32')
def save(name,x):
    # 分段寫入：libsndfile 一次寫入太長的 Vorbis 會堆疊溢位
    with sf.SoundFile(f'{OUT}/{name}.ogg','w',SR,2,format='OGG',subtype='VORBIS',compression_level=.35) as h:
        for k in range(0,len(x),8192): h.write(np.ascontiguousarray(x[k:k+8192],dtype='float32'))
def seam(x):
    k=int(.25*SR); j=np.abs(x[0]-x[-1]).max(); typ=np.percentile(np.abs(np.diff(x[:,0])),99.5); return j/typ, 20*np.log10(rms(x[:k])/rms(x[-k:]))
def mk(n):
    L=None
    if n=='sea_calm_0': L=even(filt(rd('331435',15,90),35,1100,1))
    if n=='sea_calm2_0': L=even(filt(rd('838666',20,76),60,2400,1),amt=.75)
    if n=='sea_mid_0': L=even(filt(rd('838666',70,83),45),amt=.6)+.7*even(filt(rd('331435',60,83),40),amt=.5)
    if n=='sea_storm_0': a=even(filt(rd('867645',30,98),35),amt=.6); b=even(filt(rd('331435',90,98),30),amt=.4); L=a/rms(a)+.9*b/rms(b)
    if n=='hull_0': L=even(filt(rd('851577',8,112),50,5000,1),amt=.4)
    if n=='hull2_0': L=even(filt(shuffle(rd('637206'),67,3,(9,14)),70,6000,1),amt=.55)
    if n=='creak_0': L=even(filt(rd('195193',12,120),70),amt=.4)
    if n=='creak2_0': L=even(filt(shuffle(rd('397620'),79,5,(8,13)),110),amt=.6)
    if n=='wind_soft_0': L=even(filt(shuffle(rd('697217'),73,7),60,3500,1),amt=.5)
    if n=='wind_strong_0': a=filt(shuffle(rd('210220'),88,9),45); b=filt(shuffle(rd('875997'),88,10,(8,13)),60); L=even(a/rms(a)+.8*b/rms(b),amt=.35)
    if n=='wind_howl_0': L=even(filt(shuffle(rd('638434'),61,11),150),amt=.3)
    if n=='rain_out_0': a=filt(shuffle(rd('624645'),71,13),90,9000,1); b=filt(shuffle(rd('771981',5,100),71,14),250,7000,1); L=a/rms(a)+.35*b/rms(b)
    if n=='rain_far_0': L=filt(shuffle(rd('624645'),59,15),120,1300,1)
    if n=='rain_roof_0': a=even(filt(rd('771981',6,97),70,7500,1),amt=.5); b=filt(shuffle(rd('832559'),97,16),80,5000,1); L=a/rms(a)+.45*b/rms(b)
    if n=='drip_0':
        r=np.random.default_rng(4); d=rd('683102'); d=d[:int(.5*SR)]; d=d*np.linspace(1,0,len(d))[:,None]**1.5; L=np.zeros((int(47*SR),2),'float32'); t=0
        while t<46: 
            q=int(r.integers(80,130)); y=resample_poly(d,100,q,axis=0); p=int(t*SR); e=min(len(L),p+len(y)); w=r.uniform(.25,.75); g=r.uniform(.15,1)**1.5; L[p:e]+=(y*[[g*w*2,g*(1-w)*2]])[:e-p]; t+=r.exponential(.55)+.05
        L=norm(L.astype('float32'),-27)
    if n=='sail_0': a=even(filt(rd('57280'),90),amt=.5); b=even(filt(rd('245839'),90),amt=.5); a=shuffle(a/rms(a),83,17,(8,13)); b=shuffle(b/rms(b),83,18,(8,13)); L=a+.8*b
    if n.startswith('fire_'): k=int(n[-1]); a=filt(shuffle(rd('813328'),53+k*9,20+k),50); b=filt(shuffle(even(rd('497193'),amt=.7),53+k*9,30+k),60); L=a/rms(a)+.6*b/rms(b)
    if n=='sizzle_0': a=shuffle(rd('783813'),43,40,(4,7),1.2); b=shuffle(rd('587177'),43,41,(4,7),1.2); L=filt(a/rms(a)+.5*b/rms(b),200,11000,1)
    L=norm(loop(L)) if n!='drip_0' else L; save('loop_'+n,L); j,d=seam(L); return f'{n:14s} {len(L)/SR:5.1f}s 接縫跳動 {j:4.2f} 音量差 {d:+.1f} dB'
LOOPS='sea_calm_0 sea_calm2_0 sea_mid_0 sea_storm_0 hull_0 hull2_0 creak_0 creak2_0 wind_soft_0 wind_strong_0 wind_howl_0 rain_out_0 rain_far_0 rain_roof_0 drip_0 sail_0 fire_0 fire_1 fire_2 sizzle_0'.split()
def events(x,thr=-20,minl=.12,maxl=2.5,gap=.12,pre=.02,post=.15):
    k=441; q=len(x)//k; e=20*np.log10(np.sqrt((x[:q*k]**2).mean(1).reshape(q,k).mean(1))+1e-7); on=e>e.max()+thr; ev=[]; i=0
    while i<q:
        if not on[i]: i+=1; continue
        j=i; last=i
        while j<q and (j-last)*.01<gap and (j-i)*.01<maxl:
            if on[j]: last=j
            j+=1
        if (last-i)*.01>=minl: ev.append((max(0,i*k-int(pre*SR)),min(len(x),last*k+int(post*SR)),e[i:last+1].max()))
        i=j+1
    return ev
def shot(name,x,peak=.8,fi=.004,fo=.08,lo=60,hi=None):
    x=filt(x,lo,hi); x=x*(peak/(np.abs(x).max()+1e-9)); a=int(fi*SR); b=min(int(fo*SR),len(x)//2); x[:a]*=np.linspace(0,1,a)[:,None]; x[-b:]*=np.linspace(1,0,b)[:,None]**1.5; save('shot_'+name,x.astype('float32')); return f'{name} {len(x)/SR:.2f}s'
def cut(i,a,d): x=rd(i); return x[int(a*SR):int((a+d)*SR)]
def shots(g):
    o=[]
    if g=='creak': x=filt(rd('397620'),90); ev=sorted(events(x,-18),key=lambda v:-v[2])[:9]; o=[shot(f'creak_{k}',x[a:b],fo=.12) for k,(a,b,_) in enumerate(ev)]
    if g=='step': x=filt(rd('459970'),45); ev=sorted(events(x,-22,.03,.45,.06,.01,.16),key=lambda v:-v[2])[:14]; o=[shot(f'step_{k}',x[a:b],.7,.002,.10,45,5200) for k,(a,b,_) in enumerate(ev)]
    if g=='gull':
        x=filt(rd('738675'),500); ev=[v for v in sorted(events(x,-14,.25,3.2,.35,.03,.3),key=lambda v:-v[2])][:9]; o=[shot(f'gull_{k}',x[a:b],.75,.01,.25,500) for k,(a,b,_) in enumerate(ev)]; o.append(shot('gull_9',rd('479595'),.75,.02,.4,450)); o.append(shot('gull_a',rd('561797'),.6,.02,.6,450))
    if g=='door': latch=rd('213404'); c=cut('473794',0,3.0); o=[shot('door_open_0',c,.6,.01,.5)]; y=cut('473794',3.4,1.3); z=np.zeros((int(2.1*SR),2),'float32'); z[:len(y)]+=y/np.abs(y).max()*.45; p=int(1.0*SR); z[p:p+len(latch)]+=(latch/np.abs(latch).max())[:len(z)-p]; o.append(shot('door_close_0',z,.8)); w=filt(rd('397620'),150); ev=sorted(events(w,-18,.3,1.2),key=lambda v:-v[2])[:3]; o+= [shot(f'window_{k}',w[a:b],.55,.01,.2,150) for k,(a,b,_) in enumerate(ev)]; o.append(shot('chest_0',rd('573654'),.6,.01,.25,80,9000)); t=latch[:int(.35*SR)]; o.append(shot('shutter_0',resample_poly(t,100,150,axis=0),.6,.001,.08,300)); u=latch[np.abs(latch[:,0]).argmax()-200:][:int(.05*SR)]; o.append(shot('ui_0',u,.4,.001,.03,300,3500))
    if g=='misc':
        o=[shot('ignite_0',rd('423811'),.6,.004,.3,120),shot('blow_0',rd('656818')[:int(1.4*SR)],.5,.01,.3,180),shot('blow_1',rd('242867'),.45,.01,.2,150),shot('reel_0',rd('831928'),.45,.01,.3,200,8000),shot('plop_0',rd('683102')[:int(.8*SR)],.7),shot('plop_1',rd('398039'),.55,.01,.3,120,9000),shot('wings_0',rd('330967'),.6,.01,.2,140),shot('wings_1',rd('414671'),.5,.01,.2,200,7000),shot('splash_0',rd('398032'),.85,.002,.35,60)]
        for n,i,d,h in (('pour','482857',3.2,8000),('watering','532890',2.9,8000),('sizzle','587177',2.4,10000),('sail_drop','245839',2.2,None),('rope','145721',1.8,None)): x=filt(rd(i),90,h); e=np.array([rms(x[k:k+int(d*SR)]) for k in range(0,max(1,len(x)-int(d*SR)),SR//4)]); k=int(e.argmax())*SR//4; o.append(shot(n+'_0',x[k:k+int(d*SR)],.6,.05,.5,90))
        x=filt(rd('574153'),90,7000); k=int(np.abs(x).max(1).argmax()); k=max(0,k-int(.6*SR)); o.append(shot('rope_1',x[k:k+int(1.8*SR)],.5,.05,.4,90))
    if g=='thunder':
        def best(i,d,pre=.25): x=filt(rd(i),24); k=441; e=np.sqrt((x[:len(x)//k*k]**2).mean(1).reshape(-1,k).mean(1)); th=e.max()*.25; s=max(0,int(np.argmax(e>th))*k-int(pre*SR)); return x[s:s+int(d*SR)]
        o=[shot('thunder_near_0',best('434359',12),.92,.01,5,24),shot('thunder_near_1',best('191992',13),.9,.01,5,24),shot('thunder_near_2',best('546677',14),.9,.02,6,24)]; o+=[shot('thunder_far_0',best('581125',14,.8),.8,.4,6,24,2500),shot('thunder_far_1',rd('243782')[:16*SR],.8,1.2,7,24,1800),shot('thunder_far_2',best('486557',14,.8),.8,.4,6,24,2200),shot('thunder_far_3',best('267551',16,.8),.8,.5,6,24,2200)]
    return '\n'.join(o)
if __name__=='__main__':
    with ProcessPoolExecutor(3) as ex:
        a=[(n,ex.submit(mk,n)) for n in LOOPS]+[(g,ex.submit(shots,g)) for g in ('creak','step','gull','door','misc','thunder')]
        for n,f in a:
            try: print(f.result(),flush=True)
            except Exception as e: print('失敗',n,type(e).__name__,e,flush=True)
    open(f'{OUT}/gains.txt','w').write('\n'.join(['step .7','creak .8','gull .8','wings .5','ui .6','shutter .7','reel .6','sizzle .5','thunder_near 1','thunder_far .9','splash .9','rope .6','window .7','chest .7','door_open .7','door_close .8']))
