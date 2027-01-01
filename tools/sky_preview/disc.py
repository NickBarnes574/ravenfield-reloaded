import sys; from shots import *
W=World(); o=sys.argv[1]
for n,t,c,a,fv in (('sunset','evening',248,13,40),('dock','morning',112,15,40),('moon','night',150,30,40)):
    at,_,_=spot(W,n); d=np.array([math.sin(math.radians(c))*math.cos(math.radians(a)),math.sin(math.radians(a)),math.cos(math.radians(c))*math.cos(math.radians(a))]); v=View(W,at); Image.fromarray((draw(W,v,at,at+d*100,fv,t,960,540,2)*255).astype('u1')).save(f'p/{o}-{t}.png')
S=Image.new('RGB',(1920,1080)); [S.paste(Image.open(f'p/{o}-{t}.png'),(i%2*960,i//2*540)) for i,t in enumerate(('morning','evening','night'))]; S.save(f'/tmp/v/{o}.jpg',quality=90)
