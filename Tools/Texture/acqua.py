"""Realistic water for the abilities: sheets of frames for the splashes, and the tile of the current.

Needs numpy, scipy, numba and opencv-python-headless. Every sheet takes less than a minute.
The frames stay in the folder of the variable ACQUA, or in /tmp/acqua.

  python Tools/Texture/acqua.py spruzzo
  python Tools/Texture/acqua.py corona
  python Tools/Texture/acqua.py fogli Assets/_Arena/Art/VFX

The water leaves with a smooth field of speeds: while it flies it gathers by itself in threads and webs, then in drops.
In the sheets R and G are the normal on the card and B the foam, all three multiplied by the cover, which is A.
In the tile of the current R and G are the normal, B a web of foam and A streaks along V.
Arena/WaterParticles reads the sheets and Arena/WaterSurface reads the tile.
"""
import os,sys,numpy as np,numba as nb,cv2,math
CACHE=os.environ.get('ACQUA','/tmp/acqua'); os.makedirs(CACHE,exist_ok=True)
def rng(s): return np.random.default_rng(s)
@nb.njit(parallel=True,fastmath=True)
def onde(P,K,F,A,G):
    n=len(P); o=np.zeros(n,np.float32); g=np.zeros((n,P.shape[1]),np.float32)
    for i in nb.prange(n):
        for j in range(len(K)):
            a=F[j]
            for d in range(P.shape[1]): a+=K[j,d]*P[i,d]
            o[i]+=A[j]*math.sin(a)
            if G:
                c=A[j]*math.cos(a)
                for d in range(P.shape[1]): g[i,d]+=c*K[j,d]
    return o,g
def campo(P,f,seme,n=40,G=False,banda=.35):
    """rumore liscio di frequenza f (cicli per unita'), somma di onde"""
    R=rng(seme); D=P.shape[1]; k=R.normal(0,1,(n,D)); k/=np.linalg.norm(k,axis=1)[:,None]; k*=2*np.pi*f*np.exp(R.normal(0,banda,n))[:,None]
    return onde(P.astype('f4'),k.astype('f4'),R.uniform(0,6.28,n).astype('f4'),np.full(n,(2/n)**.5,'f4'),G)
@nb.njit(fastmath=True)
def versa(D,x,y,m):
    H,W=D.shape
    for i in range(len(x)):
        a=x[i]-.5; b=y[i]-.5; u=int(math.floor(a)); v=int(math.floor(b))
        if u<0 or v<0 or u>=W-1 or v>=H-1: continue
        fx=a-u; fy=b-v; q=m[i]; D[v,u]+=q*(1-fx)*(1-fy); D[v,u+1]+=q*fx*(1-fy); D[v+1,u]+=q*(1-fx)*fy; D[v+1,u+1]+=q*fx*fy
@nb.njit(fastmath=True)
def gocce(HH,x,y,r,sx,sy):
    """gocce tonde, un poco allungate nel verso del moto: altezza della calotta"""
    H,W=HH.shape
    for i in range(len(x)):
        R=r[i]; l=math.sqrt(sx[i]**2+sy[i]**2); e=1+min(l,2.); ux=sx[i]/(l+1e-6); uy=sy[i]/(l+1e-6); q=int(R*e+1.5)
        for v in range(max(0,int(y[i])-q),min(H,int(y[i])+q+1)):
            for u in range(max(0,int(x[i])-q),min(W,int(x[i])+q+1)):
                dx=u+.5-x[i]; dy=v+.5-y[i]; a=(dx*ux+dy*uy)/e; b=-dx*uy+dy*ux; d=(a*a+b*b)/(R*R)
                if d<1: 
                    h=R*math.sqrt(1-d)
                    if h>HH[v,u]: HH[v,u]=h
def fotogramma(D,G,SS,liscio=1.2,pieno=1.,neb=None):
    """da massa per pixel e gocce a: normale xy, schiuma, copertura, spessore"""
    b=lambda a,s:cv2.GaussianBlur(a,(0,0),s*SS)
    D=D*pieno; f=b(D,.45); m=b(D,liscio); cop=1-np.exp(-f*1.7); alt=np.sqrt(np.maximum(b(D,.8),0))*3.0*SS
    alt=np.maximum(alt,b(G,.35)*1.6); cop=np.maximum(cop,np.clip(b((G>0).astype('f4'),.3)*1.15,0,1))
    gx=cv2.Sobel(alt,cv2.CV_32F,1,0,ksize=3)/8; gy=cv2.Sobel(alt,cv2.CV_32F,0,1,ksize=3)/8; k=1/np.sqrt(1+gx*gx+gy*gy); nx,ny=-gx*k,gy*k
    fine=np.abs(f-m)/(m+.05); sch=np.clip(b(fine,1.)*1.1*np.clip(m*2.2,0,1),0,1); sp=np.clip(m*.5,0,4)
    if neb is not None: e=1-np.exp(-(b(neb,.5)*1.5+b(neb,5.)*.5)); sch=np.clip(sch+e*1.1,0,1); cop=1-(1-cop)*(1-e*.85); sch=np.where(cop>1e-3,sch,0)
    O=np.stack([nx*cop,ny*cop,sch*cop,cop,sp],-1); h,w=D.shape; return cv2.resize(O,(w//SS,h//SS),interpolation=cv2.INTER_AREA)
def spruzzo(nome,N=500000,T=40,px=256,SS=2,apri=1.,su=.25,g=5.2,seme=1,cono=None,vita=1.05,vel=6.5,ng=700,anco=.5,massa=.24):
    """scoppio d'acqua in un cartello largo 2 unita'. Un velo che si allarga, si strappa e si raccoglie in fili (gli zeri di un rumore liscio), poi in gocce. anco = altezza dell'origine dal basso"""
    R=rng(seme)
    def lancio(n,gocce_=False):
        z=R.uniform(-1,1,n) if cono is None else R.uniform(math.cos(cono),1,n); a=R.uniform(0,6.2832,n); r=np.sqrt(1-z*z); u=np.stack([r*np.cos(a),z,r*np.sin(a)],1).astype('f4')
        gu=R.random(n); q=np.where(gu<.62,1-.10*R.random(n)**2,np.where(gu<.85,.62+.06*R.random(n),R.random(n)*.95)).astype('f4'); P=np.c_[u,q[:,None]*.55]
        A1,_=campo(P,.8,seme+1,60); n1,g1=campo(P,1.05,seme+2,40,True); n2,g2=campo(P,2.7,seme+3,50,True); h=lambda n_,g_,e:-(n_/((g_[:,:3]**2).sum(1)+e))[:,None]*g_[:,:3]
        s_=vel*(.12+.88*q)*np.exp(.30*A1+.08*n1); return u,s_,h(n1,g1,6.),h(n2,g2,30.),n2,q
    k=6.; ap=np.array([apri,1,apri]); u,s,h1,h2,n2,q=lancio(N); ug,sg,k1,k2,_,qg=lancio(ng); sg=sg*R.uniform(.8,1.25,ng); rg=np.exp(R.normal(0,.55,ng))*1.15*SS*px/256; tg=vita*R.uniform(.55,1.25,ng); e4=R.normal(0,.05,(ng,3)); O=[]; W=px*SS; sc=W/2; mk=W*W/N; nn=15000; uf,sf,f1,f2,_,qf=lancio(nn); sf=sf*np.exp(R.normal(0,.35,nn)); ef=R.normal(0,.10,(nn,3)); mf=np.exp(R.normal(0,.9,nn)); tf=vita*R.uniform(.25,.95,nn)
    for i in range(T):
        t=(i+.6)/T*vita; S=(1-math.exp(-k*t))/k; x=t/vita; c1=.95*(1-math.exp(-x*9)); c2=.8*(1-math.exp(-max(x-.04,0)*7)); caduta=np.array([0,.31*g*t*t,0])
        d=u+h1*c1+h2*c2; d[:,1]+=su; X=d*s[:,None]*ap*S-caduta; w=math.exp(-4.2*x**1.2)*3*(.3+S*S*4)*min(1,(1-x)*3); D=np.zeros((W,W),'f4'); versa(D,(X[:,0]*sc+W/2).astype('f4'),(W-(X[:,1]*sc+W*anco)).astype('f4'),np.full(N,mk*massa*w,'f4'))
        d=ug+k1*c1+k2*c2+e4; d[:,1]+=su; V=d*sg[:,None]*ap; Y=V*S-caduta; vv=V*math.exp(-k*t); vy=vv[:,1]-g*t*.62; G=np.zeros((W,W),'f4'); r=rg*np.clip((tg-t)/tg*2.5,0,1)*np.clip((x-.03)/.16,0,1); z=r>.35*SS; gocce(G,(Y[z,0]*sc+W/2),(W-(Y[z,1]*sc+W*anco)),r[z],vv[z,0]*.22,-vy[z]*.22)
        d=uf+f1*c1*.8+ef; d[:,1]+=su; Y=d*sf[:,None]*ap*S-caduta*.8; F=np.zeros((W,W),'f4'); versa(F,(Y[:,0]*sc+W/2).astype('f4'),(W-(Y[:,1]*sc+W*anco)).astype('f4'),(mf*np.clip((tf-t)/tf*2,0,1)*min(1,x/.03)).astype('f4')); O.append(fotogramma(D,G,SS,neb=F))
    np.save(f'{CACHE}/{nome}.npy',np.array(O,'f4')); return O
def flusso():
    from scipy.spatial import cKDTree
    N=512; R=np.random.default_rng(4); fy,fx=np.meshgrid(np.fft.fftfreq(N)*N,np.fft.fftfreq(N)*N,indexing='ij')
    def rum(f,al,banda=.55,s=0):
        r=np.random.default_rng(s); k=np.sqrt((fx/al)**2+(fy*al)**2)+1e-6; F=np.exp(-(np.log(k/f)/banda)**2)*(k>.4); a=np.fft.ifft2(np.fft.fft2(r.normal(0,1,(N,N)))*F).real; return a/a.std()
    # al>1: strisce lunghe lungo V
    h=rum(5,1.5,.5,1)*1.0+rum(12,1.7,.5,2)*.42+rum(30,1.5,.5,3)*.15+rum(70,1.2,.5,7)*.05; rid=-np.abs(rum(7,1.9,.5,4))*.8; h=h+rid
    g=lambda a,ax:(np.roll(a,-1,ax)-np.roll(a,1,ax))/2
    gx,gy=g(h,1)*9,g(h,0)*9; k=1/np.sqrt(1+gx**2+gy**2)
    P=R.random((150,2)); T=cKDTree(P,boxsize=1); y,x=np.mgrid[0:N,0:N]/N; wx=x+.020*rum(5,1,.5,5)+.007*rum(16,1,.5,8); wy=y+.028*rum(4,1,.5,6)+.007*rum(16,1,.5,9); d,_=T.query(np.stack([wx%1*.999999,wy%1*.999999],-1),k=2)
    e=(d[...,1]-d[...,0])*13; rete=np.clip(1-e*1.7,0,1)**1.1; rete=np.clip(rete*(.75+.35*rum(6,1,.6,10))+.10*rum(45,1,.5,11)*rete,0,1)
    st=np.clip(.5+.22*rum(9,2.6,.55,12)+.12*rum(24,2.6,.5,13),0,1)
    F=np.stack([-gx*k*.5+.5,-gy*k*.5+.5,rete,st],-1).astype('f4'); return F[::-1]   # in Unity V sale, le righe di un'immagine scendono


def foglio(nome,colonne,dove):
    """un foglio di fotogrammi; i bordi di ognuno si spengono, cosi' non si toccano"""
    O=np.load(f'{CACHE}/{nome}.npy'); n,h,w=O.shape[:3]; y,x=np.mgrid[0:h,0:w]; O=O*np.clip(np.minimum.reduce([x,w-1-x,y,h-1-y])/(w*.06),0,1)[None,...,None]
    F=np.concatenate([np.clip(O[...,:2]*.5+.5,0,1),np.clip(O[...,2:4],0,1)],-1); r=-(-n//colonne); I=np.zeros((r*h,colonne*w,4),'f4'); I[...,:2]=.5
    for i in range(n): I[i//colonne*h:(i//colonne+1)*h,i%colonne*w:(i%colonne+1)*w]=F[i]
    salva(I,dove)
def salva(I,dove): cv2.imwrite(dove,(np.clip(I,0,1)[...,[2,1,0,3]]*255+.5).astype('u1')); print(dove,I.shape)
if __name__=='__main__':
    k=sys.argv[1]
    if k=='spruzzo': spruzzo('spruzzo')
    elif k=='corona': spruzzo('corona',cono=.95,su=.35,g=7,vel=7.5,anco=.08,seme=5,vita=1.1)
    elif k=='fogli':
        for n,c in(('spruzzo',8),('corona',8)): foglio(n,c,f'{sys.argv[2]}/VFX_Acqua_{n.capitalize()}_Mask.png')
        salva(flusso(),f'{sys.argv[2]}/VFX_Acqua_Corrente_Mask.png')
