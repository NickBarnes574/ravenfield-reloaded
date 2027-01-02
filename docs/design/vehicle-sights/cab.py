"""The inside of a turret around the gunner's sight, for our Abrams and T-72 (low poly, same file format as the weapons: assets/weapons/*.bin).
Units while building: 1 = the sight's unit (ScopeModel: 0.46 x screen height at 60 degrees); x right, y up, z away from the eye; glass at z=0, eye at z=-1.883. Written in metres (x U)."""
import math,struct,sys
U=.2124
PAL={}
def col(n,r,g,b): PAL[n]=(r,g,b)
class P:
    def __init__(s): s.v=[];s.n=[];s.c=[];s.t=[];s.M=[((1,0,0),(0,1,0),(0,0,1),(0,0,0))]
    def push(s,at,yaw=0,pitch=0,roll=0):
        a,b,c=[math.radians(q) for q in(yaw,pitch,roll)]
        def R(p):
            x,y,z=p; x,y=x*math.cos(c)-y*math.sin(c),x*math.sin(c)+y*math.cos(c); y,z=y*math.cos(b)-z*math.sin(b),y*math.sin(b)+z*math.cos(b); x,z=x*math.cos(a)+z*math.sin(a),-x*math.sin(a)+z*math.cos(a); return(x,y,z)
        ex,ey,ez=R((1,0,0)),R((0,1,0)),R((0,0,1)); m=s.M[-1]; f=lambda d:tuple(m[0][i]*d[0]+m[1][i]*d[1]+m[2][i]*d[2] for i in range(3)); o=f(at); s.M.append((f(ex),f(ey),f(ez),tuple(o[i]+m[3][i] for i in range(3))))
    def pop(s): s.M.pop()
    def face(s,q,c,edge=0):
        m=s.M[-1]; w=[tuple(m[0][i]*p[0]+m[1][i]*p[1]+m[2][i]*p[2]+m[3][i] for i in range(3)) for p in q]
        nx=ny=nz=0
        for i in range(len(w)): a,b=w[i],w[(i+1)%len(w)]; nx+=(a[1]-b[1])*(a[2]+b[2]); ny+=(a[2]-b[2])*(a[0]+b[0]); nz+=(a[0]-b[0])*(a[1]+b[1])
        l=math.sqrt(nx*nx+ny*ny+nz*nz)
        if l<1e-9: return
        k=len(s.v); N=(nx/l,ny/l,nz/l)
        for p in w: s.v.append(p); s.n.append(N); s.c.append((c,edge))
        for i in range(1,len(w)-1): s.t+=[k,k+i,k+i+1]
    def out(s,q,c,ctr,edge=0):   # turned so that it looks away from ctr
        a,b,d=q[0],q[1],q[2]; u=[b[i]-a[i] for i in range(3)]; v=[d[i]-a[i] for i in range(3)]; n=(u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0]); m=[sum(p[i] for p in q)/len(q)-ctr[i] for i in range(3)]
        s.face(q if sum(n[i]*m[i] for i in range(3))>=0 else q[::-1],c,edge)
    def box(s,at,size,c,bev=.012,**k):
        s.push(at,**k); h=[x/2 for x in size]; b=min(bev,min(h)*.45); O=(0,0,0)
        for ax in range(3):
            u,v=(ax+1)%3,(ax+2)%3
            for sg in(-1,1):
                q=[]
                for a,e in((-1,-1),(1,-1),(1,1),(-1,1)): p=[0]*3; p[ax]=sg*h[ax]; p[u]=a*(h[u]-b); p[v]=e*(h[v]-b); q.append(tuple(p))
                s.out(q,c,O)
            for a in(-1,1):
                for e in(-1,1):
                    q=[]
                    for w,(i,j) in((-1,(0,1)),(1,(0,1)),(1,(1,0)),(-1,(1,0))): p=[0]*3; p[ax]=w*(h[ax]-b); p[u]=a*(h[u]-b*i); p[v]=e*(h[v]-b*j); q.append(tuple(p))
                    s.out(q,c,O,1)
        for a in(-1,1):
            for e in(-1,1):
                for f in(-1,1): s.out([(a*h[0],e*(h[1]-b),f*(h[2]-b)),(a*(h[0]-b),e*h[1],f*(h[2]-b)),(a*(h[0]-b),e*(h[1]-b),f*h[2])],c,O,1)
        s.pop()
    def lathe(s,at,prof,c,n=12,**k):   # profile (radius, z, [color]) around the local z axis, from the back to the eye
        s.push(at,**k)
        for i in range(len(prof)-1):
            r0,z0=prof[i][:2]; r1,z1=prof[i+1][:2]; cc=prof[i+1][2] if len(prof[i+1])>2 else c
            for j in range(n):
                a,b=j/n*2*math.pi,(j+1)/n*2*math.pi; q=[(r0*math.cos(a),r0*math.sin(a),z0),(r0*math.cos(b),r0*math.sin(b),z0),(r1*math.cos(b),r1*math.sin(b),z1),(r1*math.cos(a),r1*math.sin(a),z1)]
                if r1<1e-6: q=q[:3]
                if r0<1e-6: q=q[1:] if False else [q[0],q[2],q[3]]
                s.face(q[::-1],cc)
        s.pop()
    def tube(s,pts,r,c,n=7):
        L=[]
        for i,p in enumerate(pts):
            a=pts[max(0,i-1)];b=pts[min(len(pts)-1,i+1)]; d=[b[k]-a[k] for k in range(3)]; l=math.sqrt(sum(x*x for x in d)); d=[x/l for x in d]; u=(0,0,1) if abs(d[2])<.9 else (0,1,0)
            x=(d[1]*u[2]-d[2]*u[1],d[2]*u[0]-d[0]*u[2],d[0]*u[1]-d[1]*u[0]); l=math.sqrt(sum(q*q for q in x)); x=[q/l for q in x]; y=(d[1]*x[2]-d[2]*x[1],d[2]*x[0]-d[0]*x[2],d[0]*x[1]-d[1]*x[0]); L.append([tuple(p[k]+r*(math.cos(j/n*6.28319)*x[k]+math.sin(j/n*6.28319)*y[k]) for k in range(3)) for j in range(n)])
        for i in range(len(L)-1):
            m=[(pts[i][k]+pts[i+1][k])/2 for k in range(3)]
            for j in range(n): s.out([L[i][j],L[i][(j+1)%n],L[i+1][(j+1)%n],L[i+1][j]],c,m)
        for e,o in((0,1),(-1,-2)): s.out(L[e],c,pts[o])
    def loft(s,loops,flip=False):   # loops: (points xy, z, color); from the inside of the opening, seen from the eye
        for (a,za,_),(b,zb,c) in zip(loops,loops[1:]):
            n=len(a)
            for j in range(n):
                k=(j+1)%n; q=[(*a[j],za),(*a[k],za),(*b[k],zb),(*b[j],zb)]; s.face(q[::-1] if flip else q,c)
def rr(w,h,r,n=5,x=0,y=0):
    L=[]
    for q,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
        for i in range(n+1): a=math.pi/2*(q+i/n); L.append((x+sx*(w-r)+r*math.cos(a),y+sy*(h-r)+r*math.sin(a)))
    return L
def circ(r,n=32,x=0,y=0): return [(x+r*math.cos(i/n*6.28319),y+r*math.sin(i/n*6.28319)) for i in range(n)]
def scr(p,x,y,z,r=.016,c='steel'): p.lathe((x,y,z),[(r,0),(r,-.012),(r*.6,-.02),(0,-.02)],c,6)
def knob(p,x,y,z,r,c='black',mark='white',turn=30):
    p.lathe((x,y,z),[(r*1.45,0,'steel'),(r*1.45,-.012,'steel'),(r,-.014,c),(r*.9,-.075,c),(0,-.075,c)],c,10); p.push((x,y,z),roll=turn); p.box((0,r*.45,-.08),(r*.22,r*.8,.012),mark,.002); p.pop()
def toggle(p,x,y,z,up=True,c='steel'):
    p.lathe((x,y,z),[(.026,0),(.026,-.014),(.015,-.02),(0,-.02)],'steel',6); d=.05 if up else -.05; p.tube([(x,y,z-.015),(x,y+d,z-.085)],.010,c,6); p.box((x,y+.085,z-.003),(.05,.012,.004),'label',.001)
def lamp(p,x,y,z,c,r=.026): p.lathe((x,y,z),[(r*1.4,0,'steel'),(r*1.35,-.016,'steel'),(r,-.02,c),(r*.7,-.04,c),(0,-.045,c)],c,8)
def label(p,x,y,z,w,rows=1):
    for i in range(rows): p.box((x,y-i*.026,z-.002),(w*(1 if i%2==0 else .7),.011,.004),'label',.001)
def write(path,pieces):
    names=list(PAL); o=b'RFGK'+struct.pack('<HH',1,len(names))
    for n in names: o+=struct.pack('B',len(n))+n.encode()+bytes(PAL[n])
    o+=struct.pack('<H',len(pieces))
    for n,p in pieces.items():
        assert len(p.v)<65536,(n,len(p.v)); o+=struct.pack('B',len(n))+n.encode()+struct.pack('<Hi',len(p.v),len(p.t))
        for v,m,(c,e) in zip(p.v,p.n,p.c): o+=struct.pack('<3f3bB',*(q*U for q in v),*(int(round(q*127)) for q in m),names.index(c)*2+e)
        o+=struct.pack('<%dH'%len(p.t),*p.t); print(n,len(p.v),len(p.t)//3)
    open(path,'wb').write(o)
