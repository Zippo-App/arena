"""Realistic fire for the abilities: a small simulation of hot gas, and the sheets of frames that the game shows.

Needs numpy, scipy, numba, opencv-python-headless and pillow. Every simulation takes two or three minutes.
The frames stay in the folder of the variable FIAMME, or in /tmp/fiamme.

  python Tools/Texture/fiamme.py lingua F=48 pre=34 X=84 Z=168 vort=.15 raff=.036 buo=.42 getto=1.4 sub=4
  python Tools/Texture/fiamme.py cometa F=32 pre=20 X=64 Z=160 raggio=.13 vento=1.9 raff=.02 vort=.12 agita=.16 spinta=.03 sub=5
  python Tools/Texture/fiamme.py scoppio F=40 X=128 vort=.2 dur=4 spinta=.62 buo=.17 raff=.028 fumo=.015
  python Tools/Texture/fiamme.py scoppiob F=40 X=112 vort=.25 dur=3 spinta=.55 buo=.25 raff=.034 fumo=.015
  python Tools/Texture/fiamme.py fogli Assets/_Arena/Art/VFX

raff: how fast it cools down. buo: how much it rises. vort: how much it curls. spinta: how much it swells.
In the sheets R is the square root of the heat over 7, G the smoke in the light, A how much it covers. Arena/FireCards and
Arena/FireParticles read them.
"""
import os, sys, time

import numpy as np
from numba import njit,prange; from scipy.fft import dctn,idctn
CACHE = os.environ.get('FIAMME', '/tmp/fiamme')
os.makedirs(CACHE, exist_ok=True)
nome=sys.argv[1]; P=dict(a.split('=') for a in sys.argv[2:] if '=' in a); g=lambda k,d: type(d)(P.get(k,d))
@njit(parallel=True,fastmath=True,cache=True)
def adv(q,u,v,w,dt):
    X,Y,Z=q.shape; o=np.empty_like(q)
    for i in prange(X):
        for j in range(Y):
            for k in range(Z):
                x=min(max(i-dt*u[i,j,k],0.),X-1.001); y=min(max(j-dt*v[i,j,k],0.),Y-1.001); z=k-dt*w[i,j,k]
                z=min(max(z,0.),Z-1.001); a=int(x);b=int(y);c=int(z); fx=x-a;fy=y-b;fz=z-c
                o[i,j,k]=((q[a,b,c]*(1-fx)+q[a+1,b,c]*fx)*(1-fy)+(q[a,b+1,c]*(1-fx)+q[a+1,b+1,c]*fx)*fy)*(1-fz)+((q[a,b,c+1]*(1-fx)+q[a+1,b,c+1]*fx)*(1-fy)+(q[a,b+1,c+1]*(1-fx)+q[a+1,b+1,c+1]*fx)*fy)*fz
    return o
@njit(parallel=True,fastmath=True,cache=True)
def limita(r,q,u,v,w,dt):
    """tiene il risultato fra i valori vicini al punto di partenza"""
    X,Y,Z=q.shape
    for i in prange(X):
        for j in range(Y):
            for k in range(Z):
                a=int(min(max(i-dt*u[i,j,k],0.),X-1.001)); b=int(min(max(j-dt*v[i,j,k],0.),Y-1.001)); c=int(min(max(k-dt*w[i,j,k],0.),Z-1.001)); lo=hi=q[a,b,c]
                for d in range(1,8): x=q[a+(d&1),b+((d>>1)&1),c+(d>>2)]; lo=min(lo,x); hi=max(hi,x)
                r[i,j,k]=min(max(r[i,j,k],lo),hi)
def mac(q,u,v,w,dt):
    f=adv(q,u,v,w,dt); r=(f+.5*(q-adv(f,u,v,w,-dt))).astype('f4'); limita(r,q,u,v,w,dt); return r
def grad(p): return [np.gradient(p,axis=a) for a in range(3)]
class Sim:
    def __init__(s,X,Y,Z):
        s.n=(X,Y,Z); z=lambda:np.zeros(s.n,'f4'); s.u,s.v,s.w,s.T,s.S=z(),z(),z(),z(),z()
        k=[np.cos(np.pi*np.arange(m)/m) for m in s.n]; s.L=2*(k[0][:,None,None]+k[1][None,:,None]+k[2][None,None,:]-3); s.L[0,0,0]=1; s.t=0
    def pressione(s,div0=None):
        d=sum(np.diff(q,axis=a,prepend=0) for a,q in enumerate((s.u,s.v,s.w)))
        if div0 is not None: d=d-div0
        p=idctn(dctn(d,type=2,workers=2)/s.L,type=2,workers=2).astype('f4'); 
        for a,q in enumerate((s.u,s.v,s.w)): q-=np.diff(p,axis=a,append=np.take(p,[-1],a))
        s.u[-1]=0; s.v[:,-1]=0; s.w[:,:,-1]=0
    def passo(s,dt,buo,vort,raff,fumo,div0=None,vento=0.):
        wx=np.gradient(s.w,axis=1)-np.gradient(s.v,axis=2); wy=np.gradient(s.u,axis=2)-np.gradient(s.w,axis=0); wz=np.gradient(s.v,axis=0)-np.gradient(s.u,axis=1)
        m=np.sqrt(wx*wx+wy*wy+wz*wz); a,b,c=grad(m); l=np.sqrt(a*a+b*b+c*c)+1e-4; a/=l;b/=l;c/=l
        s.u+=dt*vort*(b*wz-c*wy); s.v+=dt*vort*(c*wx-a*wz); s.w+=dt*vort*(a*wy-b*wx)+dt*buo*s.T
        s.pressione(div0); u,v,w=s.u,s.v,s.w; s.w=w=w+np.float32(vento)
        s.T=mac(s.T,u,v,w,dt); s.S=mac(s.S,u,v,w,dt); s.u,s.v,s.w=mac(u,u,v,w,dt),mac(v,u,v,w,dt),mac(w,u,v,w,dt)
        s.w=s.w-np.float32(vento); s.T=np.maximum(0,s.T-dt*raff*(g('spegne',.45)+s.T**2)); s.S=np.maximum(0,s.S*(1-dt*fumo)+dt*raff*.25*(s.T>.02)*np.clip(.6-s.T,0,1)); s.t+=dt
def resa(s,kT=.5,kS=.10):
    """lungo y: il calore emette, la fuliggine copre; luce della fuliggine dall'alto"""
    T,S=s.T,s.S; om=np.exp(-.05*np.cumsum(S[:,:,::-1],2)[:,:,::-1]); X,Y,Z=T.shape; tr=np.ones((X,Z)); E=np.zeros((X,Z)); H=np.zeros((X,Z)); G=np.zeros((X,Z))
    for j in range(Y):
        q=np.clip(T[:,j],0,1.6); a=1-np.exp(-(kS*S[:,j]+g('kA',.35)*np.minimum(q,.55))); E+=tr*(1-np.exp(-g('kA',.35)*np.minimum(q,.55)))*g('kE',3.2)*q**g('esp',2.2); G+=tr*a*om[:,j]; tr*=1-a
    return np.stack([E,G,1-tr],-1).transpose(1,0,2)[::-1]
rng=np.random.default_rng(g('seme',3))
def rumore(n,sc,t,seed):
    """rumore liscio che scorre nel tempo"""
    r=np.random.default_rng(seed); o=np.zeros(n)
    for _ in range(14): k=r.normal(0,1/sc,len(n)); ph=r.uniform(0,6.28); om=r.normal(0,1.2); o+=np.cos(sum(k[i]*np.arange(n[i]).reshape([-1 if j==i else 1 for j in range(len(n))]) for i in range(len(n)))+ph+om*t)
    return o/3.7
if nome == 'fogli':
    import cv2
    from PIL import Image
    USCITA = sys.argv[2]
    def fai(nome,uscita,col,righe,cw,ch,loop=0,n=None,base=False,sfuma=.08):
        O=np.load(f'{CACHE}/{nome}.npy').astype('f4')
        if loop: k=len(O)-loop; w=np.linspace(0,1,k)[:,None,None,None]; O[:k]=O[:k]*w+O[loop:]*(1-w); O=O[:loop]
        if n: O=O[:n]
        assert len(O)==col*righe,(nome,len(O)); h,w=O.shape[1:3]; y,x=np.mgrid[0:h,0:w]; m=np.clip(np.minimum.reduce([x,w-1-x,y,(h-1-y)*(99 if base else 1)])/(w*sfuma),0,1); m=m*m*(3-2*m); O*=m[None,...,None]
        A=np.zeros((righe*ch,col*cw,4),'f4')
        for i,f in enumerate(O):
            q=np.clip(cv2.resize(f,(cw,ch),interpolation=cv2.INTER_CUBIC if cw>w else cv2.INTER_AREA),0,None); r,c=divmod(i,col); A[r*ch:(r+1)*ch,c*cw:(c+1)*cw]=np.stack([np.sqrt(np.clip(q[...,0]/7,0,1)),np.clip(q[...,1]*1.0,0,1),0*q[...,0],np.clip(q[...,2],0,1)],-1)
        Image.fromarray((A*255+.5).astype('u1')).save(f'{USCITA}/{uscita}.png',optimize=True); print(uscita,A.shape)
    fai('lingua','VFX_Fuoco_Fiamma_Mask',8,6,128,256,48,base=True)
    fai('cometa','VFX_Fuoco_Cometa_Mask',8,4,128,320,32)
    fai('scoppiob','VFX_Fuoco_Sbuffo_Mask',8,5,160,160)
    fai('scoppio','VFX_Fuoco_Scoppio_Mask',8,5,192,192)
    sys.exit()
t0=time.time()
if nome.startswith('lingua'):
    n=(g('X',72),g('X',72),g('Z',144)); s=Sim(*n); X,Y,Z=n; x,y=np.meshgrid(np.arange(X)-X/2+.5,np.arange(Y)-Y/2+.5,indexing='ij'); r=np.hypot(x,y); R=X*g('raggio',.17); sub=g('sub',3); F=g('F',64); pre=g('pre',30); O=[]
    for f in range(-pre,F+16):
        for k in range(sub):
            t=(f+k/sub)*.16; b=np.clip(1.25-r/R+.55*rumore((X,Y),R*.55,t*2.2,5)-np.clip(r/R-1,0,9)*2,0,1); q=np.clip(b[:,:,None]*1.0-((np.arange(14)-4)/8.)[None,None]**2,0,1); s.T[:,:,:14]=np.maximum(s.T[:,:,:14],q*1.3); s.S[:,:,:3]=0; s.w[:,:,:14]=np.maximum(s.w[:,:,:14],q*g('getto',1.2))
            s.u+=.05*rumore((X,Y),9,t*1.7,8)[:,:,None]*(np.arange(Z)/Z); s.passo(.55,g('buo',.62),g('vort',.42),g('raff',.055),g('fumo',.05))
        if f>=0: O.append(resa(s))
elif nome.startswith('cometa'):
    # una palla di fuoco ferma nel vento: di fianco e da dietro
    n=(g('X',72),g('X',72),g('Z',160)); s=Sim(*n); X,Y,Z=n; q=np.stack(np.meshgrid(*[np.arange(m)-m/2+.5 for m in n],indexing='ij'),-1); q[...,2]+=Z/2-X*.36; r=np.linalg.norm(q,axis=-1); R=X*g('raggio',.2); sub=g('sub',3); F=g('F',48); pre=g('pre',30); O=[]; O2=[]; d=q/np.maximum(r,1)[...,None]; B=slice(0,int(X*.36+R*3))
    for f in range(-pre,F+12):
        for k in range(sub):
            t=(f+k/sub)*.16; nz=np.zeros((X,Y,B.stop)); nz=rumore((X,Y,B.stop),R*.55,t*1.6,21); b=np.clip(1.4-r[:,:,B]/R+.32*nz,0,1).astype('f4')
            s.T[:,:,B]=np.maximum(s.T[:,:,B],b*1.4); s.u[:,:,B]+=b*g('agita',.5)*rumore((X,Y,B.stop),R*.6,t*2,31); s.v[:,:,B]+=b*g('agita',.5)*rumore((X,Y,B.stop),R*.6,t*2,32); s.w[:,:,B]+=b*(g('agita',.5)*rumore((X,Y,B.stop),R*.6,t*2,33)-g('frena',.25))
            dv=np.zeros(n,'f4'); dv[:,:,B]=b*g('spinta',.06); s.passo(.55,0.,g('vort',.15),g('raff',.055),g('fumo',.05),dv,g('vento',2.2))
        if f>=0:
            O.append(resa(s)); T0,S0=s.T,s.S; s.T=np.ascontiguousarray(T0.transpose(0,2,1)); s.S=np.ascontiguousarray(S0.transpose(0,2,1)); O2.append(resa(s)); s.T,s.S=T0,S0
    np.save(f'{CACHE}/{nome}_dietro.npy',np.array(O2,'f4'))
elif nome.startswith('scoppio'):
    N=g('X',112); s=Sim(N,N,N); X=N; q=np.stack(np.meshgrid(*[np.arange(N)-N/2+.5]*3,indexing='ij'),-1); q[...,2]+=N*.10; r=np.linalg.norm(q,axis=-1); O=[]; F=g('F',48); R=N*.085; d=q/np.maximum(r,1)[...,None]
    nz=rumore((N,N,N),R*.45,0,11)+.6*rumore((N,N,N),R*.22,0,12)
    for f in range(F):
        for k in range(3):
            t=f+k/3
            if t<g('dur',2.4): b=np.clip(1.5-r/R/(1+.35*t)+.8*nz,0,1); s.T=np.maximum(s.T,b*1.7); div=b*g('spinta',.55)
            else: div=np.zeros_like(r)
            s.passo(.6,g('buo',.10),g('vort',.45),g('raff',.05),g('fumo',.05),div.astype('f4')); 
            a=1-.6*.045; s.u*=a; s.v*=a; s.w*=a
        O.append(resa(s,.35,.09))
O=np.array(O,'f4'); np.save(f'{CACHE}/{nome}.npy',O); print(nome,O.shape,'max',O.max((0,1,2)).round(2),f'{time.time()-t0:.0f}s')
