"""Draws Mountain Base the way the game does (gamma colors, one sun with shadows up to the shadow distance, three-color sky light, fog, lamps), without the game.
The sky itself comes from SkyDump, the same code the game runs."""
import numpy as np, math, os, sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import mapfile; from embreex import rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh
K=.97; ADD=np.array([.06,.064,.075])
class World:
    def __init__(s,file='/tmp/w/map.raw'):
        s.m=m=mapfile.read(file); s.pal=np.concatenate([m['pal'],m['tpal']]); s.np=len(m['pal']); s.glow=set(m['glow'].tolist()); s.base={}
        for k in (1,2,3,4,5,6,10):
            P=[p for p in m['parts'] if p[0]==k]; s.base[k]=(np.concatenate([p[1] for p in P]),np.concatenate([p[2] for p in P]).astype(int),np.concatenate([p[3] if p[3] is not None else np.zeros((len(p[2]),3,2),'i1') for p in P]))
        H=[]
        for (x,y,z),yaw,l,V,C,L in m['houses']:
            k=l<2; a=math.radians(yaw); c,n=math.cos(a),math.sin(a); V=V[k]; H.append((np.stack([x+V[...,0]*c+V[...,2]*n,y+V[...,1],z-V[...,0]*n+V[...,2]*c],-1),C[k].astype(int),L[k]))
        s.base[20]=tuple(np.concatenate([h[i] for h in H]) for i in range(3))
        g=s.base[1][0]; s.grid=None
    def ground(s,x,z):
        sc=rs.EmbreeScene(); TriangleMesh(sc,np.concatenate([s.base[1][0],s.base[3][0]]).astype('f4')); d=sc.run(np.array([[x,900.,z]],'f4'),np.array([[0,-1,0]],'f4'),query='DISTANCE')[0]; return 900-d
    def trees(s,cam,reach=99999):
        m=s.m; T=m['trees']; fk={}; [fk.setdefault(k,[]).append(i) for i,(k,_) in enumerate(m['tshapes'])]; vis=[];shd=[]
        d=np.linalg.norm(T[:,:3]-cam,axis=1); seed=np.abs(np.floor(T[:,0]*7.3)+np.floor(T[:,2]*13.1)).astype(int); which=np.array([fk[k][sd%len(fk[k])] for k,sd in zip(m['tkind'],seed)]); turn=(seed*2.399)%6.2832; lod=np.where(d<110,0,np.where(d<450,1,2))
        for w in range(len(m['tshapes'])):
            for l in range(3):
                k=np.where((which==w)&(lod==l)&(d<reach))[0]
                if not len(k): continue
                def put(V,C,slim):
                    V=V.copy(); r=np.where((C<4)[:,None],.9,.72) if slim else 1.; V[...,0]*=r; V[...,2]*=r; h=T[k,3][:,None,None]; cs=np.cos(turn[k])[:,None,None]*h; sn=np.sin(turn[k])[:,None,None]*h; X=V[None,...,0]*cs-V[None,...,2]*sn; Z=V[None,...,0]*sn+V[None,...,2]*cs; Y=V[None,...,1]*h
                    P=np.stack([X,Y,Z],-1); n=np.cross(P[:,:,1]-P[:,:,0],P[:,:,2]-P[:,:,0]); n/=np.linalg.norm(n,axis=-1,keepdims=True)+1e-9; a=P.sum(2); a[...,1]=0; a/=np.linalg.norm(a,axis=-1,keepdims=True)+1e-9; q=n*.6+a*.28+[0,.34,0]; q/=np.linalg.norm(q,axis=-1,keepdims=True); n=np.where((C>=4)[None,:,None],q,n); return (P+T[k,None,None,:3]).reshape(-1,3,3),np.tile(C+s.np,len(k)).astype(int),n.reshape(-1,3)
                V,C=m['tshapes'][w][1][l]; vis.append(put(V,C,0))
                if l<2: V,C=m['tshapes'][w][1][1]; shd.append(put(V,C,1)[0])
        return [np.concatenate([v[i] for v in vis]) for i in range(3)],np.concatenate(shd) if shd else np.zeros((0,3,3))
    def plants(s,cam):
        m=s.m; P=m['plant']; far=np.array([x[1] for x in m['shapes']])[m['pshape']]>0; d=np.linalg.norm(P-cam,axis=1); o=[]
        for w,(nm,f,V,C) in enumerate(m['shapes']):
            k=np.where((m['pshape']==w)&(d<(260 if f else 112)))[0]
            if not len(k): continue
            t=m['pturn'][k]/255.*6.2832; z=.75+.55*m['psize'][k]/255.; cs=(np.cos(t)*z)[:,None,None]; sn=(np.sin(t)*z)[:,None,None]; x=V[None,...,0]*cs-V[None,...,2]*sn; q=V[None,...,0]*sn+V[None,...,2]*cs; e=(m['peast'][k].view('i1')/100.)[:,None,None]; n=(m['pnorth'][k].view('i1')/100.)[:,None,None]
            A=(np.stack([x,V[None,...,1]*z[:,None,None]+x*e+q*n,q],-1)+P[k,None,None]).reshape(-1,3,3); N=norm(A); lift=.25 if f else .65; N=N*(1-lift)+np.array([0,1,0])*lift; N/=np.linalg.norm(N,axis=1,keepdims=True); o.append((A,np.tile(C,len(k)).astype(int),N,np.full(len(A),f)))
        return [np.concatenate([v[i] for v in o]) for i in range(4)] if o else None
def norm(V): n=np.cross(V[:,1]-V[:,0],V[:,2]-V[:,0]); return n/(np.linalg.norm(n,axis=1,keepdims=True)+1e-12)
class View:
    """Everything near one spot: trees and plants as detailed as the game shows them there."""
    def __init__(s,W,cam,extra=None):
        cam=np.asarray(cam,float); s.W=W; V=[];C=[];N=[];L=[];S=[]
        def near(T,r): return np.linalg.norm(T[:,0]-cam,axis=1)<r
        for k,(v,c,l) in W.base.items():
            r={4:260,6:80,10:900}.get(k,1e9); q=near(v,r) if r<1e8 else slice(None); v,c,l=v[q],c[q],l[q]; V.append(v);C.append(c);N.append(norm(v));L.append(l)
            if k in(1,3,5,20): S.append(v)
        t,sh=W.trees(cam); V.append(t[0]);C.append(t[1]);N.append(t[2]);L.append(np.zeros((len(t[1]),3,2),'i1'));S.append(sh)
        p=W.plants(cam)
        if p: V.append(p[0]);C.append(p[1]);N.append(p[2]);L.append(np.zeros((len(p[1]),3,2),'i1'));S.append(p[0][p[3]>0])
        s.col=[W.pal]; 
        if extra: 
            v,rgb,n=extra; u,i=np.unique(np.round(rgb,3),axis=0,return_inverse=True); V.append(v);C.append(i.ravel()+len(W.pal));N.append(n);L.append(np.zeros((len(v),3,2),'i1'));S.append(v);s.col.append(u)
        w=W.m['water']; q=5000.; w=np.array([[(-q,w,-q),(q,w,q),(q,w,-q)],[(-q,w,-q),(-q,w,q),(q,w,q)]],float); s.ntri=sum(map(len,V)); V.append(w);C.append(np.array([-1,-1]));N.append(np.array([[0,1.,0]]*2));L.append(np.zeros((2,3,2),'i1'))
        s.pal=np.concatenate(s.col); s.V=np.concatenate(V).astype('f4');s.C=np.concatenate(C);s.N=np.concatenate(N).astype('f4');s.L=np.concatenate(L)
        s.sc=rs.EmbreeScene(); TriangleMesh(s.sc,s.V); s.sh=rs.EmbreeScene(); TriangleMesh(s.sh,np.concatenate(S).astype('f4')); s.glow=np.array(sorted(W.glow))
    def shade(s,at,to,fov,w,h,look,sky,aa=2,shadow=80.,far=4000.,night=False,lamps=True):
        """look: dict sun(dir to it), suncol, sky, eq, gr, fogfn(dir)->color, fog, strength; sky(dirs)->color"""
        W_,H_=w*aa,h*aa; at=np.asarray(at,float); f=np.asarray(to,float)-at; f/=np.linalg.norm(f); r=np.cross([0,1,0],f); r/=np.linalg.norm(r); u=np.cross(f,r); t=math.tan(math.radians(fov/2)); X,Y=np.meshgrid((np.arange(W_)+.5)/W_*2-1,1-(np.arange(H_)+.5)/H_*2); D=f+X[...,None]*r*t*w/h+Y[...,None]*u*t; D=D.reshape(-1,3); ln=np.linalg.norm(D,axis=1); d=(D/ln[:,None]).astype('f4'); O=np.broadcast_to(at.astype('f4'),d.shape).copy()
        R=s.sc.run(O,d,query='INTERSECT',output=1); i=R['primID']; tf=R['tfar']; hit=(i>=0)&(tf/ln<far); out=np.empty((len(d),3)); out[~hit]=sky(d[~hit],at); i=i[hit]; tf=tf[hit]; dh=d[hit]; P=at+dh*tf[:,None]; z=tf/ln[hit]; n=s.N[i].astype(float); c=s.C[i]; alb=s.pal[np.maximum(c,0)]; S=np.asarray(look['sun'],float)
        flip=(n*dh).sum(1)>0; nl=np.clip((n*S).sum(1),0,1); sh=np.ones(len(i)); k=(nl>0)&(z<shadow); g=s.V[i[k]]; gn=np.cross(g[:,1]-g[:,0],g[:,2]-g[:,0]); gn/=np.linalg.norm(gn,axis=1,keepdims=True)+1e-9
        q=s.sh.run((P[k]+gn*.04+S*.35).astype('f4'),np.broadcast_to(S.astype('f4'),(k.sum(),3)).copy(),query='OCCLUDED'); fade=np.clip((shadow-z[k])/(shadow*.12),0,1); sh[k]=1-(q>=0)*look.get('strength',1.)*fade if q.dtype.kind=='i' else 1-(q!=0)*look.get('strength',1.)*fade
        up=n[:,1:2]; amb=np.where(up>0,look['eq']+(np.array(look['sky'])-look['eq'])*up,look['eq']+(np.array(look['gr'])-look['eq'])*-up)
        col=alb*K*(amb+np.array(look["suncol"])*(nl*sh)[:,None])+ADD*np.minimum(1,look["sky"].mean()*1.5)
        if lamps:
            bc=s.V[i]; l=s.L[i].astype(float); e1=bc[:,1]-bc[:,0]; e2=bc[:,2]-bc[:,0]; v2=P-bc[:,0]; d00=(e1*e1).sum(1);d01=(e1*e2).sum(1);d11=(e2*e2).sum(1);d20=(v2*e1).sum(1);d21=(v2*e2).sum(1);de=d00*d11-d01*d01+1e-12; b1=(d11*d20-d01*d21)/de;b2=(d00*d21-d01*d20)/de; b=np.stack([1-b1-b2,b1,b2],1); a0,a1=(b*l[...,0]).sum(1),(b*l[...,1]).sum(1)*night; v=np.sign(a0+a1)*np.minimum(127,np.abs(a0)+np.abs(a1))/127; gl=np.isin(c,s.glow); tint=np.where(v[:,None]<0,[.78,.92,1.05],[1.05,.9,.68]); col+=np.where(gl[:,None],alb,np.clip(alb*tint*np.abs(v)[:,None],0,1))*1.1
        wt=c<0
        if wt.any():     # water: what the sky shows in it, over its own color
            rd=dh[wt].copy(); rd[:,1]=np.abs(rd[:,1]); fr=.06+.74*(1-rd[:,1])**4; body=np.array([.13,.27,.32])*(np.array(look['eq'])+look['sky']+np.array(look['suncol'])*.6)*.6; col[wt]=body*(1-fr)[:,None]+sky(rd,at)*fr[:,None]
        fg=np.exp(-look['fog']*z)[:,None]; out[hit]=col*fg+look['fogcol'](f)*(1-fg); s.z=np.where(hit,0.,0.); return out.reshape(H_,W_,3).reshape(h,aa,w,aa,3).mean((1,3)) if aa>1 else out.reshape(h,w,3)
def grade(c,contrast=10,sat=0,temp=(1,1,1),bright=-3,bloom=.35,thr=.9):
    from scipy.ndimage import gaussian_filter as G; h,w,_=c.shape; b=np.clip(c-thr,0,4); B=sum(np.stack([G(b[...,k],s*h/720) for k in range(3)],-1) for s in(3,9,26))/3; c=np.clip(c+B*bloom,0,1); l=(c*[.2126,.7152,.0722]).sum(-1,keepdims=True); c=l+(c-l)*(1+sat/100); c=c*temp; c=c*(1+bright/100); c=(c-.5)*(1+contrast/100)+.5; return np.clip(c,0,1)
