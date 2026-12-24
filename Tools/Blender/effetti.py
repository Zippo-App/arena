"""Shapes of the ability effects.

Effect meshes: flat colours in the vertices, 1 m wide, on the ground (z up). Alpha 1 = glows, 0 = lit.

  blender -b --factory-startup -P Tools/Blender/effetti.py -- ArtSource/Blender/VFX_Forme_v001.blend
  blender -b ArtSource/Blender/VFX_Forme_v001.blend -P Tools/Blender/arena_pipeline.py -- export
"""
import bpy,bmesh,math,random,sys,os
from mathutils import Vector,Matrix
OUT=os.path.abspath(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True)
STONE,STONE2,DARK,OCHRE,AMBER,AMBER2=(.42,.42,.45),(.33,.33,.37),(.20,.20,.23),(.72,.45,.22),(1,.60,.12),(1,.83,.42)
RED,ORANGE,YELLOW,WHITE,COAL=(.80,.13,.05),(1,.36,.05),(1,.70,.18),(1,.94,.66),(.10,.07,.08)
class M:
    def __init__(s): s.v=[];s.f=[];s.c=[]
    def add(s,vs,fs,col,glow=0):
        n=len(s.v);s.v+=[tuple(v) for v in vs]
        for i,f in enumerate(fs):
            s.f.append([n+k for k in f]);c=col[i] if isinstance(col,list) else col;s.c.append((*c,glow))
def ico(m,pos,size,col,rough=.18,seed=0,glow=0,sub=1,rot=0):
    b=bmesh.new();bmesh.ops.create_icosphere(b,subdivisions=sub,radius=1);r=random.Random(seed)
    for v in b.verts: v.co*=1+r.uniform(-rough,rough)
    R=Matrix.Rotation(rot,3,'Z')
    vs=[R@Vector((v.co.x*size[0],v.co.y*size[1],v.co.z*size[2]))+Vector(pos) for v in b.verts];b.verts.index_update()
    m.add(vs,[[v.index for v in f.verts] for f in b.faces],col,glow);b.free()
def spike(m,pos,r,h,lean,col,seed=0,glow=0,n=5,tip=.0):
    "a pointed stone or flame; lean is the offset of the tip"
    q=random.Random(seed);a0=q.random()*6;base=[Vector((math.cos(a0+k*2*math.pi/n)*r*q.uniform(.8,1.15),math.sin(a0+k*2*math.pi/n)*r*q.uniform(.8,1.15),0)) for k in range(n)]
    mid=[b*.72+Vector(lean)*.4+Vector((0,0,h*q.uniform(.38,.52))) for b in base];t=Vector(lean)+Vector((0,0,h));p=Vector(pos)
    vs=[b+p for b in base]+[k+p for k in mid]+[t+p]
    m.add(vs,[[k,(k+1)%n,n+(k+1)%n,n+k] for k in range(n)]+[[n+k,n+(k+1)%n,2*n] for k in range(n)],col,glow)
def squash(m,n,y,k):
    "thinner along y, for meshes that the game stretches in that direction"
    for i in range(n,len(m.v)): x,b,z=m.v[i];m.v[i]=(x,y+(b-y)*k,z)
def flame(m,pos,r,h,lean=(0,0,0),seed=0):
    "bands of colour from the bright base to the dark tip"
    q=random.Random(seed);n=6;a0=q.random()*6;p=Vector(pos);w0=Vector((q.uniform(-1,1),q.uniform(-1,1),0))*r*.45
    prof=((0,.62),(.16,1),(.34,.86),(.58,.52),(.78,.24));cols=(WHITE,YELLOW,ORANGE,ORANGE);vs=[]
    for z,w in prof: vs+=[p+Vector((math.cos(a0+i*2*math.pi/n+z*.9)*r*w,math.sin(a0+i*2*math.pi/n+z*.9)*r*w,z*h*(1+(.10 if i%2 and z>.1 else 0))))+Vector(lean)*z+w0*math.sin(z*5) for i in range(n)]
    vs.append(p+Vector((0,0,h))+Vector(lean)+w0*math.sin(5)*.6);L=len(prof)
    m.add(vs,[[k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i] for k in range(L-1) for i in range(n)]+[[(L-1)*n+i,(L-1)*n+(i+1)%n,L*n] for i in range(n)],[cols[k] for k in range(L-1) for i in range(n)]+[RED]*n,1)
def ring(m,r0,r1,col,z=.0,n=48,glow=1,gap=0):
    vs=[(math.cos(i*2*math.pi/n)*r,math.sin(i*2*math.pi/n)*r,z) for r in(r0,r1) for i in range(n)]
    m.add(vs,[[i,n+i,n+(i+1)%n,(i+1)%n] for i in range(n) if not gap or i%gap],col,glow)
def poly(m,pts,col,z=0,glow=1): m.add([(x,y,z) for x,y in pts],[list(range(len(pts)))],col,glow)
def bolt(m,a,b,w,col,seed,z,glow=1,k=5):
    "jagged tapering crack from a to b"
    q=random.Random(seed);a,b=Vector(a),Vector(b);d=(b-a);s=Vector((-d.y,d.x)).normalized();L=d.length;P=[a+d*(i/k)+s*(q.uniform(-.10,.10)*L if 0<i<k else 0) for i in range(k+1)]
    vs=[]
    for i,p in enumerate(P):
        h=w*(1-i/k)**.7+.0008;vs+=[(*(p+s*h),z),(*(p-s*h),z)]
    m.add(vs,[[2*i,2*i+1,2*i+3,2*i+2] for i in range(k)],col,glow);return P
def done(m,name,rotate_forward=False):
    me=bpy.data.meshes.new(name);me.from_pydata(m.v,[],m.f);o=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(o)
    a=me.color_attributes.new('Col','BYTE_COLOR','CORNER')
    for p,c in zip(me.polygons,m.c):
        for l in p.loop_indices: a.data[l].color_srgb=c
        p.use_smooth=False
    b=bmesh.new();b.from_mesh(me)
    b.to_mesh(me);b.free();return o
# In Blender -Y is forward: it becomes +Z in Unity
F=lambda d:(0,-d,0)
# ---------- Terra
m=M();ico(m,(0,0,0),(.5,.5,.46),STONE,.16,3);q=random.Random(1)
for i in range(5):
    a=i*1.256+.3;ico(m,(math.cos(a)*.40,math.sin(a)*.40,q.uniform(-.25,.3)),(.12,.12,.12),AMBER,.2,i+20,1)
done(m,'Rock')
m=M();ico(m,(0,0,0),(.30,.62,.30),AMBER,.1,4,1);ico(m,(0,.02,0),(.33,.40,.33),AMBER2,.28,9,1)
for k in range(4):
    a=k*math.pi/2+.4;ico(m,(math.cos(a)*.34,.22,math.sin(a)*.34),(.13,.22,.13),STONE2,.2,k)
done(m,'Shard')
# crack: dark plates with glowing lines, flat
m=M();q=random.Random(5)
ring(m,.462,.5,AMBER,.02,48,1,6)
for i in range(9):
    a=i*2*math.pi/9+q.uniform(-.15,.15);e=(math.cos(a)*.44,math.sin(a)*.44)
    P=bolt(m,(0,0),e,.028,COAL,i,.004,0);bolt(m,(0,0),(e[0]*.96,e[1]*.96),.014,AMBER,i,.012)
    b=P[3];t=a+q.choice((-1,1))*.7;bolt(m,b,b+Vector((math.cos(t),math.sin(t)))*.16,.010,AMBER,i+30,.010,1,3)
done(m,'Crack')
m=M()   # along the forward axis
for i in range(12):
    y=.5-i/12;x=.10*math.sin(i*2.1);bolt(m,(x,y),(-.05*math.cos(i*1.7),y-.10),.10,COAL,i,.004,0,3)
q=random.Random(2);pts=[(q.uniform(-.13,.13),.5-i/24) for i in range(25)]
for (a,b),(c,d) in zip(pts,pts[1:]): m.add([(a-.055,b,.012),(a+.055,b,.012),(c+.055,d,.012),(c-.055,d,.012)],[[0,3,2,1]],AMBER,1)
for s in(-1,1):
    for i in range(16): m.add([(s*.46,.5-i/16,.02),(s*.5,.5-i/16,.02),(s*.5,.5-(i+.6)/16,.02),(s*.46,.5-(i+.6)/16,.02)],[[0,3,2,1] if s>0 else [0,1,2,3][::-1]],AMBER,1)
done(m,'CrackLine')
def crown(name,rows,h,seed):
    m=M();q=random.Random(seed)
    for r,n,k in rows:
        for i in range(n):
            a=(i+q.uniform(-.25,.25))*2*math.pi/n;H=h*k*q.uniform(.8,1.15);spike(m,(math.cos(a)*r,math.sin(a)*r,-.05),q.uniform(.045,.07)*(1.25 if r<.2 else 1),H,(math.cos(a)*.10,math.sin(a)*.10,0),q.choice((STONE,STONE2,OCHRE)),seed*50+i)
            if i%2==0: spike(m,(math.cos(a+.2)*r*1.05,math.sin(a+.2)*r*1.05,-.05),.025,H*.55,(math.cos(a)*.06,math.sin(a)*.06,0),AMBER,i,1,4)
    done(m,name)
crown('Spikes',((.40,13,.62),(.24,9,1.0),(.05,3,1.35)),2.0,3)
m=M();q=random.Random(8)     # fault: spikes along the line
for i in range(34):
    y=.5-(i+.5)/34;s=(-1)**i;H=q.uniform(1.1,2.3);x=s*q.uniform(.04,.26)
    n0=len(m.v);spike(m,(x,y,-.05),q.uniform(.085,.14),H,(s*q.uniform(.05,.22),0,0),q.choice((STONE,STONE2,OCHRE)),i)
    if i%2: spike(m,(x+s*.13,y,-.05),.05,H*.5,(s*.10,0,0),AMBER,i,1,4)
    squash(m,n0,y,.2)
done(m,'SpikesLine')
# pillar and wall fill a cube 1x1x1 standing on the ground
def block(m,lo,hi,col,seed,bev=.06,glow=0,tilt=0):
    q=random.Random(seed);c=[(lo[i]+hi[i])/2 for i in range(3)];h=[(hi[i]-lo[i])/2 for i in range(3)];b=bmesh.new();bmesh.ops.create_cube(b,size=2)
    for v in b.verts: v.co=Vector([v.co[i]*h[i]*(1-q.uniform(0,.10)) for i in range(3)])
    bmesh.ops.bevel(b,geom=b.edges[:],offset=bev*min(h)*2,segments=1,affect='EDGES');b.verts.index_update();R=Matrix.Rotation(tilt,3,'Y')
    m.add([R@v.co+Vector(c) for v in b.verts],[[v.index for v in f.verts] for f in b.faces],col,glow);b.free()
m=M();q=random.Random(4)
R0=.112                        # basalt columns
for i in range(-3,4):
    for j in range(-3,4):
        x=(i+j*.5)*R0*1.80;y=j*R0*1.56;d=math.hypot(x,y)
        if d>.40: continue
        h=1-.55*(d/.40)**1.5+q.uniform(-.09,.05) if d>.05 else 1;k=6
        vs=[(x+math.cos(t*math.pi/3+.52)*R0*f,y+math.sin(t*math.pi/3+.52)*R0*f,z) for z,f in((-.02,1),(h-.03,1),(h,.80)) for t in range(k)]
        m.add(vs,[[l*k+t,l*k+(t+1)%k,(l+1)*k+(t+1)%k,(l+1)*k+t] for l in(0,1) for t in range(k)]+[[2*k+t for t in range(k)]],q.choice((STONE,STONE2,OCHRE)))
for i in range(4):
    a=i*math.pi/2+.78;x,y=math.cos(a)*.43,math.sin(a)*.43
    for k in range(3): ico(m,(x*(1-.12*k),y*(1-.12*k),.18+k*.24),(.05,.05,.075),AMBER,.15,i*3+k,1)
done(m,'Pillar')
m=M()                         # magnetic wall: floating plates joined by light
for i in range(5):
    x=-.4+i*.2;z=.035*((-1)**i)
    block(m,(x-.092,-.36,.10+z),(x+.092,.36,.52+z),(STONE,OCHRE,STONE2,OCHRE,STONE)[i],i,.10)
    block(m,(x-.092,-.30,.56-z*.6),(x+.092,.30,.96-abs(z)),(STONE2,STONE,OCHRE,STONE,STONE2)[i],i+9,.10)
block(m,(-.49,-.10,.525),(.49,.10,.555),AMBER,1,.05,1)
for i in range(4): block(m,(-.305+i*.2,-.09,.12),(-.295+i*.2,.09,.92),AMBER,1,.05,1)
done(m,'Wall')
def burst(name,cols,n,seed,glow):
    m=M();q=random.Random(seed)
    for i in range(n):
        d=Vector((q.gauss(0,1),q.gauss(0,1),q.gauss(0,1))).normalized();L=q.uniform(.30,.5);s=d.orthogonal().normalized();t=d.cross(s);w=q.uniform(.045,.08);c=q.choice(cols)
        vs=[d*.06+s*w,d*.06-s*w*.5+t*w*.87,d*.06-s*w*.5-t*w*.87,d*L]
        m.add(vs,[[0,1,3],[1,2,3],[2,0,3],[2,1,0]],c,glow)
    return m
m=burst('',(STONE,STONE2,OCHRE,OCHRE),16,2,0);b=burst('',(AMBER,AMBER2),9,7,1);m.add(b.v,b.f,[c[:3] for c in b.c],1);done(m,'BurstRock')
# ---------- Fuoco
m=M();b=burst('',(RED,ORANGE,YELLOW),22,3,1);ico(b,(0,0,0),(.13,.13,.13),WHITE,.12,1,1);done(b,'BurstFire')
m=M()                         # fire bolt: head forward, tail behind
n=7
for k,(s,c,z0) in enumerate(((1,ORANGE,0),(.72,YELLOW,-.10),(.42,WHITE,-.17))):
    prof=((-.42,.0),(-.34,.30),(-.10,.46),(.25,.36),(.62,.17),(1.05,.0));vs=[]
    for y,r in prof: vs+=[(math.cos(i*2*math.pi/n+k)*max(r*s,.002),(y+.0)*(1 if y>0 else 1.0+.10*k)-(.0),math.sin(i*2*math.pi/n+k)*max(r*s,.002)) for i in range(n)]
    vs=[(x,y*(1 if k==0 else (.55 if y>0 else 1))-.05*k,z) for x,y,z in vs]
    m.add(vs,[[a*n+i,a*n+(i+1)%n,(a+1)*n+(i+1)%n,(a+1)*n+i] for a in range(len(prof)-1) for i in range(n)],c,1)
done(m,'Bolt')
m=M();ring(m,.46,.5,ORANGE,.02,48,1);ring(m,.40,.415,YELLOW,.02,48,1,4)
for i in range(12):
    a=i*2*math.pi/12;poly(m,[(math.cos(a-.09)*.40,math.sin(a-.09)*.40),(math.cos(a+.09)*.40,math.sin(a+.09)*.40),(math.cos(a)*.27,math.sin(a)*.27)],RED,.016)
ring(m,.10,.125,ORANGE,.02,24,1);done(m,'FireRing')
m=M()
for s in(-1,1): m.add([(-.5,s*.5,.02),(.5,s*.5,.02),(.5,s*.40,.02),(-.5,s*.40,.02)],[[0,1,2,3] if s<0 else [3,2,1,0]],ORANGE,1)
for i in range(14): m.add([(-.48+i/14,-.25,.02),(-.45+i/14,-.25,.02),(-.43+i/14,.0,.02),(-.45+i/14,.25,.02),(-.48+i/14,.25,.02),(-.46+i/14,0,.02)],[[0,1,2,5],[5,2,3,4]],YELLOW,1)
done(m,'FireStrip')
m=M();q=random.Random(6)      # flames all around, metres in height
for r,n,h in((.42,13,.9),(.25,8,1.2)):
    for i in range(n):
        a=(i+q.uniform(-.2,.2))*2*math.pi/n;flame(m,(math.cos(a)*r,math.sin(a)*r,-.03),q.uniform(.05,.075),h*q.uniform(.75,1.25),(math.cos(a)*.03,math.sin(a)*.03,0),i)
done(m,'Flames')
m=M();q=random.Random(9)      # wall of fire, 1 m long and 1 m thick
for i in range(15):
    x=-.47+i*.94/14;yy=q.uniform(-.2,.2);n0=len(m.v);flame(m,(x,yy,-.03),.046,q.uniform(1.5,2.5),(q.uniform(-.02,.02),0,0),i);squash(m,n0,yy,4)
done(m,'FlameWall')
m=M();q=random.Random(12)     # explosion crown
for r,n,h,l in((.34,11,1.3,.14),(.17,7,2.0,.08),(.02,1,2.6,0)):
    for i in range(n):
        a=(i+q.uniform(-.2,.2))*2*math.pi/n;flame(m,(math.cos(a)*r,math.sin(a)*r,-.03),.085 if r>.1 else .12,h*q.uniform(.8,1.2),(math.cos(a)*l,math.sin(a)*l,0),i)
done(m,'Explosion')
m=M()                         # returning blade
for k,(o_,i_,c,z) in enumerate(((.62,.50,RED,.0),(.60,.49,ORANGE,.022),(.565,.49,YELLOW,.044))):
    N=16
    for sg in(1,-1):
        vs=[]
        for i in range(N+1):
            a=math.radians(-68+136*i/N);t=1-(abs(i-N/2)/(N/2))**2;ro=o_*(1) ;ri=o_-(o_-i_+.13)*t
            vs+=[(math.sin(a)*ro,-math.cos(a)*ro+.35,sg*z),(math.sin(a)*ri,-math.cos(a)*ri+.35,sg*z)]
        m.add(vs,[[2*i,2*i+1,2*i+3,2*i+2][::sg] for i in range(N)],c,1)
done(m,'Blade')
m=M();flame(m,(0,0,0),.13,.42,(0,0,0),3);done(m,'Flame')
m=M();ico(m,(0,0,.0),(.5,.42,.36),STONE,.2,6);done(m,'Debris')
m=M();ico(m,(0,0,0),(.5,.5,.5),ORANGE,.12,2,1);done(m,'Ember')
obs=[o for o in bpy.data.objects]
for o in obs:
    d=[tuple(round(f(v.co[i] for v in o.data.vertices),2) for i in range(3)) for f in(min,max)];print(o.name,len(o.data.polygons),d)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
