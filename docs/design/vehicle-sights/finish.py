# Takes the harness' pictures (premultiplied) to assets/art: dark and quiet, the further out the darker.
import sys,numpy as np
from PIL import Image
for id in sys.argv[3:]:
    a=np.asarray(Image.open(f'{sys.argv[1]}/{id}.png').convert('RGBA')).astype(float)/255; al=a[...,3:]; c=a[...,:3]/np.maximum(al,1e-3); h,w=al.shape[:2]
    y,x=np.mgrid[0:h,0:w]; x=(x-w/2)/497; y=(y-h/2)/497
    g=c.mean(-1,keepdims=True); c=g+(c-g)*.7
    wide=id in('abrams','stryker','apache','littlebird')
    k=np.full((h,w),.72) if wide else .62-.42*np.clip((np.hypot(x,y)-1.05)/.95,0,1)
    c=np.clip(c*k[...,None],0,1); c[al[...,0]<.01]=0
    Image.fromarray((np.concatenate([c,al],-1)*255).round().astype('uint8')).save(f'{sys.argv[2]}/sight-{id}.png',optimize=True)
