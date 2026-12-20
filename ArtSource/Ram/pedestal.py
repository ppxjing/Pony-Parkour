"""Winged sanctuary plinth, in metres. Origin is the centre of the nameplate."""
def build(profile,loft,pair,gold,edge,bronze,dark,blue,ice,gem,white,finish,detail=True):
    enamel=finish('Deep lagoon','092434',.1)
    def lathe(title,material,rings):
        profile(title,[(0,0,z,r,r*.78) for z,r in rings],material,32,1,False)

    # Chamfered abacus under the ram and stepped undercut brass moulding.
    lathe('Altar',blue,[(-1.47,.62),(-1.25,1.49),(-.84,2.18),(.79,2.15),(1.18,1.88),(1.46,1.34)])
    lathe('Luminous channel',ice,[(1.18,1.89),(1.32,1.72)])
    lathe('Upper lip',gold,[(1.29,1.75),(1.39,1.94),(1.46,1.86),(1.5,1.51)])
    lathe('Scotia',bronze,[(.95,2.24),(1.06,2.32),(1.16,2.06)])
    lathe('Sun rim',edge,[(1.09,2.28),(1.16,2.32),(1.2,2.13)])
    lathe('Keel',gold,[(-1.61,.56),(-1.48,1.14),(-1.37,1.26),(-1.21,1.33)])
    lathe('Lower light',ice,[(-1.5,.97),(-1.43,1.26)])

    def panel(title,w,h,y,cut,mat,depth,bevel):
        def section(d,b):
            x,z=w-b,h-b
            return [(u,d,v) for u,v in ((x-cut,z),(-x+cut,z),(-x,z-cut),(-x,-z+cut),
                (-x+cut,-z),(x-cut,-z),(x,-z+cut),(x,z-cut))]
        loft(title,[section(y+depth,bevel),section(y+depth*.63,0),section(y+depth*.3,0),section(y,bevel)],mat,False)
    panel('Backing',3.36,1.105,-1.99,.49,blue,1.28,.1)
    panel('Outer chamfer',3.31,1.08,-2.075,.43,gold,.27,.059)
    panel('Bright cut',3.225,1.003,-2.11,.4,edge,.09,.022)
    panel('Recess',3.17,.956,-2.14,.37,bronze,.085,.019)
    panel('Inscription field',3.12,.905,-2.17,.34,enamel,.08,.018)

    def jewel(x,y,z,w,h):
        for i,(k,mat) in enumerate([(1,gold),(.85,edge),(.75,dark),(.62,gem),(.44,ice)]):
            a=y-i*.2*w
            profile('Lozenge',[(x,a,z-h*k,.008,.006),(x,a,z,w*k,w*k*.54),(x,a,z+h*k,.008,.006)],mat,6,1,False)
    jewel(0,-1.88,-1.48,.52,.82)
    for s in (-1,1):
        def stroke(title,points,mat,n=8,depth=.62,steps=4,smooth=False):
            return pair(s,title,points,mat,n,depth,steps,smooth)
        # Each feather has a raised central keel and a thin, contrasting vane.
        for j in range(4):
            length=4.76-.24*j
            height=2.22-.89*j
            path=[(2.62,-.68,-.45+.14*j,.035),(3.27,-.91-.14*j,.54-.26*j,.33),
                  (length-.49,-.9-.16*j,height-.57+.16*j,.216),(length,-.69-.2*j,height,.009)]
            stroke('Wing quill',path,gold if j%2==0 else edge,6,.82)
            if detail:
                stroke('Vane',[(x,y-.63*r,z,r*.62) for x,y,z,r in path],blue if j%2==0 else bronze,6,.59)
                stroke('Vein',[(x,y-.98*r,z,r*.125) for x,y,z,r in path],ice if j==0 else edge,5,.82)
        stroke('Finial',[(2.39,-1.19,.67,.03),(2.92,-1.36,1.1,.21),(3.29,-1.39,1.76,.012)],edge)
        stroke('Shield bracket',[(2.63,-2.08,-1.02,.022),(3.22,-2.07,-.62,.17),(3.54,-1.95,.17,.18),(3.57,-1.68,.91,.012)],gold)
        jewel(s*3.28,-2.09,.01,.33,.59)
        stroke('Gorget',[(.09,-1.82,-1.66,.02),(.89,-1.77,-1.36,.17),(1.88,-1.66,-1.08,.26),(2.88,-1.71,-.88,.016)],gold)
        if not detail: continue
        stroke('Gorget inlay',[(.28,-1.93,-1.56,.01),(.89,-1.88,-1.36,.063),(1.88,-1.83,-1.08,.083),(2.69,-1.74,-.92,.006)],blue)
        stroke('Scroll',[(.24,-1.86,-1.42,.012),(1.18,-1.84,-1.83,.059),(2.07,-1.7,-1.6,.047),
                         (2.3,-1.74,-1.18,.075),(2.03,-1.82,-1.21,.067),(2.08,-1.9,-1.43,.01)],edge,7,1)
        jewel(s*1.17,-1.85,-1.86,.126,.27)
        for j in range(3):
            stroke('Sun petal',[(.1,-1.64,-1.34,.015),(.48+.18*j,-1.57,-1.76+.14*j,.11),
                               (.58+.29*j,-1.56,-2.14+.18*j,.009)],edge if j==1 else gold,6,.77)
        for j in range(4):
            x=1.08+j*.4
            profile('Stud',[(s*x,-2.092,z,.05 if z==1.041 else .01,.047) for z in (.98,1.041,1.1)],edge,6,1,False)
