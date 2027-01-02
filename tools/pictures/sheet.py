import sys,glob;from PIL import Image,ImageDraw
out,cols,w=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]);fs=sys.argv[4:];ims=[Image.open(f).convert('RGBA') for f in fs];h=max(i.height*w//i.width for i in ims);W=Image.new('RGB',(cols*w,-(-len(fs)//cols)*(h+14)),(38,42,46));d=ImageDraw.Draw(W)
for k,(f,i) in enumerate(zip(fs,ims)): i=i.resize((w,i.height*w//i.width));x,y=k%cols*w,k//cols*(h+14);W.paste(i,(x,y),i);d.text((x+4,y+h),f.split('/')[-1],(220,220,220))
W.save(out)
