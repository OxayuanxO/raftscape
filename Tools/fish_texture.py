# 鯖魚貼圖：U 為頭到尾，V 0=背 .8*.5=腹（左右對稱）；V .82–1 為魚鰭
import sys,numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter as G
out=sys.argv[1]; W,H=2048,1024; r=np.random.default_rng(3); u,v=np.meshgrid((np.arange(W)+.5)/W,(np.arange(H)+.5)/H); C=lambda *a:np.array(a,float)
body=v<.81; t=np.clip(v/.80,0,1); a=np.abs(((t+.5)%1)-.5)*2  # 0 背 → 1 腹
n=lambda s,k=0:(lambda x:(x-x.mean())/x.std())(G(r.standard_normal((H,W)),s,mode='wrap'))
back,side,belly=C(.055,.115,.125),C(.47,.50,.49),C(.72,.70,.66)
m=lambda e0,e1,x:np.clip((x-e0)/(e1-e0),0,1)**2*(3-2*np.clip((x-e0)/(e1-e0),0,1))
col=back+(side-back)*m(.26,.48,a+n(18)*.012)[...,None]; col=col+(belly-col)*m(.58,.86,a)[...,None]
wav=np.sin(u*2*np.pi*27+np.sin(a*17+n(40)*.8)*1.5+n(30)*.5); st=m(.05,.65,wav)*(1-m(.34,.46,a+n(14)*.02))*m(.20,.26,u); col*=(1-.80*st)[...,None]
irid=np.sin(u*9+a*6+n(60)*.6); col+=np.stack([irid*.018,-irid*.004,-irid*.016],-1)*(m(.28,.45,a)*(1-m(.75,.9,a)))[...,None]
# 鱗片
sx,sy=u*150,a*34; row=np.floor(sy); fx=(sx+.5*(row%2))%1-.5; fy=sy%1; d=np.sqrt(fx**2+(fy-.1)**2*.9); sc=m(.35,.62,d)*m(.23,.30,u)*body; col*=(1-.13*sc)[...,None]
# 頭：鰓蓋、嘴、眼
head=1-m(.19,.225,u-.03*np.cos(a*np.pi)); col=col*(1-.10*head)[...,None]; gill=np.exp(-((u-.205-.035*np.sin(a*np.pi)+.02)/.0045)**2)*m(.2,.35,a)*(1-m(.93,1,a)); col*=(1-.72*gill)[...,None]
pre=np.exp(-((u-.145-.02*np.sin(a*np.pi))/.003)**2)*m(.38,.46,a)*(1-m(.8,.9,a)); col*=(1-.4*pre)[...,None]
mouth=np.exp(-((a-.60-.5*(u-.03))/.018)**2)*(1-m(.062,.072,u)); col*=(1-.8*mouth)[...,None]
ex,ey=(u-.098)*1.0/.021,(a-.44)/.105; e=np.sqrt(ex**2+ey**2); col=np.where((e<1.12)[...,None],C(.10,.10,.09),col); col=np.where((e<1)[...,None],C(.62,.56,.36)*(1-.25*e[...,None]),col); col=np.where((e<.56)[...,None],C(.012,.012,.014),col)
# 魚鰭
f=(v-.82)/.18; ray=.5+.5*np.sin((u*160)+n(20)*.3); fin=C(.21,.20,.17)*(.65+.5*ray[...,None])*(1.05-.35*np.clip(f,0,1)[...,None]); col=np.where(body[...,None],col,fin); col*=(1+.035*n(1.2)+.05*n(9))[...,None]; col=np.clip(col,0,.95)
Image.fromarray((np.clip(col,0,1)**(1/2.2)*255).astype('uint8')).save(f'{out}/Fish_BC.png')
h=-sc*.8-gill*7-pre*2.5-mouth*4+np.where(e<1,np.sqrt(np.clip(1-e**2,0,1))*5,0)*body+np.where(body,0,ray*1.6)+G(n(2),1)*.12; h=G(h,.8); gx,gy=np.gradient(h,axis=1),np.gradient(h,axis=0); N=np.stack([-gx*.9,gy*.9,np.ones_like(h)],-1); N/=np.linalg.norm(N,axis=-1,keepdims=True); Image.fromarray(((N*.5+.5)*255).astype('uint8')).save(f'{out}/Fish_N.png')
sm=np.where(body,.50+.14*m(.3,.5,a)-.12*sc+.03*n(12),.42); sm=np.where(e<1,.9,sm)*np.ones_like(u); ao=1-.5*gill-.2*sc
M=np.stack([.20*m(.3,.5,a)*(1-m(.6,.85,a))*body*(e>1.1),np.clip(ao,0,1),np.zeros_like(u),np.clip(sm,0,1)],-1); Image.fromarray((np.clip(M,0,1)*255).astype('uint8'),'RGBA').save(f'{out}/Fish_M.png')
