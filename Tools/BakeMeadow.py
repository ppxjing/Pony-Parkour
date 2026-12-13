"""Bake the music box toy parts. OBJ groups are the animation pivots. Requires Pillow."""
from math import pi, sin, cos, radians
from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parents[1] / 'Assets/_Project/Resources/ToyDash/SlotMachine'
out = (root/'Meadow.obj').open('w', newline='\n')
palette = []
count = 0
def group(name):
    print('g', name, file=out)

def shape(c,x,y,z,w,h,d,rot=0,p=1,n=12):
    # Rounded superellipsoids. Mirror X for Unity's OBJ importer.
    global count
    if c not in palette:
        palette.append(c)
        print('vt', (len(palette)-.5)/64, .5, file=out)
    color = palette.index(c)+1
    a = radians(rot)
    def power(t):
        return (1 if t>=0 else -1)*abs(round(t,10))**p
    for j in range(n//2+1):
        v = pi*j/(n//2)-pi/2
        for i in range(n):
            u = 2*pi*i/n
            X,Y,Z = w*power(cos(u)*cos(v)),h*power(sin(u)*cos(v)),d*power(sin(v))
            print('v %.5f %.5f %.5f'%(-x-X*cos(a)+Y*sin(a),y+Y*cos(a)+X*sin(a),z+Z),file=out)
    for j in range(n//2):
        for i in range(n):
            k = count+1+n*j
            a,b = k+i,k+(i+1)%n
            face = [a,b,b+n,a+n]
            if j==0: face.pop(0)
            if j==n//2-1: face.pop()
            print('f',*(f'{v}/{color}' for v in reversed(face)), file=out)
    count+=n*(n//2+1)

def board(c,x,y,z,w,h,d,r=0):
    shape(c,x,y,z,w,h,d,r,.22,24)

cream,wood,oak,honey,red,coral,mint,leaf,sky,rose,ink,white='FFE9BA F4B978 B5683E FFC343 D74438 FF7050 8EDBB4 308F78 55BBDD FF9189 472338 FFF9E6'.split()
def daisy(x,y,z,r):
    for j in range(6):
        a=j*pi/3
        shape(white,x+r*cos(a),y+r*sin(a),z,r*.77,r*.48,r*.42,60*j,1,8)
    shape(honey,x,y,z-r*.32,r*.67,r*.67,r*.53)

group('Cottage')
board(wood,0,.02,0,1.21,.76,.39)
board(cream,0,.05,-.35,1.21,.75,.082)
for x in [-.76,0,.76]:
    for color,r,z in [(wood,.372,-.44),(oak,.341,-.46),('623331',.318,-.474)]:
        shape(color,x,.227,z,r,r,.036,0,1,32)
        board(color,x,-.023,z,r,.27,.033)
for s in [-1,1]:
    # Layered eaves
    board(oak,.65*s,.855,0,.761,.115,.56,-20*s)
    board(cream,.65*s,.875,-.532,.764,.086,.06,-20*s)
    for i in range(6):
        x=.114+i*.222
        board(red if i%2 else coral,s*x,1.21-.364*x,-.01,.147,.097,.611,-20*s)
    board(leaf,1.254*s,.076,-.49,.122,.405,.044,-6*s)
    for j in [-1,0,1]:
        board(mint,s*(1.25+.068*j),.076,-.53,.034,.385,.025,-6*s)
    for y in [-.16,.3]:
        board(oak,s*(1.25+y*.1),y,-.57,.109,.027,.017,-6*s)
    daisy(s*1.23,.08,-.59,.048)
    shape(oak,.9*s,-.828,0,.139,.133,.23)
    daisy(.79*s,.644,-.557,.059)
board(red,0,-.706,0,1.269,.106,.545)
board(wood,0,-.513,-.02,1.244,.176,.512)
board(cream,0,-.323,-.048,1.264,.045,.528)
board(oak,0,-.533,-.573,.714,.225,.057)
board(cream,0,-.518,-.636,.688,.199,.047)
for s in [-1,1]:
    for j in range(3):
        shape(cream,s*(.665-.078*j),-.52,-.603,.129,.126+j*.036,.051)
    daisy(s*.985,-.503,-.589,.079)
    for j in [-1,1]:
        shape(leaf,s*(.99+.14*j),-.568,-.566,.069,.032,.032,32*j*s)
board(leaf,0,.793,-.62,.566,.149,.046)
board(mint,.927,1.108,-.543,.022,.258,.022,-14)
for side in [-1,1]:
    group('LeftDoor' if side < 0 else 'RightDoor')
    for j in range(5):
        height=.50+(.314**2-(.032+.062*j)**2)**.5
        board(mint if j%2 else '73C79D',side*(.031+.062*j-.316),height/2-.268,0,.032,height/2,.023)
    for y in [-.163,.185]:
        board(leaf,-side*.16,y,-.029,.145,.026,.014)
    daisy(-side*.245,.016,-.054,.036)
group('Pinwheel')
for j,c in enumerate([coral,honey,mint,sky]):
    a=j*pi/2
    shape(c,.142*cos(a),.142*sin(a),0,.158,.074,.046,j*90+26,.6,16)
shape(cream,0,0,-.05,.066,.066,.046)
group('Key')
board(oak,-.15,0,0,.18,.043,.049)
for s in [-1,1]:
    for j in range(36):
        a=j*pi/18
        shape(honey,.042+.095*cos(a),s*.107+.109*sin(a),0,.04,.04,.034,0,1,8)
shape(oak,0,0,-.033,.041,.042,.028)

for dark in [False,True]:
    group('Soot' if dark else 'Snow')
    wool,skin,blush=('453846','916059','E28075') if dark else ('FFF6DF','FFD3A2','FF9189')
    shape(wool,0,-.098,.04,.209,.219,.164)
    for s in [-1,1]:
        shape(wool,s*.246,.102,0,.104,.057,.062,-23*s)
        shape(rose,s*.251,.093,-.036,.076,.031,.036,-23*s)
    shape(wool,0,.125,.014,.248,.231,.18,0,1,20)
    shape(skin,0,.072,-.074,.195,.162,.152,0,1,24)
    for j in range(11):
        a=j*pi/10
        shape(wool,.207*cos(a),.11+.16*sin(a),-.094,.061,.063,.072,j*21)
    for j in range(-2,3):
        shape(wool,j*.067,.229-.011*j*j,-.163,.057,.057,.058)
    for s in [-1,1]:
        x=s*.081
        if dark or s<0:
            shape(ink,x,.091,-.212,.026,.036,.017)
            shape(white,x-.008,.104,-.229,.009,.011,.006)
        else:
            for t in [-1,1]:
                shape(ink,x+.014*t,.094,-.216,.023,.009,.009,-35*t)
        shape(blush,s*.119,.047,-.193,.033,.016,.009)
        if dark: shape(ink,x,.148,-.202,.046,.012,.011,s*24)
    shape(ink,0,.027,-.224,.046,.025,.01)
    for t in [-1,1]:
        shape(ink,.036*t,.042,-.224,.022,.009,.008,38*t)
    shape(rose,0,.014,-.231,.026,.011,.008)
    shape('B8534F',0,.064,-.231,.023,.013,.009)
    board(oak,0,-.195,-.174,.326,.136,.041)
    board('DB4342' if dark else '129481',0,-.184,-.202,.318,.125,.032)
    for s in [-1,1]:
        shape('583532',s*.199,-.056,-.235,.049,.043,.039)
        shape(ink,s*.199,-.072,-.273,.006,.018,.005)
group('Crown')
for j in [-1,0,1]:
    shape(honey,.08*j,0,0,.05,.087,.04,-24*j)
    shape(coral,.108*j,.079,0,.024,.024,.023)
board(honey,0,-.055,0,.133,.029,.05)
group('Star')
for j in range(5):
    a=2*pi*j/5
    shape(honey,-.228*sin(a),.228*cos(a),0,.165,.274,.134,72*j,.86)
shape('FFDB66',0,0,0,.268,.268,.16)
for name,col,thread in [('Berry','EA648B','FFABBA'),('Sea','41AEAF','8FE5C8'),('Lilac','9B7CCD','D9ABFF')]:
    group(name)
    shape(col,0,0,0,.45,.45,.45,0,1,16)
    for j in range(-3,4):
        shape(thread if j%2 else col,-.084*j,.062*j,0,.036,.46-.022*j*j,.46-.022*j*j,-36,1,16)
assert len(palette)<=64
im=Image.new('RGB',(64,1))
for i,c in enumerate(palette):
    im.putpixel((i,0),tuple(bytes.fromhex(c)))
im.save(root/'MeadowPalette.png')
