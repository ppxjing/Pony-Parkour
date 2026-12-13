"""Bake the claw arcade HUD atlas. Run from the project root on Windows with Pillow."""
from PIL import Image, ImageDraw, ImageFont
from math import sin, cos, pi
from pathlib import Path

S=2
atlas=Image.new("RGBA",(2048*S,2048*S))
d=ImageDraw.Draw(atlas)
ink="#180d30"
plum="#42216b"
pink="#ff176c"
lime="#c4ff22"
gold="#ffce18"
orange="#ff6324"
white="#fffbea"
def polygon(ps,c,edge=0,line=ink):
    pts=[(int(x*S),int(y*S)) for x,y in ps]
    d.polygon(pts,c)
    if edge:d.line(pts+[pts[0]],line,width=edge*S,joint="curve")
def oval(x,y,w,h,c,edge=0,line=ink):
    d.ellipse(((x-w)*S,(y-h)*S,(x+w)*S,(y+h)*S),c,line,edge*S)
def word(x,y,s,size,c,stroke=0,face="impact.ttf"):
    f=ImageFont.truetype("C:/Windows/Fonts/"+face,size*S)
    l,t,r,b=f.getbbox(s)
    d.text((x*S-(l+r)/2,y*S-(t+b)/2),s,font=f,fill=c,stroke_width=stroke*S,stroke_fill=ink)
def star(x,y,r,c,n=4,edge=4):
    polygon([(x+sin(i*pi/n)*r*(.38 if i%2 else 1),y-cos(i*pi/n)*r*(.38 if i%2 else 1)) for i in range(n*2)],c,edge)
def burst(x,y,r,h,n,c,edge):
    polygon([(x+cos(i*pi/n)*r*(.66 if i%2 else .95+.05*sin(i*7)),y+sin(i*pi/n)*h*(.66 if i%2 else .95+.05*sin(i*7))) for i in range(n*2)],c,edge)
def plate(x,y,w,h,c):
    for dx,dy,fill in [(4,9,pink),(0,0,c)]:
        a,b=x+dx+6,y+dy+6
        polygon([(a+22,b),(a+w-16,b),(a+w-36,b+h-24),(a,b+h-24)],fill,7)
def sheep(x,y,r):
    def dot(a,b,u,v,c,edge=0):oval(x+r*a,y+r*b,r*u,r*v,c,edge)
    dot(0,0,.96,.92,ink)
    for i in range(10):
        a=pi*i/5
        dot(.71*cos(a),.67*sin(a),.33,.33,white,5)
    dot(0,0,.85,.8,white)
    for k in [-1,1]:
        dot(k*.68,.01,.34,.18,"#f9a776",4)
    dot(0,.18,.68,.65,"#ffcf93",5)
    for k in [-1,1]:
        dot(k*.28,.18,.097,.136,ink)
        dot(k*.30,.13,.03,.04,white)
        dot(k*.42,.38,.11,.062,"#ff8071")
    dot(0,.43,.092,.067,ink)
    for k in [-1,1,0]:
        dot(k*.32,-.34-abs(k==0)*.1,.28,.26,white,4)
def cat(x,y):
    for k in [-1,1]:
        polygon([(x+k*68,y-48),(x+k*155,y-113),(x+k*178,y-15)],pink,13)
    for w,h,c in [(172,83,gold),(149,62,ink)]:
        d.rounded_rectangle(((x-w)*S,(y-h)*S,(x+w)*S,(y+h)*S),38*S,c,ink,10*S)
    for k in [-1,1]:
        polygon([(x+k*30,y+2),(x+k*106,y-32),(x+k*117,y-5),(x+k*42,y+30)],lime)
    oval(x,y+23,17,9,orange)
# Outlined score type and small white type.
for i,ch in enumerate('0123456789+/'):
    x=56+i*112
    word(x,88,ch,139,orange,9)
    word(x,78,ch,139,white,7)
    word(x,78,ch,139,gold)
    word(x,206,ch,79,white,4)
# Two corner displays.
for x,name in [(0,'CAUGHT'),(500,'TIME')]:
    plate(x,260,492,144,ink)
    word(x+219,323,name,40,white)
    if x==0:sheep(82,321,53)
    else:
        oval(x+83,324,60,60,gold,7)
        oval(x+83,324,45,45,white,6)
        polygon([(x+78,288),(x+89,288),(x+89,320),(x+112,332),(x+106,343),(x+78,329)],ink)
        polygon([(x+69,263),(x+97,263),(x+97,278),(x+69,278)],ink)
        word(x+426,330,'s',39,gold)
plate(1000,260,344,118,ink)
word(1142,308,'COMBO',62,lime)
plate(1350,260,350,118,ink)
word(1523,308,'MISS',66,pink)
plate(1700,260,342,118,ink)
# Score splash, stars and impact accents.
burst(310,652,302,228,15,pink,11)
burst(310,652,260,197,14,ink,5)
burst(930,652,304,229,15,gold,12)
burst(930,652,264,196,14,orange,5)
burst(930,652,233,165,14,ink,4)
star(1334,508,90,gold,4,9)
star(1526,508,90,white,4,9)
star(1718,508,90,pink,5,9)
star(1910,508,90,lime,5,9)
for j,c in enumerate([gold,lime,pink,white]):
    polygon([(1250+j*96,620),(1328+j*96,612),(1316+j*96,667),(1258+j*96,678)],c,6)
polygon([(1648,620),(2030,642),(1648,670)],white)
plate(1248,690,790,115,ink)
word(1640,739,'MOUSE   AIM      /      CLICK   DROP      /      E   EXIT',28,white,0,'arialbd.ttf')
# Result sticker with an embossed title, mascot, and stat ribbon.
burst(640,1430,630,484,23,pink,14)
burst(640,1430,577,452,22,gold,10)
for k in [-1,1]:
    polygon([(640+415*k,1350),(640+k*609,1443),(640+k*444,1515)],lime,9)
    star(640+492*k,1210,63,white,4,9)
    star(640+515*k,1585,47,lime,4,8)
    sheep(640+k*222,1128,108)
cat(640,1062)
for y,c in [(1192,pink),(1170,ink)]:
    polygon([(164,y+13),(484,y-22),(800,y-20),(1110,y+9),(1042,y+482),(238,y+482)],c,12)
for row in range(13):
    for col in range(22):
        oval(279+34*col+row%2*15,1212+row*33,8-row*.46,8-row*.46,plum)
plate(261,1150,755,161,gold)
word(640,1219,'CLAW  RESULTS',119,white,9)
word(640,1590,'S H E E P   C A U G H T',47,lime,4)
plate(202,1644,876,138,plum)
word(410,1704,'BEST GRAB',46,white)
word(800,1704,'MAX COMBO',46,white)
for k in [-1,1]:
    star(640+k*361,1430,63,gold,5,7)
    star(640+k*304,1527,29,white,4,3)
# Timer state and small wordmarks.
plate(1290,890,742,126,gold)
word(1661,941,'FINAL GOLDEN CLAW',68,ink)
plate(1290,1020,742,126,ink)
word(1661,1071,'GOLD IN',55,gold)
plate(1290,1150,742,126,ink)
word(1661,1201,'GOLDEN CATCH!',70,gold)
plate(1290,1280,742,126,ink)
word(1661,1331,'FULL CLAW!',70,lime)
plate(1290,1410,742,126,ink)
word(1661,1461,'NICE CATCH!',70,white)
plate(1290,1540,742,126,ink)
word(1661,1591,'TIME UP',70,white)
# Inky edge shading, radial speed marks and broken impact rings.
d.rectangle((1350*S,50*S,1390*S,90*S),ink)
# Use a smooth vignette all the way to the corners.
for y in range(256):
    for x in range(256):
        v=((x-128)**2+(y-128)**2)/16384
        d.rectangle(((1720+x)*S,(1720+y)*S,(1721+x)*S-1,(1721+y)*S-1),(18,4,43,min(255,int(124*v*v))))
for i in range(56):
    a=i*2*pi/56
    def polar(angle,length):
        return (1480+cos(angle)*length,1855+sin(angle)*length)
    outer=170+sin(i*13)*11
    polygon([polar(a-.017,outer),polar(a+.017,outer),polar(a,107+24*cos(i*5))],white if i%3 else gold)
for i in range(7):
    a=i*2*pi/7
    polygon([polar(a+j*.035,100-j*.29) for j in range(21)]+
            [polar(a+j*.035,86+j*.36) for j in reversed(range(21))],gold if i%2 else white)
d.rectangle((1410*S,50*S,1450*S,90*S),'#ffffff')
atlas.resize((2048,2048),Image.Resampling.LANCZOS).save(Path('Assets/_Project/Resources/ToyDash/ClawShow.png'))


