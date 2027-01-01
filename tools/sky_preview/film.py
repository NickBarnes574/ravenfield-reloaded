"""python3 film.py <part> <parts>: frames of the film, eight clips"""
import sys; from shots import *
CL=[('village','morning'),('dock','morning'),('farm','day'),('meadow','day'),('base','evening'),('sunset','evening'),('moon','night'),('dock','night')]; N=52
p,q=map(int,sys.argv[1:]); W=World()
for c in range(p,len(CL),q):
    n,t=CL[c]; at,to,f=spot(W,n); v=View(W,at); d=to-at; d/=np.linalg.norm(d)
    for i in range(N):
        u=i/(N-1)-.5; e=u; a=at+d*[1,0,1]*e*5+[0,.25,0]; y=math.radians(e*9); g=to-at; k=np.array([g[0]*math.cos(y)+g[2]*math.sin(y),g[1],-g[0]*math.sin(y)+g[2]*math.cos(y)])
        Image.fromarray((draw(W,v,a,a+k,f,t,960,540,2)*255).astype('u1')).save(f'film/{c}-{i:03d}.png')
