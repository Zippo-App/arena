"""Art of the elemental arena, built around the colliders of ARN_Elementale.

Elemental arena, one mesh per area. Positions are written in Unity coordinates (x, y up, z) and converted.

  blender -b --factory-startup -P Tools/Blender/arena_elementale.py -- ArtSource/Blender/ENV_Elementale_v001.blend
  blender -b ArtSource/Blender/ENV_Elementale_v001.blend -P Tools/Blender/arena_pipeline.py -- export
"""
import bpy,bmesh,math,random,sys,os
from mathutils import Vector,Matrix,Quaternion
OUT=os.path.abspath(sys.argv[-1]);bpy.ops.wm.read_factory_settings(use_empty=True)
U=lambda p:(-p[0],-p[2],p[1])
class M:
    def __init__(s): s.v=[];s.f=[];s.c=[]
    def add(s,vs,fs,col,glow=0):
        n=len(s.v);s.v+=[tuple(v) for v in vs]
        for i,f in enumerate(fs):
            c=col[i] if isinstance(col,list) else col;s.f.append([n+k for k in f]);s.c.append((*c,glow))
def mix(a,b,t): return tuple(x+(y-x)*t for x,y in zip(a,b))
def jit(q,c,k=.06):
    d=1+q.uniform(-k,k);return tuple(min(1,x*d) for x in c)
SAND,SAND2,MOSS,ROCK,ROCK2=(.74,.62,.44),(.66,.53,.37),(.47,.52,.33),(.55,.49,.42),(.44,.39,.35)
BAS,BAS2,RUST,DARK=(.36,.31,.33),(.29,.25,.28),(.52,.27,.22),(.17,.13,.15)
AMBER,LAVA,LAVA2=(1,.62,.14),(1,.36,.06),(1,.70,.20)
def hull(m,pts,col,glow=0,q=None,k=.05):
    b=bmesh.new()
    for p in pts: b.verts.new(p)
    r=bmesh.ops.convex_hull(b,input=b.verts[:]);bmesh.ops.delete(b,geom=[v for v in b.verts if not v.link_faces],context='VERTS')
    bmesh.ops.dissolve_limit(b,angle_limit=.09,verts=b.verts[:],edges=b.edges[:]);bmesh.ops.recalc_face_normals(b,faces=b.faces[:]);b.verts.index_update()
    m.add([v.co for v in b.verts],[[v.index for v in f.verts] for f in b.faces],[jit(q,col,k) for _ in b.faces] if q else col,glow);b.free()
def slab(m,c,rot,size,col,q,bev=.12,chip=.05,glow=0):
    "bevelled block in Unity space: center, turn around y in degrees, size"
    h=[x/2 for x in size];B=min(size)*bev;R=Matrix.Rotation(math.radians(rot),3,'Y');P=[]
    for sx in(-1,1):
        for sy in(-1,1):
            for sz in(-1,1):
                j=[1-q.uniform(0,chip) for _ in range(3)]
                for k in range(3):
                    p=Vector((sx*h[0]*j[0],sy*h[1]*j[1],sz*h[2]*j[2]))
                    for a,s in((0,sx),(1,sy),(2,sz)):
                        if a!=k: p[a]-=s*B
                    P.append(U(R@p+Vector(c)))
    hull(m,P,col,glow,q)
def cone(m,c,r,h,n,col,q,lean=(0,0),bands=((0,1),(.45,.62),(.8,.28)),top=0):
    a0=q.random()*6;vs=[];jj=[[q.uniform(.82,1.15) for _ in range(n)] for _ in bands]
    for k,(z,w) in enumerate(bands): vs+=[U((c[0]+lean[0]*z+math.cos(a0+i*2*math.pi/n)*r*w*jj[k][i],c[1]+z*h,c[2]+lean[1]*z+math.sin(a0+i*2*math.pi/n)*r*w*jj[k][i])) for i in range(n)]
    L=len(bands);fs=[[k*n+(i+1)%n,k*n+i,(k+1)*n+i,(k+1)*n+(i+1)%n][::-1] for k in range(L-1) for i in range(n)]
    vs.append(U((c[0]+lean[0],c[1]+h,c[2]+lean[1])));fs+=[[(L-1)*n+(i+1)%n,(L-1)*n+i,L*n][::-1] for i in range(n)]
    m.add(vs,fs,[jit(q,col,.09) for _ in fs],0)
def crystal(m,c,r,h,q,lean=(0,0),col=AMBER):
    a0=q.random()*6;n=5;vs=[]
    for z,w in((0,.75),(.62,1)): vs+=[U((c[0]+lean[0]*z+math.cos(a0+i*2*math.pi/n)*r*w,c[1]+z*h,c[2]+lean[1]*z+math.sin(a0+i*2*math.pi/n)*r*w)) for i in range(n)]
    vs.append(U((c[0]+lean[0],c[1]+h,c[2]+lean[1])))
    m.add(vs,[[i,(i+1)%n,n+(i+1)%n,n+i] for i in range(n)]+[[n+i,n+(i+1)%n,2*n] for i in range(n)],[mix(col,(1,.9,.6),.5 if i%2 else 0) for i in range(2*n)],1)
def done(m,name,fix=True):
    me=bpy.data.meshes.new(name);me.from_pydata(m.v,[],m.f);o=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(o)
    a=me.color_attributes.new('Col','BYTE_COLOR','CORNER')
    for p,c in zip(me.polygons,m.c):
        for l in p.loop_indices: a.data[l].color_srgb=c
        p.use_smooth=False
    if fix:
        b=bmesh.new();b.from_mesh(me);bmesh.ops.recalc_face_normals(b,faces=b.faces[:]);b.to_mesh(me);b.free()
    print(name,len(me.polygons),sum(len(p.vertices)-2 for p in me.polygons));return o
side=lambda x,z,q: x+q.uniform(-1.3,1.3)<0      # Terra on the left, Fuoco on the right, with a ragged border
# ---- floor: tiles on concentric rings; the gaps show what is below
m=M();q=random.Random(7);n=72
pt=lambda r,a,y:U((r*math.sin(a),y,r*math.cos(a)))
R=[2.9,4.3,5.9,7.4,9.2,10.8,12.7,14.4,16.4,18.2,20.2]
for k,(r0,r1) in enumerate(zip(R,R[1:])):
    N=max(10,int(2*math.pi*r1/1.9));off=q.random()
    for i in range(N):
        a0=(i+off)*2*math.pi/N;a1=a0+2*math.pi/N;am=(a0+a1)/2;rm=(r0+r1)/2;x,z=rm*math.sin(am),rm*math.cos(am);T=side(x,z,q)
        cut=q.random()<.22;parts=[(r0,(r0+r1)/2),((r0+r1)/2,r1)] if cut else [(r0,r1)]
        for u0,u1 in parts:
            g=.035;ga=g/u1;col=jit(q,q.choice((SAND,SAND,SAND2,MOSS if q.random()<.45 else SAND2)) if T else q.choice((BAS,BAS,BAS2,RUST if q.random()<.35 else BAS2)),.07)
            top=[pt(u0+g+.05,a0+ga+.05/u0,0),pt(u0+g+.05,a1-ga-.05/u0,0),pt(u1-g-.05,a1-ga-.05/u1,0),pt(u1-g-.05,am,0),pt(u1-g-.05,a0+ga+.05/u1,0)]
            low=[pt(u0+g,a0+ga,-.05),pt(u0+g,a1-ga,-.05),pt(u1-g,a1-ga,-.05),pt(u1-g,am,-.05),pt(u1-g,a0+ga,-.05)]
            e=mix(col,(1,1,1),.16);d=mix(col,(0,0,0),.25);m.add(top+low,[[0,1,2,3,4]]+[[5+j,5+(j+1)%5,(j+1)%5,j] for j in range(5)],[col,d,e,e,e,d],0)
# below the tiles: earth on one side, embers in some places on the other
for k in range(n):
    a0,a1=k*2*math.pi/n,(k+1)*2*math.pi/n
    for r0,r1 in zip([2]+R,R+[21]):
        x=r0*math.sin((a0+a1)/2);hot=x>2 and q.random()<.35
        m.add([pt(r0,a0,-.06),pt(r0,a1,-.06),pt(r1,a1,-.06),pt(r1,a0,-.06)],[[0,1,2,3]],LAVA if hot else ((.24,.19,.15) if x<0 else DARK),1 if hot else 0)
# lava veins, where the graybox had them
def vein(p,rot,L,w,seed):
    r=random.Random(seed);d=Vector((math.cos(rot),-math.sin(rot)));s=Vector((-d.y,d.x));K=9
    P=[Vector((p[0],p[1]))+d*(L*(i/K-.5))+s*(r.uniform(-.16,.16) if 0<i<K else 0) for i in range(K+1)]
    for ww,c,y,gl in((w,DARK,.004,0),(w*.62,LAVA,.010,1),(w*.25,LAVA2,.016,1)):
        vs=[]
        for i,c0 in enumerate(P):
            h=ww*math.sin(math.pi*(i+.25)/(K+.5))**.6
            for sg in(1,-1): t=c0+s*sg*h;vs.append(U((t.x,y,t.y)))
        m.add(vs,[[2*i,2*i+1,2*i+3,2*i+2] for i in range(K)],c,gl)
for i,(x,z,a) in enumerate(((3.5,2.6,110),(7.1,-2.6,70),(10.7,2.6,110),(14.3,-2.6,70))): vein((x,z),math.radians(a),4.4,.24,i)
for i,(x,z,a) in enumerate(((5.2,11.5,20),(13.5,8,75),(4.4,-12,150),(12.8,-10.5,40))): vein((x,z),math.radians(a),3.4,.16,i+9)
floor=done(m,'Pavimento')
bm=bmesh.new();bm.from_mesh(floor.data)
for f in bm.faces:
    if f.normal.z<-.01: f.normal_flip()
bm.to_mesh(floor.data);bm.free()
# ---- altar: height .4, radius 3; pillar 1.6 x 3 x 1.6 turned by 20 degrees
m=M();q=random.Random(3)
def drum(r,y0,y1,N,cols,bev=.06):
    for i in range(N):
        a0,a1=i*2*math.pi/N,(i+1)*2*math.pi/N;c=cols[0] if math.sin((a0+a1)/2)<0 else cols[1];c=jit(q,c,.05)
        vs=[pt(r,a0,y0),pt(r,a1,y0),pt(r,a1,y1-bev),pt(r,a0,y1-bev),pt(r-bev,a1,y1),pt(r-bev,a0,y1),U((0,y1,0))]
        m.add(vs,[[0,1,2,3],[3,2,4,5],[5,4,6]],[c,mix(c,(1,1,1),.18),c],0)
drum(3,-.05,.40,20,(SAND2,BAS2))
for i in range(40):
    a0,a1=i*2*math.pi/40+.02,(i+1)*2*math.pi/40-.02;L=math.sin((a0+a1)/2)<0
    m.add([pt(2.35,a0,.408),pt(2.35,a1,.408),pt(2.5,a1,.408),pt(2.5,a0,.408)],[[0,1,2,3]],AMBER if L else LAVA,1)
    if i%5==0: m.add([pt(1.55,a0,.408),pt(2.2,(a0+a1)/2-.05,.408),pt(2.2,(a0+a1)/2+.05,.408)],[[0,2,1]],AMBER if L else LAVA,1)
for lx,c,c2 in((-.39,ROCK,SAND2),(.39,BAS2,RUST)):
    r=Matrix.Rotation(math.radians(20),3,'Y')
    for y,h,w in((.62,.46,.78),(1.42,1.05,.68),(2.45,.92,.64)):
        o=r@Vector((lx*(w/.78),0,0));slab(m,(o.x,y,o.z),20,(w,h,1.56*(w/.78)),c if h<1 else c2,q,.10,.03)
crystal(m,(-.35,2.85,.12),.24,1.05,q,(-.1,0));crystal(m,(.35,2.85,-.12),.24,1.05,q,(.1,0),LAVA)
crystal(m,(-.05,2.8,.35),.13,.6,q,(0,.12));crystal(m,(.05,2.8,-.38),.13,.6,q,(0,-.12),LAVA)
done(m,'Altare')
# ---- walls: 28 segments, 4.7 x 3.3 or 2.5 x 0.9, inner face at 19.85 m
m=M();q=random.Random(11)
for i in range(28):
    a=math.radians(i*360/28);tall=i%2==0;fire=i<=14;top=2.9 if tall else 2.5;ca,sa=math.cos(a),math.sin(a);deg=math.degrees(a)
    def at(x,y,z): return(20.3*sa+x*ca+z*sa,y,20.3*ca-x*sa+z*ca)
    cols=(BAS,BAS2,RUST) if fire else (SAND2,ROCK,ROCK2)
    slab(m,at(0,.28,-.02),deg,(4.75,.62,.98),mix(cols[1],(0,0,0),.15),q,.10,.02)
    if fire:
        for k in range(4): slab(m,at(-1.76+k*1.17,(top+.55)/2,0),deg,(1.10,top-.55,.86),cols[0] if (k+i)%3 else cols[1],q,.09,.03)
        for k in range(3): slab(m,at(-1.17+k*1.17,1.45,-.05),deg,(.07,1.35,.74),LAVA if k!=1 else LAVA2,q,.1,.0,1)
    else:
        y=.58;row=0
        while y<top-.2:
            h=min(q.uniform(.55,.8),top-y);x=-2.34;
            while x<2.3:
                w=min(q.uniform(.9,1.7),2.34-x)
                if 2.34-x-w<.5: w=2.34-x
                slab(m,at(x+w/2,y+h/2,q.uniform(-.03,.05)),deg,(w-.03,h-.03,.86),q.choice(cols),q,.12,.05);x+=w
            y+=h
        for k in range(2):
            x=q.uniform(-1.8,1.8);p=at(x,.55,-.38);crystal(m,p,.10,q.uniform(.4,.7),q,(q.uniform(-.12,.12)-sa*.1,-ca*.1))
    if tall:
        slab(m,at(0,top+.1,0),deg,(4.6,.34,1.05),cols[1],q,.12,.03)
        for s in(-1,1): slab(m,at(s*2.05,top/2+.3,-.02),deg,(.5,top+.75,1.0),cols[2],q,.12,.03)
done(m,'Mura')
# ---- cover: rocks on the side of Terra, columns on the side of Fuoco
m=M();q=random.Random(5)
for x,z,d1,X,Z,d2 in((-6.5,7.5,25,-7.4,8.4,60),(-9.5,0,65,-10.4,.9,90),(-6.5,-7.5,105,-7.4,-6.6,120)):
    r=Matrix.Rotation(math.radians(d1),3,'Y')
    for lx,w,h,c in((-.62,1.36,1.8,ROCK),(.66,1.28,1.52,SAND2)):
        o=r@Vector((lx,0,0));slab(m,(x+o.x,h/2,z+o.z),d1,(w,h,1.8),c,q,.20,.10)
    slab(m,(X,1.5,Z),d2,(1.3,3.0,1.3),ROCK2,q,.20,.10);slab(m,(X,2.2,Z),d2+8,(1.36,.35,1.36),MOSS,q,.2,.08)
    o=r@Vector((.7,1.4,.2));crystal(m,(x+o.x,1.4,z+o.z),.17,.8,q,(.15,.1));o=r@Vector((.9,1.4,-.25));crystal(m,(x+o.x,1.4,z+o.z),.11,.5,q,(.18,-.1))
    o=r@Vector((-.3,1.7,.1));slab(m,(x+o.x,1.72,z+o.z),d1+20,(1.0,.24,1.1),MOSS,q,.25,.1)
for x,z in((6.5,7.5),(9.5,0),(6.5,-7.5)):
    def oct(y0,y1,r0,r1,c,g=0):
        P=[U((x+math.cos(math.pi/8+k*math.pi/4)*r,y,z+math.sin(math.pi/8+k*math.pi/4)*r)) for y,r in((y0,r0),(y1,r1)) for k in range(8)];hull(m,P,c,g,q,.05)
    oct(0,.5,.93,.88,BAS2);oct(.5,1.45,.76,.74,BAS);oct(1.45,1.58,.70,.70,LAVA,1);oct(1.58,2.55,.74,.76,BAS);oct(2.55,3.2,.80,.95,RUST);oct(3.2,3.24,.72,.72,LAVA2,1)
    for k in range(4):
        a=k*math.pi/2+.4;slab(m,(x+math.cos(a)*.73,1.02,z+math.sin(a)*.73),-math.degrees(a),(.08,.7,.10),LAVA,q,.1,0,1)
done(m,'Ripari')
# ---- horizon, far from the walls and without collisions
m=M();q=random.Random(21)
for i in range(46):
    a=i*2*math.pi/46+q.uniform(-.05,.05);r=q.uniform(29,62);x,z=r*math.sin(a),r*math.cos(a);f=x>0;h=q.uniform(6,13)*(r/40)*(1.2 if i%4==0 else .8)
    far=(r-29)/33;haze=(.62,.52,.52);c=mix((BAS2 if q.random()<.7 else RUST) if f else q.choice((ROCK,SAND2,ROCK2)),haze,.25+.45*far)
    if f and i%5==0:   # volcano
        cone(m,(x,-6,z),r*.20,h*1.25+6,9,c,q,bands=((0,1),(.4,.62),(.86,.30)));m.add([U((x+math.cos(k*math.pi/4)*r*.05,h*1.08-1,z+math.sin(k*math.pi/4)*r*.05)) for k in range(8)],[list(range(8))],LAVA,1)
    elif f: cone(m,(x,-6,z),q.uniform(2.4,4.5)*(r/40),h+6,6,c,q,(q.uniform(-2,2),q.uniform(-2,2)))
    else:
        w=q.uniform(3.2,5.5)*(r/42)      # table mountains with a leaning step
        for k in range(2):
            g=1-.38*k;p=(x+k*q.uniform(-w,w)*.8,-6,z+k*q.uniform(-w,w)*.8);H=(h+6)*g
            cone(m,p,w*g,H,8,mix(c,(1,1,1),.08*k),q,(q.uniform(-1,1),q.uniform(-1,1)),((0,1.15),(.45,.92),(.52,.74),(.93,.60),(.985,.50)))
m.add([U((math.cos(k*math.pi/16)*r,-3,math.sin(k*math.pi/16)*r)) for r in(20.5,90) for k in range(32)],[[k,(k+1)%32,32+(k+1)%32,32+k] for k in range(32)],[mix((.45,.36,.30) if math.cos((k+.5)*math.pi/16)<0 else (.26,.20,.22),(.62,.52,.52),.35) for k in range(32)],0)
o=done(m,'Orizzonte')
bm=bmesh.new();bm.from_mesh(o.data)
for f in bm.faces:
    if len(f.verts)==4 and abs(f.normal.z)>.99 and f.calc_center_median().z<-2.9 and f.normal.z<0: f.normal_flip()
    if len(f.verts)==8 and f.normal.z<0: f.normal_flip()
bm.to_mesh(o.data);bm.free()
bpy.ops.wm.save_as_mainfile(filepath=OUT)
