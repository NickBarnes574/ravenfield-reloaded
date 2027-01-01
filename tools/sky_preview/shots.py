"""python3 shots.py <out folder> <spot,spot|all> <time,time|all> [w h aa]"""
import sys,json,time; from scene import *; from PIL import Image
O='/tmp/sky/out/'
class Sky:
    def __init__(s,n):
        s.p=json.load(open(O+n+'.json')); s.t=np.fromfile(O+n+'.sky','<f4').reshape(512,1024,3); s.h=np.fromfile(O+n+'.haze','<f4').reshape(360,3); L=[np.fromfile(O+n+'.'+k,'<f4').reshape(-1,3,7) for k in('stars','disc','clouds')]; A=np.concatenate(L); s.c=A[:,0,3:6]; s.solid=rs.EmbreeScene(); TriangleMesh(s.solid,A[:,:,:3].astype('f4')); s.w=np.fromfile(O+n+'.streaks','<f4').reshape(-1,3,7); s.thin=rs.EmbreeScene(); TriangleMesh(s.thin,s.w[:,:,:3].astype('f4')); s.ncl=len(A)-len(L[2])
        p=s.p; s.look=dict(sun=p['sun'],suncol=p['light'],sky=np.array(p['sky']),eq=np.array(p['side']),gr=np.array(p['ground']),fog=p['haze'],strength=p['shadow'],fogcol=lambda f:s.h[int(math.degrees(math.atan2(f[0],f[2]))%360)])
    def grad(s,d): a=np.degrees(np.arctan2(d[:,0],d[:,2]))%360/360*1024-.5; y=np.clip((90-np.degrees(np.arcsin(np.clip(d[:,1],-1,1))))/180*512-.5,0,510.99); x0=np.floor(a).astype(int); y0=y.astype(int); fx=(a-x0)[:,None]; fy=(y-y0)[:,None]; T=s.t; x1=(x0+1)%1024; x0=x0%1024; return (T[y0,x0]*(1-fx)+T[y0,x1]*fx)*(1-fy)+(T[y0+1,x0]*(1-fx)+T[y0+1,x1]*fx)*fy
    def __call__(s,d,at):
        c=s.grad(d); o=np.zeros_like(d,dtype='f4'); d=d.astype('f4'); R=s.solid.run(o,d,query='INTERSECT',output=1); i=R['primID']; hit=i>=0; cl=i>=s.ncl; k=hit&~cl; c[k]=s.c[i[k]]
        q=s.thin.run(o,d,query='INTERSECT',output=1); j=q['primID']; k=j>=0
        if k.any():
            T=s.w[j[k]]; P=d[k]*q['tfar'][k][:,None]; a,b,e=T[:,0,:3],T[:,1,:3],T[:,2,:3]; ar=lambda x,y,z:np.linalg.norm(np.cross(y-x,z-x),axis=1); S=ar(a,b,e)+1e-6; al=(ar(P,b,e)*T[:,0,6]+ar(P,a,e)*T[:,1,6]+ar(P,a,b)*T[:,2,6])/S; c[k]=c[k]*(1-al[:,None])+T[:,0,3:6]*al[:,None]
        c[cl]=s.c[i[cl]]; return c
def old(night):
    q=np.array([.845,-.287,-.165,.42] if night else [.378,.404,-.189,.811]); x,y,z,w=q; f=np.array([2*(x*z+w*y),2*(y*z-w*x),1-2*(x*x+y*y)])
    if night: L=dict(sun=-f,suncol=np.array([.704,.693,.993])*.2,sky=np.array([.111,.114,.184]),eq=np.array([.013,.045,.096]),gr=np.array([.022,.02,.019]),fog=.0008,strength=.25,fogcol=lambda f:np.array([.01,.037,.034])); s=lambda d,a:np.array([.01,.02,.05])+0*d
    else: L=dict(sun=-f,suncol=np.array([1,.957,.839]),sky=np.array([.691]*3),eq=np.array([.354,.36,.419]),gr=np.array([.125,.118,.125]),fog=.0008,fogcol=lambda f:np.array([.687,.858,.934])); s=lambda d,a:np.array([.36,.56,.82])+(np.array([.6,.83,.98])-[.36,.56,.82])*np.exp(-np.maximum(d[:,1:2],0)*5)
    return L,s
SPOT=dict(ridge=((-560,330),2,(40,134,300),60),bridge=((-380,-95),1.75,(-620,40,-330),62),bridgeeast=((-470,-130),1.75,(-380,30,-40),64),village=((-657,-344),1.75,(-646,33,-404),64),base=((-12,286),1.8,(100,133,344),70),meadow=((150,-520),1.75,(40,150,300),64),sunset=((-380,-95),1.75,(-900,90,-300),66),moon=((-250,-200),1.75,(-120,100,-600),66),fuel=((326,-460),8,(402,48,-388),60),forest=((-330,-300),1.75,(-420,45,-380),66),farm=((-210,-660),2,(-150,32,-590),64),dock=((440,-620),2,(530,16,-760),66),heli=((700,500),30,(806,58,596),62))
def spot(W,n): (x,z),u,to,f=SPOT[n]; return np.array([x,W.ground(x,z)+u,z]),np.array(to,float),f
def draw(W,v,at,to,f,t,w,h,aa):
    if t.startswith('old'): L,s=old('night' in t); im=v.shade(at,to,f,w,h,L,s,aa,80.,night='night' in t); return grade(im)
    s=Sky(t); p=s.p; im=v.shade(at,to,f,w,h,s.look,s,aa,p['reach'],night=t=='night'); wb=(1+p['warm']*.0035,1-p['tint']*.001,1-p['warm']*.004); return grade(im,p['contrast'],p['sat'],wb,p['bright'],.35*p['bloom'],p['from'])
if __name__=='__main__':
    out,sp,ti,*r=sys.argv[1:]; w,h,aa=map(int,r) if r else (960,540,2); W=World(); sp=list(SPOT) if sp=='all' else sp.split(','); ti=['morning','day','evening','night'] if ti=='all' else ti.split(',')
    for n in sp:
        at,to,f=spot(W,n); v=View(W,at)
        for t in ti: Image.fromarray((draw(W,v,at,to,f,t,w,h,aa)*255).astype('u1')).save(f'{out}/{n}-{t}.png')
        print(n,at.round(),flush=True)
