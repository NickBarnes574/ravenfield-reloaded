"""How much an enemy stands out at each time of day: color difference between soldiers and what is right around them."""
import sys; sys.argv=[sys.argv[0]]+sys.argv[1:]; from shots import *; import spr; from skimage.color import rgb2lab,deltaE_ciede2000; from scipy.ndimage import binary_dilation as dil
names=['body','v:coat','h:steel','e:mask','p:small']
part=int(sys.argv[1]); W=World(); V0,K0=spr.ours(names,'red'); z=V0[...,2].min(); print(V0.reshape(-1,3).min(0),V0.reshape(-1,3).max(0))
S=[('meadow',0),('village',0),('sunset',0),('dock',0),('forest',0),('base',0)]
for n,_ in S[part::3]:
    at,to,f=spot(W,n); d=to-at; d[1]=0; d/=np.linalg.norm(d); r=np.array([d[2],0,-d[0]]); P=[]
    for dist,side in((40,-.3),(45,.12),(95,-.2),(100,.22),(105,.05)):
        q=at+d*dist+r*dist*side; g=W.ground(q[0],q[2]); a=math.atan2(-d[0],-d[2])+side*3; X=V0[...,0]*math.cos(a)+V0[...,1]*math.sin(a); Z=-V0[...,0]*math.sin(a)+V0[...,1]*math.cos(a); P.append(np.stack([X+q[0],V0[...,2]-z+g,Z+q[2]],-1))
    P=np.concatenate(P); ex=(P,np.tile(K0/255,(5,1)),norm(P)); v0=View(W,at); v1=View(W,at,extra=ex)
    for t in ('old-day','morning','day','evening','night','old-night'):
        A=draw(W,v0,at,to,35,t,1280,720,2); B=draw(W,v1,at,to,35,t,1280,720,2); Image.fromarray((B*255).astype('u1')).save(f'p/see-{n}-{t}.png')
        m=np.abs(A-B).sum(-1); m0=m>.06; from scipy.ndimage import label; lb,k=label(dil(m0,iterations=2)); o=[]; fo=at+0
        for i in range(1,k+1):
            q=(lb==i)&m0; ys,xs=np.where(q)
            if len(ys)<25: continue
            h=ys.max()-ys.min(); ring=dil(q,iterations=8)&~dil(q,iterations=2); c=rgb2lab(B[q].mean(0)[None,None]); b=rgb2lab(B[ring].mean(0)[None,None]); o.append((h,round(float(deltaE_ciede2000(c,b)[0,0]),1)))
        print(n,t,o,flush=True)
