import sys; from rf import *
import os; HERE=os.path.dirname(os.path.abspath(__file__)); OUT=os.environ.get('PICTURES','/tmp/pictures')
k,n=int(sys.argv[1]),int(sys.argv[2]); only=sys.argv[3:]; G=[];
for l in open(OUT+'/guns.tsv'):
    f=l.rstrip('\n').split('\t')
    if f[0]=='#': G.append((f[1],[]))
    else: G[-1][1].append(f)
import os; os.makedirs(OUT+'/guns',exist_ok=True)
for i,(id_,ps) in enumerate(G):
    if i%n!=k or (only and id_ not in only): continue
    sc=reset(768,384,32); sc.render.threads_mode='FIXED'; sc.render.threads=1 if not only else 4
    for f in ps:
        pal=np.array([[int(x[j:j+2],16)/255 for j in(0,2,4)] for x in f[7].split(',')]); piece(f[1],f[2],tuple(map(float,f[3:6])),float(f[6]),pal)
    # seen from the gun's right side: the muzzle points right (camera at +X looking -X; right on screen = +Y)
    world((.30,.325,.35),1.1); sun((-.9,.4,-.9),(1,.95,.88),4.5,6); sun((-.5,-.9,-.25),(.70,.82,1),2.4,15); sun((.9,0,-.5),(.8,.88,1),2.5,15)
    P=box(); lo,hi=P.min(0),P.max(0); w=max((hi-lo)[1]/.94,(hi-lo)[2]*2/.90); m=(lo+hi)/2; cam((5,m[1],m[2]),(0,m[1],m[2]),ortho=w); shoot(OUT+'/guns/%s.png'%id_); print(id_,(hi-lo).round(2))
