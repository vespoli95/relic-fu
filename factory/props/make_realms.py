"""Build Unity arena resources 11-14. Run with Python 3, pillow, numpy, shapely and mapbox-earcut.
Coordinates here are metres at full size, with +y down the layout like Layouts.json.
The floor, the fall outlines and the painted decks all use the same triangles.
"""
from pathlib import Path
from math import sin, cos, pi, atan2, hypot
import copy, gzip, json, random, re, struct, uuid
import numpy as np
from PIL import Image, ImageDraw
from shapely.geometry import Point, Polygon, LineString, box
from shapely.ops import unary_union
import mapbox_earcut
import make_props as art

RES = Path(__file__).resolve().parents[2] / 'Assets/Resources'
LAYOUT = RES / 'Arenas/Layouts.json'
existing = json.loads(LAYOUT.read_text(encoding='utf8'))['layouts']
old = existing[:10]
W, D = 47, 30
TAU = 2*pi
names = ['Miller’s Weir', 'The White Stair', 'Foxfire Hollow', 'Orrery of Saints']
hints = ['Fall in and the current sweeps you away.', 'Climb the stairs to fight from high ground.',
         'Break through the hedges to open a shortcut.', 'Watch your step on the islands and bridges.']
# Stone, shade, pale, cap, roof, eave.
palettes = ['B8906E 705040 E8BD88 854827 B83925 842722', '92ADCC 52698B E9FCFF CEE9FF 34537C 1D3150',
            'A6774D 5E372D DCA360 704423 972F2E 5D242A', '756195 403560 C8A7CA E3AC55 572C84 331B60']
buildings = [art.hall, art.turret, art.well, art.chapel]
sources = [2, 6, 8, 3]


def meta(path, template):
    target = Path(str(path)+'.meta')
    if target.exists():
        return
    text = Path(str(template)+'.meta').read_text()
    uid = uuid.uuid5(uuid.NAMESPACE_URL, 'realms/'+path.relative_to(RES).as_posix()).hex
    target.write_text(re.sub(r'^guid: .*', 'guid: '+uid, text, flags=re.M))


def props(i):
    source, part = sources[i], buildings[i]
    c = art.CASTLES[11+i] = dict(art.CASTLES[source], shades=palettes[i].split())
    folder = RES / 'Props' / str(11+i)
    folder.mkdir(exist_ok=True)
    meta(folder, RES/'Props/1')
    models = dict(curtain0=art.curtain(c), curtain1=art.curtain(c, False), corner=art.corner(c),
                  gatehouse=art.gatehouse(c), **{part.__name__: part(c)})
    for name in ['tower', 'bridge', 'road', 'step', 'chain', 'banner']:
        models[name] = art.ARENAS[source][name]
    for size in ['wall','short']:
        for j in range(3):
            models[size+str(j)] = art.ARENAS[[2,6,4,7][i]][size+str(j)]
    for name, model in models.items():
        model.save(str(folder), name)
        meta(folder/(name+'.obj'), RES/'Props/1/banner.obj')
    art.inks(str(folder/'inks.png'), 11+i)
    meta(folder/'inks.png', RES/'Props/1/inks.png')


def vec(x,y):
    return dict(x=round(x,7),y=round(y,7))


def triangulate(shape):
    pts, ends = [], []
    for ring in [shape.exterior,*shape.interiors]:
        pts.extend(list(ring.coords)[:-1])
        ends.append(len(pts))
    indexes = mapbox_earcut.triangulate_float64(np.array(pts), np.array(ends,dtype=np.uint32))
    return pts, ends, indexes.reshape(-1,3)


def wall(x,y,dx=0,along=False,short=False):
    return dict(Nx=x,Nz=y,Sections=[dict(X=dx,Z=0,AlongZ=along,Short=short)])


def layout(i):
    global bridges, deck, edges, tiles, triangles
    bp = copy.deepcopy(old[sources[i]-1])
    bp.update(Id=11+i,Name=names[i],Hint=hints[i],Hazard=False,Pads=[],Traps=[],LeftOut=[],PillarLayout=[],
              PillarScale=[],KeepPillars=[],HasCenterWell=False,Moats=[],Barrels=[],Portals=[],Foliage=[],
              ElevatedStructures=[],Moat=old[[0,2,3,9][i]]['Moat'],Gate=vec(0,.5))
    bp.pop('Rune',None)
    bp.pop('RuneColor',None)
    bp['Castle'] = [dict(Model='gatehouse',Nx=0,Nz=-.5,X=0,Z=0,Turn=0),
                    dict(Model=buildings[i].__name__,Nx=-.5,Nz=-.18,X=-5,Z=0,Turn=0)]
    edges = [(-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5)]
    bridges = []
    spots = [(-.41,-.29),(.41,.29),(.41,-.28),(-.41,.28),(-.28,.06),(.28,-.06),(-.055,-.33),(.055,.33)]
    crates = [(-.29,-.33),(.29,.33),(-.432,.18),(.432,-.18)]
    walls = [wall(-.5,-.04,2.22),wall(.5,.04,-2.22)]
    if i == 0:
        for side in [-1,1]:
            for z in [-.22,.22]:
                bridges.append(((side*.18*W, (z-side*.075)*D),5.25,4.4,0))
        banks = [box(l*W,-15,r*W,15) for l,r in [(-.5,-.23),(-.13,.13),(.23,.5)]]
        deck = unary_union(banks+[box(x-w/2,y-d/2,x+w/2,y+d/2) for (x,y),w,d,a in bridges])
        bp.update(Fall=1)
    elif i == 1:
        edges = [(-.5,-.5),(.28,-.5),(.28,-.4),(.5,-.4),(.5,.5),(-.28,.5),(-.28,.4),(-.5,.4)]
        for side in [-1,1]:
            bp['ElevatedStructures'].append(dict(Name='SnowTerrace'+str(side),Nx=.395*side,Nz=.22*side,
                Width=5,Depth=5,TopY=1.65,StairsSide=int(side>0),StairsLength=2.6,StairsWidth=3.6))
        spots = [(-.4,.26),(.4,-.26),(-.19,-.35),(.19,.35),(-.25,.09),(.25,-.09),(-.053,.33),(.053,-.33)]
        walls = [wall(-.5,.095,1.33,short=True),wall(.5,-.095,-1.33,short=True),wall(.18,-.29,along=True),wall(-.18,.29,along=True)]
        crates = [(-.32,.29),(.32,-.29)]
    elif i == 2:
        edges = [(-.5,-.5),(-.29,-.5),(-.29,-.30),(-.12,-.30),(-.12,-.5),(.29,-.5),(.29,-.36),(.5,-.36),
                 (.5,.5),(.29,.5),(.29,.30),(.12,.30),(.12,.5),(-.29,.5),(-.29,.36),(-.5,.36)]
        walls = [wall(-.5,-.09,2.22),wall(.5,.09,-2.22),wall(.19,-.24),wall(-.19,.24)]
        crates = [(-.4,.15),(.4,-.15),(-.39,-.33),(.39,.33)]
        spots = [(-.425,-.22),(.425,.22),(.41,-.26),(-.41,.26),(-.24,-.02),(.24,.02),(-.04,.34),(.04,-.34)]
    else:
        # The southern island meets the drawbridge at its landing.
        pieces = [Point(0,0).buffer(7.15,quad_segs=10),box(-18.5,10,-11.5,15)]
        spots,crates = [],[]
        for x,y in [(-15,-7.5),(15,7.5),(15,-7.5),(-15,7.5)]:
            pieces += [Point(x,y).buffer(6.52,quad_segs=8),LineString([(0,0),(x,y)]).buffer(2.4,cap_style=2)]
            bridges.append(((x*.512,y*.512),4.55,4.8,atan2(y,x)))
            spots.extend([((x-3.55)/W,(y+.6)/D),((x+3.55)/W,(y-.6)/D)])
        spots = spots[::2]+spots[1::2]
        deck = unary_union(pieces)
        bp.update(Fall=2,Gate=vec(-15/W,.5))
        walls = [dict(Nx=-15/W,Nz=.5,Sections=[dict(X=-2.94,Z=1.34,AlongZ=True,Short=True)]),
                 wall(15/W,-.32,short=True),wall(-15/W,-.32,short=True),wall(15/W,.32,short=True)]
    if i in (1,2):
        deck = Polygon([(x*W,y*D) for x,y in edges])
    tiles,ends,triangles = triangulate(deck)
    if bp.get('Fall'):
        bp.update(Deck=[vec(x/W,y/D) for x,y in tiles],LoopEnds=ends)
    bp.update(Polygon=[vec(x,y) for x,y in edges],Triangles=triangles[:,::-1].flatten().tolist(),Walls=walls,
              SpawnLayout=[vec(*p) for p in spots],CrateLayout=[vec(*p) for p in crates])
    return bp


def rgb(ink):
    return tuple(bytes.fromhex(ink))


def surface(i):
    # A stone mosaic with an inlaid wind rose and a different charge in each centre.
    base, grout, dark, light = [s.split() for s in [
        'DFAC77 915F43 65323A FFDD8A', 'BCDAEC 7692AC 243C62 D9FEFF',
        'B67949 764331 542237 FFBE46', '89719A 594276 2F194C FFE99B']][i]
    size = 2048
    im = Image.new('RGB',(size,1312),rgb(grout))
    brush = ImageDraw.Draw(im)
    for y in range(0,1312,52):
        for x in range(-54*(y//52%2),size,108):
            tint = random.randint(-9,9)
            c = tuple(a+tint for a in rgb(base))
            brush.rounded_rectangle((x,y,x+106,y+50),4,fill=c,outline=tuple(a+13 for a in c),width=2)
    cx,cy = size//2,656
    def line(points,c,n):
        brush.line([(cx+x,cy+y) for x,y in points],fill=rgb(c),width=n,joint='curve')
    def circle(r,c,n=0,x=0,y=0):
        brush.ellipse((cx+x-r,cy+y-r,cx+x+r,cy+y+r),fill=None if n else rgb(c),outline=rgb(c),width=n)
    def star(r,n,inner,c):
        brush.polygon([(cx+(r if j%2==0 else inner)*sin(j*pi/n),cy+(r if j%2==0 else inner)*cos(j*pi/n))
                       for j in range(n*2)],fill=rgb(c))
    for r,col,t in [(214,dark,5),(205,light,4),(196,dark,4),(127,dark,0),(118,light,4)]:
        circle(r,col,t)
    for j in range(16):
        a = j*TAU/16
        def ray(r,b=0):
            return (r*cos(a+b), r*sin(a+b))
        line([ray(128,-.19),ray(190 if j%2 else 161),ray(128,.19)],dark,8)
        line([ray(127),ray(175 if j%2 else 148)],light,7)
        circle(6,light,0,*ray(200))
    if i==0:
        circle(71,light,11)
        for j in range(10):
            a=j*TAU/10
            line([(0,0),ray(85)],light,8)
            line([ray(85,-.13),ray(85,.13)],light,13)
        circle(25,dark)
        circle(19,light)
    if i==1:
        for j in range(6):
            a=j*TAU/6
            line([(0,0),ray(98)],light,12)
            line([ray(80,-.36),ray(48),ray(80,.36)],light,10)
        circle(28,light)
    if i==2:
        for s in [-1,1]:
            brush.polygon([(cx+s*x,cy+y) for x,y in [(0,-35),(33,-35),(80,-90),(77,-12),(95,8),(0,82)]],fill=rgb(light))
            line([(s*54,-4),(s*20,9)],dark,14)
        circle(13,dark,0,0,56)
    if i==3:
        star(99,8,38,light)
        circle(29,dark)
        star(25,4,8,light)
    for ring in [deck.exterior,*deck.interiors]:
        points = [(x*size/W,y*1312/D) for x,y in ring.coords]
        for c,n in [(dark,32),(light,20),(grout,10)]:
            line(points,c,n)
    # Pairs of flat stone roundels, with no active hazard ring or warning flash.
    sx,sy = [(15.8,-4.7),(8,4.4),(8.6,3.6),(15,5.45)][i]
    for sign in [-1,1]:
        cx,cy = size//2+sign*sx*size/W,656+sign*sy*1312/D
        for r,c in [(62,grout),(57,light),(54,dark)]:
            circle(r,c)
        for j in range(8):
            circle(3,light,0,44*cos(j*pi/4),44*sin(j*pi/4))
        star(33,4,11,['77E4DE','BEF7FF','BCED65','EDBDFE'][i])
        circle(6,dark)
    rng = np.random.default_rng(i)
    texture = np.asarray(im).astype(float) + rng.normal(0,3,(1312,2048,1))
    path = RES/f'Arenas/{i+11}.jpg'
    Image.fromarray(texture.clip(0,255).astype('uint8')).save(path,quality=94)
    meta(path, RES/'Arenas/1.jpg')
    # Tileable colour variation for the landscape below the castle.
    y,x = np.mgrid[0:512,0:512]*TAU/512
    noise = (7*np.sin(3*y+np.sin(x*4))+4*np.cos(7*x+3*y)+rng.normal(0,4,x.shape))
    col = ['126884','9BB7CF','533326','191236'][i]
    t = Image.fromarray((np.array(rgb(col))+noise[:,:,None]).clip(0,255).astype('uint8'))
    if i==3:
        stars = ImageDraw.Draw(t)
        for _ in range(160):
            x,y = rng.integers(0,512,2)
            r = random.choice([1,1,2,3])
            stars.line((x-r,y,x+r,y),fill='#D9C9FF')
            stars.line((x,y-r*2,x,y+r*2),fill='#FCDFAD')
    path = RES/f'Scenery/Terrain{i+11}.jpg'
    t.save(path,quality=95)
    meta(path, RES/'Scenery/Terrain1.jpg')


class Mesh:
    def __init__(self):
        self.vertices, self.faces = [], []

    def face(self, pts, ink, top=False):
        # Points in (x, layout y, height). Unity swaps the last two and negates y.
        a,b,c = pts[:3]
        n = art.unit(art.cross(art.sub(b,a), art.sub(c,a)))
        if top and n[2]<0:
            pts = pts[::-1]
            n = [0,0,1]
        base = len(self.vertices)
        for x,y,h in pts:
            self.vertices.append([x,h,-y,n[0],n[2],-n[1],x,-y,*[(v/255)**2.2 for v in rgb(ink)]])
        for k in range(2,len(pts)):
            self.faces.extend([base,base+k,base+k-1])

    def prism(self, bottom, top, z, height, ink):
        a = [(x,y,z) for x,y in bottom]
        b = [(x,y,z+height) for x,y in top]
        for j in range(len(a)):
            self.face([a[j-1],a[j],b[j],b[j-1]],ink)
        self.face(b,ink,True)

    def block(self,x,y,z,w,d,h,ink,angle=0):
        pts = [(x+a*w*cos(angle)-b*d*sin(angle),y+a*w*sin(angle)+b*d*cos(angle))
               for a,b in [(-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5)]]
        self.prism(pts,pts,z,h,ink)

    def column(self,x,y,z,r,h,c,cap=1,n=8):
        def ring(k): return [(x+k*r*cos(j*TAU/n),y+k*r*sin(j*TAU/n)) for j in range(n)]
        self.prism(ring(1),ring(cap),z,h,c)

    def pack(self):
        assert len(self.vertices)<65535
        return (struct.pack('<ii',len(self.vertices),len(self.faces)) +
                np.array(self.vertices,'<f4').tobytes()+np.array(self.faces,'<i4').tobytes())


class Scene:
    def __init__(self,i):
        self.id = i+11
        self.nodes, self.paints, self.buffers = [],[],[]
        # Keep the native crate model and arena lighting.
        with gzip.open(RES/f'Scenery/{sources[i]}.bytes') as f:
            assert f.read(4)==b'RF01'
            data=json.loads(f.read(int.from_bytes(f.read(4),'little')))
            self.lights = data['lights']
            self.lights[:3] = [[2.1,1.78,1.45],[1.65,1.85,2.1],[2.35,1.53,.88],[1.55,1.28,2]][i]
            self.lights[3:6] = [[.42,.38,.34],[.37,.42,.48],[.42,.32,.28],[.44,.33,.54]][i]
            crate=next(n for n in data['nodes'] if n['name']=='Crate_0')
            for j in range(crate['mesh']+1):
                head=f.read(8)
                n,k=struct.unpack('<ii',head)
                self.crate=head+f.read(n*44+k*4)
            self.cratepaint=data['paints'][crate['paint']]

    def add(self,name,m=None,x=0,y=0,h=0,parent=-1,anim=None,paint=None,scale=(1,1,1),turn=0,**kwargs):
        material = paint or dict(kind='Surface',color=[1,1,1],alpha=1,rough=.9,vertex=True,
                                 doubleSided=True,repeat=[1,1],offset=[0,0],texture='')
        material.update(kwargs)
        if material not in self.paints: self.paints.append(material)
        index = -1
        if m is not None:
            raw=m.pack() if isinstance(m,Mesh) else m
            if raw not in self.buffers: self.buffers.append(raw)
            index=self.buffers.index(raw)
        self.nodes.append(dict(name=name,parent=parent,p=[x,h,-y],s=scale,q=[0,sin(turn/2),0,cos(turn/2)],mesh=index,
                               paint=self.paints.index(material),anim=anim or [],cast=name not in ['CourtyardFloor','Landscape','Current'],receive=True))
        return len(self.nodes)-1

    def save(self):
        data=dict(width=41,depth=26,meshes=len(self.buffers),lights=self.lights,nodes=self.nodes,paints=self.paints)
        header=json.dumps(data,ensure_ascii=False,separators=(',',':')).encode()
        path=RES/f'Scenery/{self.id}.bytes'
        path.write_bytes(gzip.compress(b'RF01'+struct.pack('<i',len(header))+header+b''.join(self.buffers),mtime=0))
        meta(path,RES/'Scenery/1.bytes')


def scenery(i,bp):
    scene=Scene(i)
    stone,shade,pale,cap,roof,eave=palettes[i].split()
    gold='F2C23D'
    floor = Mesh()
    for tri in triangles:
        floor.face([(*tiles[k],0) for k in tri],'FFFFFF',True)
    scene.add('CourtyardFloor',floor,texture='Floor'+str(11+i),repeat=[1/W,1/D],offset=[.5,.5],scale=(41/W,1,26/D))
    land=Mesh()
    land.block(0,0,-.1,160,130,.1,'FFFFFF')
    scene.add('Landscape',land,h=[-1.6,-.8,-.8,-10][i],texture='Terrain'+str(11+i),repeat=[.037,.037],unlit=i==3)
    cube=Mesh()
    cube.block(0,0,-.5,1,1,1,stone)
    scene.add('CastleTerraceStep',cube,h=-1)
    for j,(x,y) in enumerate(edges):
        u,v=edges[(j+1)%len(edges)]
        dx,dy=(u-x)*41,(v-y)*26
        angle=atan2(dy,dx)
        depth=[2.1,2.1,1.7,2.1][i]
        scene.add('Wall_Edge_'+str(j),cube,(x+u)*20.5+.57*sin(angle),(y+v)*13-.57*cos(angle),
                  depth/2-.22,scale=(hypot(dx,dy)+1.1,depth,1.14),turn=angle)
    for x in [-1,1]:
        for y in [-1,1]:
            scene.add(f'CornerTower_{x}_{y}',None,x*21,y*(10.9 if (i==1 and x*y<0 or i==2 and x*y<0) else 13.5))
        banner=Mesh()
        banner.column(0,0,0,.09,2.9,shade)
        banner.column(0,0,2.8,.18,.45,gold,.1)
        parent=scene.add('StandardPole',banner,x*5.1,-13.46,1.66)
        hanger=scene.add('Flag',parent=parent,h=2.6,anim=[3,x])
        scene.add('BannerCloth',parent=hanger)
    for j,p in enumerate(bp['CrateLayout']):
        scene.add('Crate_'+str(j),scene.crate,p['x']*41,p['y']*26,paint=scene.cratepaint)
    for p in bp['ElevatedStructures']:
        parent=scene.add(p['Name'])
        # Platforms use the full-size offsets applied by ArenaScenery.
        x,y=p['Nx']*41,p['Nz']*26
        top=Mesh()
        top.block(x,y,0,5,5,1.45,shade)
        top.block(x,y,1.43,5.1,5.1,.16,stone)
        top.block(x,y,1.59,5,5,.06,'F2FFFF')
        for r,c in [(2,cap),(1.88,roof),(1.79,'CEE9FF'),(1.56,'EFFFFF')]:
            top.column(x,y,1.65,r,.08-r*.03,c)
        scene.add('Ice landing',top,parent=parent)
        steps=Mesh()
        for k in range(9):
            steps.block(x-(1 if x>0 else -1)*(2.5+(k+.5)*2.6/9),y,0,.287,3.6,1.65*(9-k)/9,pale if k%2 else stone)
        scene.add('Ice steps',steps,parent=parent)
    # Masonry beneath each exposed lip.
    for j,ring in enumerate([deck.exterior,*deck.interiors]):
        rim=Mesh()
        for a,b in zip(ring.coords,list(ring.coords)[1:]):
            for z,h,c in [(-.24,.24,cap),(-.79,.55,shade),(-.91,.12,stone)]:
                rim.face([(*a,z),(*b,z),(*b,z+h),(*a,z+h)],c)
        scene.add('Masonry'+str(j),rim,scale=(41/W,1,26/D))
    for j,((x,y),w,d,a) in enumerate(bridges):
        bridge=Mesh()
        for k in range(11):
            bridge.block(((k+.5)/11-.5)*w,0,.015,w/11-.03,d,.065,
                         (['C97B40','EA9952'] if i==0 else ['D6A5CF','B885BC'])[k%2])
        for side in [-1,1]:
            bridge.block(0,side*(d/2-.09),0,w,.18,.15,'784128' if i==0 else gold)
            for q in range(-2,3):
                bridge.column(q*w/5,side*(d/2-.09),.15,.076,.055,gold)
        # Bake the rotation before non-uniform scaling.
        for p in bridge.vertices:
            for k in [0,3]:
                u,v=p[k],p[k+2]
                p[k],p[k+2]=u*cos(a)+v*sin(a),-u*sin(a)+v*cos(a)
        scene.add('Crossing'+str(j),bridge,x*41/W,y*26/D,scale=(41/W,1,26/D))
    if i==0:
        for s in [-1,1]:
            water=Mesh()
            water.face([(-1.1,-13.5,0),(1.1,-13.5,0),(1.1,13.5,0),(-1.1,13.5,0)],'FFFFFF')
            scene.add('Current',water,s*.18*41,0,-.31,scale=(2,1,1),kind='Current')
            wheel=Mesh()
            for k in range(12):
                angle=k*TAU/12
                wheel.block(cos(angle)*1.55,sin(angle)*1.55,0,.36,.88,.62,'BE743B',angle)
                wheel.block(cos(angle)*.8,sin(angle)*.8,.26,1.5,.13,.15,'73452F',angle)
            wheel.column(0,0,0,.43,.78,gold)
            scene.add('Millwheel',wheel,s*7.4,-13.48,2.65,anim=[5,0])
    if i in (1,2):
        for side in [-1,1]:
            for j in range(68):
                m=Mesh()
                x,y=(random.uniform(25,34)*side,random.uniform(-20,20)) if j<30 else (random.uniform(-28,28),side*random.uniform(17,22))
                if abs(x)<4 or (x<0 and abs(y+5)<5): continue
                r=random.uniform(.8,1.95)
                m.column(0,0,-1,.25,2,'573930')
                if i==1:
                    for k in range(3):
                        z=.35+k*r*.91
                        m.column(0,0,z,r*(1-.18*k),r*1.65,'284865',.06)
                        m.column(0,0,z+.32,r*(.95-.17*k),r*1.58,'E9FBFF',.04)
                else:
                    c=random.choice(['A22924','EE7421','F9B12C','762536','B14820'])
                    m.column(0,0,.46,r*.55,r,c,1.17)
                    m.column(0,0,.46+r,r*1.17,r,c,.32)
                    for branch in range(3):
                        a=branch*TAU/3
                        m.column(.83*r*cos(a),.83*r*sin(a),.45,r*.52,.9*r,c,.75,6)
                scene.add('OuterTree_'+str(j),m,x,y)
            if i==2:
                for k in range(3):
                    tent=Mesh()
                    tent.column(0,0,-.88,1.74,2,'E2CBA6')
                    for j in range(12):
                        a,b=j*TAU/12,(j+1)*TAU/12
                        tent.face([(2*cos(a),2*sin(a),1),(2*cos(b),2*sin(b),1),(0,0,3.4)],
                                  'EBCE96' if j%2 else 'B62F26')
                    scene.add('Pavilion',tent,side*26,(k-1)*4.7)
                for k in range(9):
                    flame=Mesh()
                    flame.column(0,0,0,.18,.52,'BDFF74',.02)
                    scene.add('Foxfire',flame,side*(6+random.random()*3),side*(8.8+random.random()*2),1.8,
                              anim=[1,k,.9,.28,.65],unlit=True)
    if i==3:
        for s in [-1,1]:
            for t in [-1,1]:
                # Brass armillaries suspended over the gaps.
                m=Mesh()
                m.column(0,0,-.65,.7,.8,'49D3DB',.65)
                m.column(0,0,.15,.46,.46,'A0FAFF',.12)
                for k in range(3):
                    for j in range(24):
                        a=j*TAU/24
                        r=1.65-.16*k
                        m.block(r*cos(a),r*sin(a),.73*cos(a+2*k),.12,.44,.19,gold,a)
                scene.add('Armillary',m,s*6.4,t*10.3,.2,anim=[1,t,.8,.2,.42*s])
    scene.save()


if __name__=='__main__':
    layouts=old.copy()
    for i in range(4):
        random.seed(i+11)
        props(i)
        bp=layout(i)
        surface(i)
        scenery(i,bp)
        layouts.append(bp)
    # Preserve the authored formatting of the first ten layouts.
    text=LAYOUT.read_text(encoding='utf8')
    prefix=text.split(',\n    {\n      "Id": 11,')[0] if '"Id": 11,' in text else text.rsplit('\n  ]',1)[0]
    tail=json.dumps(dict(layouts=layouts[10:] + existing[14:]),ensure_ascii=False,indent=2).split('[\n',1)[1]
    LAYOUT.write_text(prefix+',\n'+tail+'\n',encoding='utf8')

