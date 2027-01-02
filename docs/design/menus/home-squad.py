# Puts art/home-squad.png together from the soldier pictures of the squad screens (docs/soldiers in the project files: you, gunner,
# antitank, support, radio, 700 x 1000 px each) in img/sr/. Writes sq.html; photograph it at 930 x 790, scale 1.5, without a background.
def squadrow():
    s='';L=[('gunner',640,580,.85),('antitank',1300,580,.85),('support',800,650,.95),('radio',1140,650,.95),('you',970,730,1.08)]
    for k,x,t,b in L:
        H=t/.8; w=H*.7; f=968 if k=='you' else 940 if t>600 else 915
        s+=f'<div style="left:{x-t*.17}px;top:{f-t*.04}px;width:{t*.34}px;height:{t*.06}px;border-radius:50%;background:#000a;filter:blur(7px)"></div><img src="img/sr/{k}.png" style="left:{x-w/2}px;top:{f-H*.945}px;height:{H}px;filter:brightness({b}) saturate(.92) drop-shadow(0 0 14px #0006)">'
    return s
open('sq.html','w').write('<!DOCTYPE html><style>*{margin:0}body{background:transparent}div,img{position:absolute}</style><div style="position:absolute;left:-500px;top:-200px;width:1920px;height:1080px">'+squadrow()+'</div>')
