# The remote weapon station's screen: a flat display with a row of buttons at its sides.
from cab import *
for a in(('black',30,31,32),('rubber',34,35,36),('steel',118,120,120),('bright',150,152,152),('label',214,214,206),('body',74,78,76),('body2',52,56,54),('wall',150,154,146),('green',104,206,104),('amber',255,170,52)): col(*a)
b=P(); W,H,C=1.06,.60,.045
b.loft([(rr(W,H,C),.03,'black'),(rr(W,H,C),-.005,'rubber'),(rr(W+.02,H+.02,C),-.02,'rubber'),(rr(W+.075,H+.04,C),-.02,'body'),(rr(W+.09,H+.055,.05),.0,'body2'),(rr(3.5,2,.1),.0,'body')])
for s in(-1,1):
    for i in range(7): b.box((s*(W+.046),.42-i*.14,-.028),(.034,.07,.02),'steel' if i else 'amber',.006)
write('/tmp/cab/stryker-sight.bin',{'body':b})
