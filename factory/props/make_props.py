"""Makes the arena props in Assets/Resources/Props/<arena>/ as .obj models that share one small colour image.

Run: python factory/props/make_props.py
Needs only Python. Sizes are in metres, Y is up and -Z faces the camera. Edit a prop here rather than its .obj.
"""
import math, os, struct, zlib

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Resources', 'Props')
# The inks of the game's theme (Assets/Scripts/Core/Inks.cs), in the order of the colour image.
INKS = dict(gold='F2C23D', ember='F07A1E', ivory='FFF6CE', leaf='7CC242', teal='2FB5C4', ice='BFEAF2',
            violet='A66BE0', oak='8A5A2E', iron='4A505E', line='090B12')
NAMES = list(INKS)
SHADES = ['stone', 'shade', 'pale', 'cap', 'roof', 'eave']  # Each arena's own, for its castle. See CASTLES.
LINE = .035  # Width of the dark line around a shape.


def sub(a, b): return [a[i] - b[i] for i in range(3)]
def cross(a, b): return [a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0]]
def dot(a, b): return sum(x*y for x, y in zip(a, b))
def unit(a):
    n = math.sqrt(dot(a, a)) or 1
    return [x/n for x in a]


def turn(p, x=0, y=0, z=0):
    """Rotates a point by degrees around X, then Y, then Z."""
    a, b, c = p
    s, k = math.sin(math.radians(x)), math.cos(math.radians(x)); b, c = b*k-c*s, b*s+c*k
    s, k = math.sin(math.radians(y)), math.cos(math.radians(y)); a, c = a*k+c*s, -a*s+c*k
    s, k = math.sin(math.radians(z)), math.cos(math.radians(z)); a, b = a*k-b*s, a*s+b*k
    return [a, b, c]


class Prop:
    def __init__(self): self.faces = []  # (points, ink), with the outside where the points turn anticlockwise

    def solid(self, faces, ink, at=(0, 0, 0), rot=(0, 0, 0), line=LINE):
        """Adds a closed convex shape and, unless line is 0, a slightly larger one turned inside out as its outline."""
        middle = [sum(p[i] for f in faces for p in f)/sum(len(f) for f in faces) for i in range(3)]
        good = []
        for f in faces:
            n = cross(sub(f[1], f[0]), sub(f[2], f[0]))
            good.append(f if dot(n, sub(f[0], middle)) >= 0 else f[::-1])
        place = lambda p: [q+a for q, a in zip(turn(p, *rot), at)]
        for f in good: self.faces.append(([place(p) for p in f], ink))
        if not line: return
        normals = {}
        for f in good:
            n = unit(cross(sub(f[1], f[0]), sub(f[2], f[0])))
            for p in f: normals.setdefault(tuple(round(q, 5) for q in p), []).append(n)
        def grown(p):
            ns = normals[tuple(round(q, 5) for q in p)]
            n = unit([sum(q[i] for q in ns) for i in range(3)])
            return [q+m*line/max(.5, min(dot(n, k) for k in ns)) for q, m in zip(p, n)]
        for f in good: self.faces.append(([place(grown(p)) for p in f][::-1], 'line'))

    def box(self, at, size, ink, rot=(0, 0, 0), line=LINE):
        x, y, z = (s/2 for s in size)
        c = [[a, b, d] for a in (-x, x) for b in (-y, y) for d in (-z, z)]
        self.solid([[c[i] for i in f] for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3))], ink, at, rot, line)

    def drum(self, at, rings, sides, ink, rot=(0, 0, 0), line=LINE, skew=.5):
        """Stacked rings of (radius, height), such as a barrel. A single radius of 0 closes to a point."""
        pts = [[[r*math.cos(2*math.pi*(k+skew)/sides), y, r*math.sin(2*math.pi*(k+skew)/sides)] for k in range(sides)] for r, y in rings]
        faces = []
        for (r0, _), (r1, _), a, b in zip(rings, rings[1:], pts, pts[1:]):
            for k in range(sides):
                m = (k+1) % sides
                faces.append([a[k], a[m], b[0]] if r1 == 0 else [a[k], b[m], b[k]] if r0 == 0 else [a[k], a[m], b[m], b[k]])
        if rings[0][0]: faces.append(pts[0])
        if rings[-1][0]: faces.append(pts[-1])
        self.solid(faces, ink, at, rot, line)

    def plate(self, outline, thick, ink, at=(0, 0, 0), rot=(0, 0, 0), line=LINE):
        """A flat shape from (x, y) points, standing up and facing the camera."""
        a = [[x, y, -thick/2] for x, y in outline]; b = [[x, y, thick/2] for x, y in outline]; n = len(outline)
        self.solid([a, b]+[[a[i], a[(i+1) % n], b[(i+1) % n], b[i]] for i in range(n)], ink, at, rot, line)

    def leaf(self, outline, ink, at=(0, 0, 0), rot=(0, 0, 0)):
        """A thin flat shape that shows on both sides."""
        f = [[q+a for q, a in zip(turn((x, y, 0), *rot), at)] for x, y in outline]
        self.faces += [(f, ink), (f[::-1], ink)]

    def fold(self, base, left, tip, right, ink, at=(0, 0, 0), rot=(0, 0, 0), both=False):
        """Two triangles creased from base to tip, such as a petal. The outside is where local -Z ends up."""
        a, b, c, d = ([q+m for q, m in zip(turn(p, *rot), at)] for p in (base, left, tip, right))
        for f in ([a, b, c], [a, c, d]):
            if dot(cross(sub(f[1], f[0]), sub(f[2], f[0])), turn((0, 0, -1), *rot)) < 0: f = f[::-1]
            self.faces += [(f, ink)]+([(f[::-1], ink)] if both else [])

    def flat(self, at, r, sides, ink, rot=(0, 0, 0), inks=None):
        """A disc that faces up, or one wedge of it for each of the inks."""
        at_ = lambda a, q: [m+n for m, n in zip(turn((q*math.cos(a), 0, q*math.sin(a)), *rot), at)]
        edge = [at_(2*math.pi*(k+.5)/sides, r) for k in range(sides)]
        if inks: self.faces += [([list(at), edge[(k+1) % sides], edge[k]], inks[k % len(inks)]) for k in range(sides)]
        else: self.faces.append((edge[::-1], ink))

    def fit(self, x, y, z):
        """For wall tops: takes sizes in metres and undoes the arena's stretching of the block."""
        self.faces = [([[a/x, b/y, c/z] for a, b, c in f], ink) for f, ink in self.faces]
        return self

    def triangles(self): return sum(len(f)-2 for f, _ in self.faces)

    def save(self, folder, name, shades=SHADES):
        """shades: the names of the colours after the inks, in the order of the colour image."""
        os.makedirs(folder, exist_ok=True)
        with open(os.path.join(folder, name+'.obj'), 'w', newline='\n') as out:
            out.write('# Made by factory/props/make_props.py\n')
            names = NAMES+shades if any(ink in shades for _, ink in self.faces) else NAMES
            for i in range(len(names)): out.write(f'vt {(i+.5)/16:.5f} 0.5\n')
            v = 1
            for k, (f, ink) in enumerate(self.faces):
                n = unit(cross(sub(f[1], f[0]), sub(f[2], f[0])))
                # Unity mirrors X when it reads an .obj, so the file holds the mirror image.
                for p in f: out.write(f'v {-p[0]:.4f} {p[1]:.4f} {p[2]:.4f}\n')
                out.write(f'vn {-n[0]:.4f} {n[1]:.4f} {n[2]:.4f}\n')
                out.write('f '+' '.join(f'{v+i}/{names.index(ink)+1}/{k+1}' for i in reversed(range(len(f))))+'\n')
                v += len(f)


def inks_of(arena): return {**INKS, **dict(zip(SHADES, CASTLES[arena]['shades']))}


def inks(path, arena): colour_image(path, inks_of(arena).values())


def colour_image(path, colours):
    """One 16 pixel square for each ink and then for each of the arena's shades, in a row."""
    rgb = [bytes.fromhex(ink) for ink in colours]
    row = b'\0'+b''.join(c*16 for c in rgb)
    chunk = lambda k, d: struct.pack('>I', len(d))+k+d+struct.pack('>I', zlib.crc32(k+d))
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR', struct.pack('>IIBBBBB', 256, 16, 8, 2, 0, 0, 0))+chunk(b'IDAT', zlib.compress(row*16, 9))+chunk(b'IEND', b''))


SHIELD = [(-.5, .5), (.5, .5), (.5, 0), (.3, -.38), (0, -.6), (-.3, -.38), (-.5, 0)]


def sun(p, at, rot, size, thick, disc='gold', rays='gold', line=LINE, count=8):
    p.plate([(size*.5*math.cos(a*math.pi/4+.39), size*.5*math.sin(a*math.pi/4+.39)) for a in range(8)], thick*1.3, disc, at, rot, line)
    for i in range(count):
        a = i*2*math.pi/count; u, w = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        q = lambda r, s: (u[0]*r+w[0]*s, u[1]*r+w[1]*s)
        p.plate([q(size*.5, size*.16), q(size*.5, -size*.16), q(size, 0)], thick, rays, at, rot, line*.8)


# ---- Arena 1, Sunstone Courtyard: a tournament day

def sunflowers(stems):
    p = Prop()
    for x, z, h, s, lean in stems:
        p.box((x, h/2, z), (.07, h, .07), 'leaf', (0, 0, lean), line=.025)
        top = turn((0, h/2, 0), 0, 0, lean); at = (x+top[0], h/2+top[1], z-.05)
        face = (52, 0, -lean)
        q = lambda dx, dy, dz: tuple(a+b for a, b in zip(at, turn((dx, dy, dz), *face)))
        for i in range(8):
            a = i*math.pi/4; u, w = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)); r = lambda d, e: (u[0]*d+w[0]*e, u[1]*d+w[1]*e)
            p.leaf([r(s*.3, 0), r(s*.66, s*.26), r(s, 0), r(s*.66, -s*.26)], 'gold', at, face)
        p.plate([(s*.5*math.cos(i*math.pi/3), s*.5*math.sin(i*math.pi/3)) for i in range(6)], .1, 'oak', q(0, 0, -.03), face, line=.03)
        for side in (-1, 1):
            p.leaf([(0, 0), (.16, .12), (.36, .05), (.16, -.08)], 'leaf', (x, h*(.35 if side < 0 else .52), z-.04), (40*side, 0 if side > 0 else 180, 0))
    for i in range(6):
        a = i*60+15; c, s_ = math.cos(math.radians(a)), math.sin(math.radians(a))
        p.drum((c*.3, 0, s_*.3), [(.15, 0), (0, .4)], 4, 'leaf', (s_*24, 0, -c*24), line=0)
    return p


def spout():
    """A lion's head on the rim. Its mouth faces +Z, toward the middle."""
    p = Prop()
    p.box((0, .12, -.06), (.5, .24, .3), 'gold')
    p.box((0, .2, .06), (.36, .3, .26), 'gold')
    p.box((0, .14, .22), (.2, .14, .12), 'ivory', line=.025)
    for x in (-.17, .17): p.box((x, .38, 0), (.1, .12, .08), 'gold', line=.025)
    for x in (-.09, .09): p.box((x, .27, .2), (.05, .05, .03), 'line', line=0)
    return p


def merlon():
    """A block with a carved shield on top, its point toward -Z. The arena stretches it, so its units are the old block's."""
    p = Prop()
    p.box((0, -.02, 0), (1.08, .96, 1.12), 'oak', line=0)
    flat = lambda k: [(x*k*1.1, y*k*1.02+.05*k) for x, y in SHIELD]
    p.plate(flat(1), .2, 'iron', (0, .56, 0), (98, 0, 0), line=.03)
    p.plate(flat(.76), .3, 'ember', (0, .56, 0), (98, 0, 0), line=0)
    p.plate([(0, .3), (.2, .02), (0, -.26), (-.2, .02)], .4, 'gold', (0, .56, 0), (98, 0, 0), line=0)
    return p


def cloth(ink, trim):
    """A wall banner without its emblem. It hangs from its top edge, with forked ends."""
    p = Prop()
    p.plate([(-.4, 0), (.4, 0), (.4, -.98), (-.4, -.98)], .04, ink, line=0)
    for s in (-1, 1): p.plate([(s*.4, -.98), (0, -.98), (s*.4, -1.28)], .04, ink, line=0)
    for s in (-1, 1): p.box((s*.37, -.56, 0), (.06, 1.12, .055), trim, line=0)
    p.box((0, -.1, 0), (.8, .1, .055), trim, line=0)
    return p


def banner():
    p = cloth('ember', 'gold')
    p.plate([(0, -.28), (.22, -.55), (0, -.82), (-.22, -.55)], .06, 'gold', line=0)
    p.plate([(0, -.42), (.1, -.55), (0, -.68), (-.1, -.55)], .075, 'ivory', line=0)
    return p


def arc(r, wide, start, end, count):
    """The parts of a crescent: thick in the middle and pointed at both ends."""
    edge = []
    for i in range(count+1):
        a, w = math.radians(start+(end-start)*i/count), wide*math.sin(math.pi*i/count)
        edge.append(((r*math.cos(a), r*math.sin(a)), ((r-w)*math.cos(a), (r-w)*math.sin(a))))
    return [[a[0], b[0], b[1]] if i == 0 else [a[0], b[0], a[1]] if i == count-1 else [a[0], b[0], b[1], a[1]] for i, (a, b) in enumerate(zip(edge, edge[1:]))]


# ---- Arena 2, Sunken Moat Keep: a harbour

def shell():
    """A scallop on a wooden block, its hinge toward -Z. The block is wider than it is deep."""
    p = Prop(); lie = (98, 0, 0)
    p.box((0, -.02, 0), (1.08, .96, 1.12), 'oak', line=0)
    fan = lambda r, a: (r*.7*math.sin(math.radians(a)), r*math.cos(math.radians(a))-.46)
    p.plate([(-.2, -.58), (.2, -.58), *(fan(1.04, a) for a in (84, 50, 17, -17, -50, -84))], .2, 'line', (0, .54, 0), lie, line=0)
    p.box((0, .66, -.48), (.34, .12, .16), 'gold', line=0)
    for i in range(5):
        a = (i-2)*32
        p.fold((*fan(.1, a), -.14), (*fan(.84, a-13.5), -.12), (*fan(.98, a), -.3), (*fan(.84, a+13.5), -.12), 'ivory', (0, .54, 0), lie)
    return p


def anchor():
    p = cloth('teal', 'ivory')
    p.box((0, -.56, 0), (.07, .46, .07), 'ivory', line=0)
    p.box((0, -.42, 0), (.28, .06, .07), 'ivory', line=0)
    p.plate([(0, -.22), (.07, -.29), (0, -.36), (-.07, -.29)], .07, 'gold', line=0)
    for s in (-1, 1): p.plate([(0, -.86), (0, -.77), (s*.24, -.58), (s*.25, -.72)], .07, 'ivory', line=0)
    return p


def reeds(blades, tails, lily):
    p = Prop()
    for a, h, lean in blades:
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a)); x, z = c*.16, s*.16
        mid = (x+c*lean*.35, h*.62, z+s*lean*.35); tip = (x+c*lean, h, z+s*lean)
        w = lambda q, k: ([q[0]-s*k, q[1], q[2]+c*k], [q[0]+s*k, q[1], q[2]-c*k])
        (b0, b1), (m0, m1) = w((x, 0, z), .06), w(mid, .05)
        for f in ([b0, b1, m1, m0], [m0, m1, list(tip)]): p.faces += [(f, 'leaf'), (f[::-1], 'leaf')]
    for x, z, h, lean in tails:
        p.box((x, h/2, z), (.05, h, .05), 'leaf', (0, 0, lean), line=0)
        top = turn((0, h/2, 0), 0, 0, lean)
        p.drum((x+top[0], h/2+top[1], z), [(.085, -.2), (.085, .2)], 6, 'oak', (0, 0, lean), line=.03)
        p.drum((x+top[0], h/2+top[1], z), [(.03, .22), (0, .42)], 4, 'gold', (0, 0, lean), line=0)
    x, z = lily
    p.drum((x, .03, z), [(.3, 0), (.3, .05)], 7, 'teal', line=.03)
    for i in range(6):
        p.fold((0, 0, 0), (-.08, .13, -.02), (0, .24, -.1), (.08, .13, -.02), 'ivory', (x, .12, z), (62, i*60, 0), both=True)
    p.box((x, .16, z), (.09, .09, .09), 'gold', line=0)
    return p


# ---- Arena 3, Chapel of Doors: a wizards' library

def book():
    """A spell book lying on a block, with its lower edge toward -Z. The block is deeper than it is wide."""
    p = Prop()
    p.box((0, -.1, 0), (1.04, .8, 1.04), 'iron', line=0)
    p.box((.02, .53, 0), (1.12, .3, 1.02), 'ivory', line=0)
    p.box((0, .36, 0), (1.3, .08, 1.14), 'teal', line=0)
    p.box((0, .72, 0), (1.3, .1, 1.14), 'teal', line=.05)
    p.box((-.52, .73, 0), (.2, .1, 1.15), 'violet', line=0)
    for i in range(5):                          # The star is stretched, because the arena squeezes the block.
        a = i*72; q = lambda r, d, z: (r*1.5*math.sin(math.radians(a+d)), r*math.cos(math.radians(a+d)), z)
        p.fold((0, 0, -.06), q(.13, -36, 0), q(.34, 0, 0), q(.13, 36, 0), 'gold', (.1, .79, 0), (90, 0, 0))
    return p


def moon():
    p = cloth('violet', 'gold')
    for f in arc(.27, .15, 60, 300, 6): p.plate([(x+.03, y-.56) for x, y in f], .07, 'ivory', line=0)
    return p


def moonflowers(stems):
    p = Prop()
    for x, z, h, s, lean in stems:
        p.box((x, h/2, z), (.06, h, .06), 'violet', (0, 0, lean), line=.025)
        top = turn((0, h/2, 0), 0, 0, lean); at = (x+top[0], h/2+top[1], z-.04)
        for i in range(5):
            p.fold((0, 0, 0), (-s*.3, s*.5, .02), (0, s, -s*.25), (s*.3, s*.5, .02), 'ice', at, (50, 0, i*72+lean), both=True)
        p.drum(at, [(s*.3, -.03), (0, s*.42)], 5, 'gold', (-40, 0, -lean), line=.02)
    for i in range(7):
        a = i*360/7+10; c, s_ = math.cos(math.radians(a)), math.sin(math.radians(a))
        p.fold((0, 0, 0), (-.12, .22, 0), (0, .52, -.1), (.12, .22, 0), 'violet' if i % 2 else 'teal', (c*.08, .02, s_*.08), (58, 90-a, 0), both=True)
    return p


def owl():
    """An owl's head on the rim, looking up. Its beak faces +Z, toward the middle."""
    p = Prop()
    p.box((0, .1, -.03), (.44, .2, .26), 'oak')
    p.solid([[(-.25, .1, -.2), (.25, .1, -.2), (.25, .1, .2), (-.25, .1, .2)], [(-.25, .42, -.2), (.25, .42, -.2), (.25, .42, -.06), (-.25, .42, -.06)],
             [(-.25, .42, -.06), (.25, .42, -.06), (.25, .16, .2), (-.25, .16, .2)], [(-.25, .1, .2), (.25, .1, .2), (.25, .16, .2), (-.25, .16, .2)],
             [(-.25, .1, -.2), (.25, .1, -.2), (.25, .42, -.2), (-.25, .42, -.2)],
             *([(s*.25, .1, -.2), (s*.25, .42, -.2), (s*.25, .42, -.06), (s*.25, .16, .2), (s*.25, .1, .2)] for s in (-1, 1))], 'gold')
    for s in (-1, 1):
        p.drum((s*.12, .3, .07), [(.115, 0), (.115, .03)], 6, 'ivory', (45, 0, 0), line=.02)
        p.box((s*.11, .33, .095), (.08, .03, .08), 'line', (45, 0, 0), line=0)
        p.drum((s*.2, .4, -.13), [(.07, 0), (0, .16)], 4, 'oak', (0, 0, -s*20), line=.02)
    p.drum((0, .22, .15), [(.06, 0), (0, .17)], 4, 'ember', (80, 0, 0), line=.02)
    return p


# ---- Arena 4, Bramble Ruin: a druids' wood

def stump():
    p = Prop()
    p.drum((0, 0, 0), [(.46, -.37), (.38, -.1), (.38, .26)], 8, 'oak')
    for r, y, ink in ((.31, .3, 'ivory'), (.22, .305, 'oak'), (.15, .31, 'ivory')): p.flat((0, y, 0), r, 8, ink)
    p.box((.2, .36, -.16), (.09, .16, .09), 'ivory', line=0)
    p.drum((.2, .42, -.16), [(.2, 0), (.13, .12), (0, .17)], 6, 'ember', line=.03)
    for a in (100, 150, 205): p.fold((0, 0, 0), (-.09, .12, -.02), (0, .3, 0), (.09, .12, -.02), 'leaf', (-.16, .34, .04), (80, a+70, 0))
    return p.fit(.93, .75, .72)


def ivy():
    p = Prop()
    for x, h, turned in ((-.27, .8, 1), (0, 1.1, -1), (.27, .7, 1)):
        p.box((x, -h/2, 0), (.04, h, .04), 'oak', line=0)
        for i in range(int(h/.2)):
            s = turned*(1 if i % 2 else -1)
            p.fold((0, .1, 0), (-.13, .02, .03), (0, -.16, -.03), (.13, .02, .03), 'leaf', (x+s*.07, -.12-i*.2, -.04), (0, 0, s*28))
        p.drum((x, -h-.04, -.03), [(0, -.09), (.08, 0), (0, .09)], 4, 'ember', line=.02)
    return p


def thistles(stems):
    p = Prop()
    for x, z, h, s, lean in stems:
        p.box((x, h/2, z), (.06, h, .06), 'leaf', (0, 0, lean), line=.025)
        top = turn((0, h/2, 0), 0, 0, lean); at = (x+top[0], h/2+top[1], z)
        p.drum(at, [(s*.3, -s*.35), (s*.5, 0), (s*.34, s*.3)], 6, 'leaf', (0, 0, lean), line=.03)
        for i in range(7):
            p.fold((0, 0, 0), (-s*.2, s*.6, 0), (0, s*1.1, -s*.1), (s*.2, s*.6, 0), 'violet', (at[0], at[1]+s*.2, at[2]), (38 if i else 0, i*60, lean), both=True)
    for i in range(8):
        a = i*45+10; c, s_ = math.cos(math.radians(a)), math.sin(math.radians(a))
        p.fold((0, 0, 0), (-.09, .2, 0), (0, .56, -.08), (.09, .2, 0), 'leaf', (c*.06, .02, s_*.06), (62, 90-a, 0), both=True)
    return p


def frog():
    """A frog on the rim, looking up. Its mouth faces +Z, toward the middle."""
    p = Prop()
    p.box((0, .14, -.04), (.5, .24, .36), 'leaf')
    p.box((0, .15, .17), (.4, .05, .06), 'line', line=0)
    p.box((0, .08, .16), (.38, .09, .08), 'ivory', line=0)
    for s in (-1, 1):
        p.box((s*.15, .31, .02), (.17, .17, .17), 'leaf', line=.03)
        p.box((s*.15, .37, .07), (.12, .12, .1), 'ivory', (-45, 0, 0), line=0)
        p.box((s*.15, .4, .1), (.06, .08, .07), 'line', (-45, 0, 0), line=0)
        p.box((s*.29, .07, .06), (.12, .14, .26), 'leaf', (0, s*20, 0), line=.03)
    return p


# ---- Arena 5, Cinder Forge

def anvil():
    """Stands side-on to the camera, its horn toward +X, so it is longer than the block it replaces."""
    p = Prop()
    p.box((0, -.2, .02), (.5, .44, .46), 'oak', line=0)
    p.box((0, .07, 0), (.46, .12, .36), 'iron', line=.03)
    p.box((0, .17, 0), (.26, .12, .24), 'iron', line=0)
    p.box((-.08, .31, 0), (.56, .18, .36), 'iron', line=.03)
    p.drum((.18, .33, 0), [(.19, 0), (0, .36)], 4, 'iron', (0, 0, -90), line=.03)
    p.box((-.1, .42, .01), (.4, .06, .12), 'ember', (0, 14, 0), line=0)
    p.box((.02, .43, -.02), (.16, .06, .08), 'gold', (0, 14, 0), line=0)
    return p.fit(.46, .85, .72)


def hammer():
    p = cloth('ember', 'iron')
    p.box((0, -.64, 0), (.08, .46, .07), 'ivory', line=0)
    p.box((0, -.4, 0), (.4, .18, .08), 'iron', line=0)
    return p


# ---- Arena 6, Icebound Fjord: a longship's shields

def roundshield():
    p = Prop(); tilt = (-12, 0, 0)
    p.box((0, -.08, .02), (.76, .38, .62), 'oak', line=0)
    p.drum((0, .14, 0), [(.45, 0), (.45, .08)], 8, 'iron', tilt, line=.03)
    p.flat((0, .235, 0), .39, 8, None, tilt, ('teal', 'ivory'))
    p.drum((0, .22, 0), [(.14, 0), (.07, .12)], 6, 'gold', tilt, line=.03)
    return p.fit(.93, .54, .72)


def snowflake():
    p = cloth('ice', 'iron')
    for a in (0, 60, 120): p.box((0, -.58, 0), (.07, .52, .07), 'teal', (0, 0, a), line=0)
    p.plate([(0, -.46), (.1, -.58), (0, -.7), (-.1, -.58)], .09, 'teal', line=0)
    return p


# ---- Arena 7, Jackal Vault: a desert tomb

def scarab():
    p = Prop(); lie = (98, 0, 0); at = (0, .14, 0)
    p.box((0, -.08, 0), (.84, .38, .7), 'gold', line=0)
    for y, w in ((-.2, .84), (0, .9), (.2, .76)): p.plate([(-w/2, y-.035), (w/2, y-.035), (w/2, y+.035), (-w/2, y+.035)], .08, 'line', at, lie, line=0)
    p.plate([(-.2, -.4), (.2, -.4), (.35, -.16), (.35, .12), (.2, .34), (-.2, .34), (-.35, .12), (-.35, -.16)], .14, 'line', at, lie, line=0)
    for s in (-1, 1): p.plate([(s*.02, -.36), (s*.17, -.34), (s*.3, -.14), (s*.29, .06), (s*.02, .06)], .22, 'teal', at, lie, line=0)
    p.plate([(-.28, .1), (.28, .1), (.16, .25), (-.16, .25)], .22, 'gold', at, lie, line=0)
    p.plate([(-.11, .28), (.11, .28), (.06, .37), (-.06, .37)], .2, 'gold', at, lie, line=0)
    return p.fit(.93, .54, .72)


def ankh():
    p = cloth('teal', 'gold')
    ring = lambda k: [(k*.15*math.cos(i*math.pi/3), -.4+k*.17*math.sin(i*math.pi/3)) for i in range(6)]
    p.plate(ring(1), .065, 'gold', line=0)
    p.plate(ring(.5), .08, 'teal', line=0)
    p.box((0, -.71, 0), (.08, .32, .07), 'gold', line=0)
    p.box((0, -.61, 0), (.36, .08, .07), 'gold', line=0)
    return p


# ---- Arena 8, Lantern Grove: a blossom festival

def lantern():
    """Its sides slope in, because the camera looks down on it."""
    p = Prop()
    p.drum((0, 0, 0), [(.32, -.37), (.32, -.26)], 6, 'oak', line=0)
    p.drum((0, 0, 0), [(.32, -.26), (.44, -.12), (.4, .06), (.17, .34)], 6, 'gold')
    p.drum((0, 0, 0), [(.355, .125), (.275, .225)], 6, 'ember', line=0)
    p.drum((0, 0, 0), [(.18, .33), (.18, .39), (0, .5)], 6, 'oak', line=.025)
    return p.fit(.93, .75, .72)


def lanterns():
    """Three paper lanterns on cords, in place of a banner."""
    p = Prop()
    for x, h, ink in ((-.28, .5, 'ivory'), (0, .82, 'ember'), (.28, .42, 'violet')):
        p.box((x, -h/2, 0), (.03, h, .03), 'gold', line=0)
        p.drum((x, -h, 0), [(.07, -.3), (.13, -.21), (.13, -.09), (.07, 0)], 5, ink, line=.025)
        p.box((x, -h-.36, 0), (.04, .12, .04), 'gold', line=0)
    return p


def irises(stems):
    p = Prop()
    for i in range(8):
        a = i*45+20; c, s_ = math.cos(math.radians(a)), math.sin(math.radians(a))
        p.fold((0, 0, 0), (-.07, .36, 0), (0, .8 if i % 2 else .62, -.1), (.07, .36, 0), 'leaf', (c*.08, 0, s_*.08), (34, 90-a, 0), both=True)
    for x, z, h, s, lean in stems:
        p.box((x, h/2, z), (.06, h, .06), 'leaf', (0, 0, lean), line=.025)
        top = turn((0, h/2, 0), 0, 0, lean); at = (x+top[0], h/2+top[1], z-.04)
        for i in range(3):
            p.fold((0, 0, 0), (-s*.42, s*.55, .02), (0, s*1.05, s*.12), (s*.42, s*.55, .02), 'violet', at, (76, i*120+180, 0), both=True)
            p.fold((0, 0, 0), (-s*.16, s*.3, 0), (0, s*.55, 0), (s*.16, s*.3, 0), 'gold', (at[0], at[1]+.03, at[2]), (68, i*120+180, 0), both=True)
            p.fold((0, 0, 0), (-s*.26, s*.45, 0), (0, s*.85, s*.1), (s*.26, s*.45, 0), 'ivory', at, (24, i*120, 0), both=True)
    return p


# ---- Arena 9, The Stopped Clock: clockwork

def cog():
    p = Prop(); tilt = (-10, 0, 0)
    p.box((0, -.1, .02), (.7, .34, .58), 'iron', line=0)
    for i in range(4): p.box((0, .13, 0), (.92, .1, .15), 'gold', (-10, i*45, 0) if i == 0 else (0, i*45, 0), line=.03)
    p.drum((0, .08, 0), [(.34, 0), (.34, .13)], 8, 'gold', line=0)
    p.flat((0, .22, 0), .2, 8, 'line')
    p.drum((0, .2, 0), [(.12, 0), (.12, .06)], 6, 'ember', line=0)
    return p.fit(.93, .54, .72)


def hourglass():
    p = cloth('gold', 'iron')
    for s in (-1, 1):
        p.plate([(-.17, -.56+s*.24), (.17, -.56+s*.24), (0, -.56)], .065, 'iron', line=0)
        p.box((0, -.56+s*.25, 0), (.42, .06, .07), 'iron', line=0)
    p.plate([(-.09, -.76), (.09, -.76), (0, -.63)], .08, 'ivory', line=0)
    return p


# ---- Arena 10, Thunder Keep

def crown():
    p = Prop()
    p.box((0, -.16, 0), (.42, .52, .56), 'iron', line=0)
    p.box((0, .16, 0), (.54, .13, .66), 'teal')
    p.drum((0, .22, 0), [(.25, 0), (.27, .14)], 8, 'gold', line=.03)
    p.flat((0, .37, 0), .22, 8, 'line')
    for i in range(8):
        a, b = (2*math.pi*(i+k)/8+math.pi/8 for k in (0, 1)); m = (a+b)/2
        f = [[.27*math.cos(a), .35, .27*math.sin(a)], [.27*math.cos(b), .35, .27*math.sin(b)], [.32*math.cos(m), .6, .32*math.sin(m)]]
        p.faces += [(f, 'gold'), (f[::-1], 'gold')]
    p.drum((0, .37, 0), [(.1, 0), (0, .16)], 4, 'violet', line=.02)
    return p.fit(.5, .85, .72)


def bolt():
    p = cloth('iron', 'ice')
    p.plate([(-.04, -.26), (.17, -.26), (.05, -.56), (-.17, -.56)], .07, 'gold', line=0)
    p.plate([(-.06, -.5), (.18, -.5), (-.12, -.9)], .07, 'gold', line=0)
    return p


# ---- The breakable walls: 4.5 m long, 0.9 m deep and 1.3 m high, in five parts

LEFT = [1.3, .9, .5]  # How high a part still stands: whole, chipped or low.
# Whole, after one hit and after two. A wall is made of long and short sections.
BROKEN = dict(wall=[[0, 0, 0, 0, 0], [0, 1, 0, 0, 1], [1, 2, 0, 2, 1]], short=[[0, 0, 0], [0, 1, 0], [1, 2, 0]])


def wall(part, ink, stage, size='wall'):
    p = Prop()
    parts = BROKEN[size][stage]
    for i, state in enumerate(parts):
        x, h = (i-(len(parts)-1)/2)*.9, LEFT[state]
        part(p, i, x, h, state)
        if state:                               # A jagged top
            for dx, dz, r, up in ((-.24, -.14, .19, .24), (.2, .12, .22, .16), (.02, -.26, .14, .13)):
                p.drum((x+dx, h-.06, dz), [(r, 0), (0, up+.06)], 4, ink, (0, i*37, 0), line=.03)
        elif stage:                             # Cracks down both sides and over the top
            for s in (-1, 1):
                for y, lean in ((1.08, 32), (.8, -38), (.54, 30)): p.box((x+.06*s, y, s*.47), (.07, .36, .05), 'line', (0, 0, lean*s), line=0)
            for z, lean in ((-.24, 34), (.02, -36), (.26, 30)): p.box((x, 1.325, z), (.07, .05, .32), 'line', (0, lean, 0), line=0)
    return p


def tilt(p, i, x, h, state):
    """Sunstone: the barrier between two jousting knights."""
    p.box((x, .09, 0), (.9, .18, .84), 'oak', line=.03 if i % 2 else .035)
    p.box((x, .18+(h-.32)/2, 0), (.86, h-.32, .6), 'ivory' if i % 2 else 'teal')
    if state: return
    p.box((x, 1.22, 0), (.92, .16, .76), 'oak')
    p.box((x, 1.305, 0), (.5, .03, .3), 'gold', (0, 45, 0), line=0)


def palisade(p, i, x, h, state):
    """Moat: harbour piles tied with rope."""
    for k, (dx, dz) in enumerate(((-.225, -.17), (.225, .17), (-.225, .24), (.225, -.24))):
        top = h-.1-.07*((i+k) % 3)
        p.drum((x+dx, 0, dz), [(.225, 0), (.225, top), (.1, top+.1)], 6, 'oak', line=.03)
    if state < 2: p.box((x, .62, 0), (.9, .13, .93), 'gold', line=0)


def bookcase(p, i, x, h, state):
    """Portal: shelves of spell books."""
    p.box((x, .08, 0), (.9, .16, .86), 'oak')
    for k in range(3):
        tall = h-.26-.09*((i*2+k) % 3)
        ink = ('teal', 'ember', 'violet', 'gold')[(i*3+k) % 4]
        p.box((x-.29+k*.29, .16+tall/2, 0), (.26, tall, .74), ink, line=.025)
        p.box((x-.29+k*.29, .17+tall, 0), (.16, .05, .66), 'ivory', line=0)
    if not state and abs(x) > .8 and i % 2 == 0: p.box((x+math.copysign(.42, x), .65, 0), (.1, 1.3, .86), 'oak', line=.03)


def hedge(p, i, x, h, state):
    """Bramble: a clipped hedge."""
    p.box((x, .1, 0), (.6, .2, .4), 'oak', line=0)
    p.box((x, .14+(h-.22)/2, 0), (.9, h-.22, .78), 'leaf')
    for k in range(5):
        dx, dz = ((-.25, -.2), (.2, -.26), (.02, .02), (-.22, .24), (.27, .2))[k]
        p.fold((0, -.16, 0), (-.13, 0, .02), (0, .2, -.07), (.13, 0, .02), 'leaf', (x+dx, h-.02, dz), (62, k*73+i*40, 0))
    for s in (-1, 1):
        for dx, y in ((-.2, .36), (.22, .62), (-.1, .9)):
            if y < h-.15: p.drum((x+dx+.05*i % .1, y, s*.4), [(0, -.07), (.07, 0), (0, .07)], 4, 'ember', line=.02)
    if not state: p.drum((x+.1, 1.12, -.12), [(.09, 0), (0, .13)], 4, 'ember', line=.02)


def barricade(p, i, x, h, state):
    """Forge: iron blocks with the heat still in them."""
    p.box((x, (h-.14)/2, 0), (.86, h-.14, .84), 'iron')
    p.box((x, h*.42, 0), (.62, .1, .9), 'ember', line=0)
    if state: return
    p.box((x, h*.7, 0), (.62, .1, .9), 'ember', line=0)
    p.box((x, 1.2, 0), (.62, .16, .44), 'ember' if i % 2 else 'gold', line=.03)


def iceblocks(p, i, x, h, state):
    """Fjord: blocks of cut ice."""
    low = .56 if i % 2 else .7
    p.box((x, min(low, h)/2, 0), (.88, min(low, h), .84), 'teal' if i % 2 else 'ice')
    if h > low: p.box((x, (low+h-.1)/2, .02), (.82, h-.1-low, .76), 'ice' if i % 2 else 'teal')
    if not state: p.box((x, 1.25, 0), (.9, .1, .86), 'ivory', line=.03)


def tomb(p, i, x, h, state):
    """Jackal: painted tomb stones."""
    p.box((x, h/2-.05, 0), (.88, h-.1, .8), 'gold')
    p.box((x, .3, 0), (.9, .14, .86), 'teal', line=0)
    if state: return
    p.box((x, 1.24, 0), (.92, .12, .9), 'teal' if i % 2 == 0 else 'ivory', line=.03)
    for s in (-1, 1): p.plate([(0, .93), (.16, .72), (0, .51), (-.16, .72)], .04, 'line', (x, 0, s*.41), line=0)
    p.box((x, 1.305, 0), (.34, .03, .34), 'gold', (0, 45, 0), line=0)


def bamboo(p, i, x, h, state):
    """Grove: a bamboo screen."""
    for k in range(3):
        for row, dz in enumerate((-.24, .24)):
            top = h-.08*((i+k+row) % 3)
            p.drum((x-.3+k*.3, 0, dz), [(.14, 0), (.14, top)], 6, 'leaf' if (i+k+row) % 2 else 'gold', line=.025)
    for y in (.3, .95):
        if y < h-.1: p.box((x, y, 0), (.92, .12, .82), 'oak', line=0)


def gearworks(p, i, x, h, state):
    """Brass: a rack of clockwork."""
    p.box((x, h/2-.08, 0), (.88, h-.16, .74), 'iron')
    turned = i*20
    if state == 2: return
    for s in (-1, 1):
        y = min(.62, h-.38)
        for k in range(3): p.box((x, y, s*.4), (.66, .15, .07), 'gold', (0, 0, turned+k*60), line=0)
        p.drum((x, y, s*.36), [(.23, 0), (.23, .1)], 8, 'gold', (s*90, 0, 0), line=0)
        p.drum((x, y, s*.42), [(.09, 0), (.09, .07)], 6, 'ember', (s*90, 0, 0), line=0)
    if state: return
    for k in range(3): p.box((x, 1.19, 0), (.8, .1, .16), 'gold', (0, turned+k*60, 0), line=.025)
    p.drum((x, 1.14, 0), [(.27, 0), (.27, .15)], 8, 'gold', line=0)
    p.flat((x, 1.295, 0), .14, 8, 'line')


def rampart(p, i, x, h, state):
    """Tempest: a castle wall that has caught the storm."""
    p.box((x, h/2-.1, 0), (.88, h-.2, .8), 'iron')
    if state: return
    p.box((x, 1.14, 0), (.92, .12, .88), 'teal', line=.03)
    for s in (-1, 1):
        p.plate([(-.03, .98), (.14, .98), (.05, .7), (-.12, .7)], .05, 'gold', (x, 0, s*.41), line=0)
        p.plate([(-.04, .76), (.15, .76), (-.1, .34)], .05, 'gold', (x, 0, s*.41), line=0)
    if i % 2 == 0: p.box((x, 1.25, 0), (.6, .12, .8), 'iron', line=.03)
    else: p.drum((x, 1.18, 0), [(.17, 0), (.2, .06), (0, .24)], 5, 'violet', line=.03)


WALLS = {1: (tilt, 'oak'), 2: (palisade, 'oak'), 3: (bookcase, 'oak'), 4: (hedge, 'leaf'), 5: (barricade, 'ember'),
         6: (iceblocks, 'ice'), 7: (tomb, 'gold'), 8: (bamboo, 'gold'), 9: (gearworks, 'iron'), 10: (rampart, 'teal')}

# ---- Spike traps: a grate that lies flat in the floor, and the spikes that shoot up through its openings

TRAP = 1.2           # Half its width, in metres. The same as SpikeTrap.Size in the game.
SPIKES = .9          # How long they are. The same as SpikeTrap.Length.
OPENINGS = [(i-1.5)*.5 for i in range(4)]  # The middles of the four openings each way.


def lay(p, x0, z0, x1, z1, y, ink): p.faces.append(([[x0, y, z0], [x0, y, z1], [x1, y, z1], [x1, y, z0]], ink))


def grate(style):
    """Fighters walk over it, so nothing on it is higher than a floor tile. The points of the spikes show in its openings."""
    p = Prop(); t, inner = TRAP, 1.0
    lay(p, -t-.05, -t-.05, t+.05, t+.05, .012, 'line')
    for s in (-1, 1):
        lay(p, -t, min(s*t, s*inner), t, max(s*t, s*inner), .026, style['frame'])
        lay(p, min(s*t, s*inner), -inner, max(s*t, s*inner), inner, .026, style['frame'])
    for k in (-.5, 0, .5):
        lay(p, -inner, k-.055, inner, k+.055, .022, style['bars'])
        lay(p, k-.055, -inner, k+.055, inner, .022, style['bars'])
    for x in OPENINGS:
        for z in OPENINGS: p.flat((x, .017, z), .1, 4, style['tip'])
    for x in (-1, 1):
        for z in (-1, 1):
            p.flat((x*1.1, .031, z*1.1), .115, 4, 'line')
            p.flat((x*1.1, .035, z*1.1), .08, 4, style['stud'])
    if 'thorns' in style:                       # A creeper that has grown over the frame.
        for i in range(16):
            along, side = -t+.15+(i % 4)*.6+(i//4 % 2)*.1, 1.1 if i//4 < 2 else -1.1
            x, z, turned = (along, side, 0) if i//4 % 2 else (side, along, 90)
            for lean in (-1, 1):
                q = lambda dx, dz: [m+n for m, n in zip(turn((dx, 0, dz), 0, turned+lean*50, 0), (x, .04, z))]
                p.faces.append(([q(0, 0), q(-.07, .12), q(0, .3), q(.07, .12)], style['thorns']))
    return p


def spikes(style):
    p = Prop()
    for x in OPENINGS:
        for z in OPENINGS:
            p.drum((x, 0, z), [(.13, 0), (.105, .35)], 4, style['spike'], line=.03)
            p.drum((x, .35, z), [(.105, 0), (0, SPIKES-.35)], 4, style['tip'], line=.03)
    return p


TRAPS = {1: dict(frame='oak', bars='iron', stud='gold', spike='iron', tip='ivory'),
         4: dict(frame='iron', bars='oak', stud='iron', spike='iron', tip='ivory', thorns='leaf'),
         9: dict(frame='gold', bars='iron', stud='ember', spike='gold', tip='ivory')}


# ---- The gates: a tower on each side of a drawbridge, and the road that leads to it

GATE = 3.0          # How wide the opening is, in metres, and how long the bridge.
BRIDGE = 2.6


def road_stones(p, ink, joint):
    for i in range(7):
        z = -.72-i*1.44
        for k, w in enumerate((1.9, 1.36) if i % 2 else (1.36, 1.9)):
            p.box((-.95+k*1.63+(.27 if i % 2 else 0), -.13, z), (w-.04, .26-.03*((i+k) % 3), 1.38), ink, line=.03)
    p.box((0, -.34, -5), (3.3, .2, 10), joint, line=0)


def road_planks(p, ink, joint):
    for i in range(14):
        p.box((.05*((i*5) % 3-1), -.09, -.36-i*.72), (3.4, .18, .64), ink if i % 4 else joint, line=.03)
    for s in (-1, 1):
        p.box((s*1.25, -.3, -5), (.22, .24, 10), joint, line=0)
        for i in range(4): p.drum((s*1.72, -4, -.5-i*2.9), [(.16, 0), (.16, 4.5), (0, 4.62)], 6, joint, line=.03)


def road(style):
    """From the end of the lowered bridge at 0, away from the arena along -Z. Its top is level with the floor."""
    p = Prop()
    (road_planks if style['road'] == 'planks' else road_stones)(p, style['deck'] if style['road'] == 'planks' else style['stone'], style['frame'])
    return p


def bridge(style):
    """Lies flat with its hinge at 0, and reaches out along -Z. Raised, its underside faces the camera, so that is painted too."""
    p = Prop(); n = 5; deep = BRIDGE/n
    for i in range(n): p.box((0, -.08, -(i+.5)*deep), (GATE-.12, .15, deep-.05), style['deck'], line=.025)
    for s in (-1, 1):
        p.box((s*(GATE/2-.3), -.08, -BRIDGE/2), (.16, .21, BRIDGE-.1), style['frame'], line=0)
        p.box((s*(GATE/2-.3), .03, -BRIDGE+.2), (.24, .1, .24), style['trim'], line=.02)
    lie = (90, 0, 0); at = (0, -.17, -BRIDGE/2)     # The emblem on the underside.
    p.plate([(0, .62), (.5, 0), (0, -.62), (-.5, 0)], .06, style['trim'], at, lie, line=.03)
    p.plate([(0, .34), (.27, 0), (0, -.34), (-.27, 0)], .1, style['roof'], at, lie, line=0)
    return p


def tower(style):
    """One side of the gate, 1.1 m wide. The bridge's chain runs from the ring on its front."""
    p = Prop(); w, d, h = 1.1, 1.9, 2.75
    p.box((0, h/2-.35, 0), (w, h+.7, d), style['stone'])
    for y in (.45, 1.55): p.box((0, y, 0), (w+.07, .14, d+.07), style['frame'], line=0)
    p.box((0, h-.05, 0), (w+.22, .22, d+.22), style['trim'], line=.03)
    p.solid([[(-.58, h+.06, -.98), (.58, h+.06, -.98), (.58, h+.06, .98), (-.58, h+.06, .98)],
             *([(s*.58, h+.06, -.98), (s*.58, h+.06, .98), (0, h+.95, .4), (0, h+.95, -.4)] for s in (-1, 1)),
             *([(-.58, h+.06, s*.98), (.58, h+.06, s*.98), (0, h+.95, s*.4)] for s in (-1, 1))], style['roof'])
    p.box((0, h+.96, 0), (.14, .12, .95), style['trim'], line=.025)
    p.plate([(0, .34), (.24, 0), (0, -.34), (-.24, 0)], .08, style['trim'], (0, 1.05, -d/2-.03), line=.025)
    p.box((0, 2.2, -d/2-.05), (.22, .22, .14), 'iron', line=.025)
    return p


ARCH = .74   # Half the width of a portal's opening, in metres.
SPRING = 1.75  # How high its posts are, where the arch starts.
LEAN = 24     # The camera looks down steeply, so the doorway leans back to show what is in it. The same as in ArenaProps.cs.


def portal(style):
    """A stone doorway on a low step. What is in it is veil(), which the game draws in the portal's own colour."""
    p = Prop()
    for s in (-1, 1):
        x = s*(ARCH+.2)
        for i, (w, ink) in enumerate(((.46, 'stone'), (.4, 'pale'), (.46, 'stone'), (.4, 'pale'))):
            p.box((x, .02+i*.43+.215, 0), (w, .43, .42 if i % 2 else .46), ink, line=.03)
        p.box((x, SPRING+.02, 0), (.58, .14, .56), style['trim'], line=.03)
    # Wedges around the arch, with an odd number so that the keystone sits in the middle.
    low, n = SPRING+.09, 9
    for i in range(n):
        a, b = (math.pi*(i+k)/n for k in (.02, .98))
        key = i == n//2
        r, q = ARCH-(.06 if key else 0), ARCH+(.56 if key else .4)
        ring = [(r*math.cos(a), r*math.sin(a)), (q*math.cos(a), q*math.sin(a)), (q*math.cos(b), q*math.sin(b)), (r*math.cos(b), r*math.sin(b))]
        p.plate(ring, .54 if key else .44, 'pale' if key or i % 2 else 'stone', (0, low, 0), line=.03)
    p.plate([(0, .2), (.13, 0), (0, -.2), (-.13, 0)], .08, style['trim'], (0, low+ARCH+.25, -.29), line=.025)
    p.faces = [([turn(q, LEAN) for q in f], ink) for f, ink in p.faces]
    p.box((0, .03, .12), (2.7, .1, 1.1), 'shade')
    for s in (-1, 1): p.box((s*(ARCH+.2), .14, .05), (.62, .24, .74), 'shade')
    return p


def veil():
    """What fills the doorway: its opening, a little larger so that the stones cover the edge. Both sides show. The game leans it."""
    p, r, low = Prop(), ARCH+.06, SPRING+.09
    p.leaf([(-r, .08), (r, .08), *((r*math.cos(i*math.pi/12), low+r*math.sin(i*math.pi/12)) for i in range(13))], 'ivory')
    return p


def step(style):
    """The ground under the opening, from the floor's edge at 0 to the hinge."""
    p = Prop()
    for i in range(2): p.box((0, -.14, -.36-i*.72), (GATE+.1, .3, .7), style['stone'], line=.02)
    return p


def chain():
    """One metre along -Z. The game stretches it between the tower and the bridge."""
    p = Prop()
    for i in range(6): p.box((0, 0, -(i+.5)/6), (.13, .045, .13) if i % 2 else (.045, .13, .13), 'iron', line=.018)
    return p


GATES = {1: dict(stone='oak', deck='ivory', frame='oak', trim='gold', roof='ember', road='stones'),
         2: dict(stone='oak', deck='oak', frame='iron', trim='ivory', roof='teal', road='planks'),
         3: dict(stone='iron', deck='violet', frame='iron', trim='gold', roof='violet', road='stones'),
         4: dict(stone='oak', deck='oak', frame='leaf', trim='ember', roof='leaf', road='planks'),
         5: dict(stone='iron', deck='iron', frame='ember', trim='gold', roof='ember', road='stones'),
         6: dict(stone='ice', deck='oak', frame='teal', trim='ivory', roof='teal', road='planks'),
         7: dict(stone='gold', deck='oak', frame='teal', trim='ivory', roof='teal', road='stones'),
         8: dict(stone='oak', deck='oak', frame='ember', trim='gold', roof='ember', road='planks'),
         9: dict(stone='iron', deck='gold', frame='iron', trim='ember', roof='gold', road='planks'),
         10: dict(stone='iron', deck='teal', frame='iron', trim='gold', roof='teal', road='stones')}

# ---- The castles: battlements, corner towers, a gatehouse and the buildings outside the walls
# A piece of wall has the arena at -Z, a building has the camera at -Z. Ground is at 0.

def ring(count, r, start=0):
    """Points around a circle, with the turn that makes a part there face outwards."""
    for k in range(count):
        a = 2*math.pi*(k+start)/count
        yield r*math.cos(a), r*math.sin(a), 90-math.degrees(a)


def slit(p, at, turned=0, size=1, ink='pale'):
    """An arrow slit in a wall that faces -Z before it is turned."""
    q = lambda x, y, z: [a+b for a, b in zip(turn((x, y, z), 0, turned, 0), at)]
    p.box(q(0, 0, 0), (.42*size, 1.02*size, .1), ink, (0, turned, 0), line=0)
    p.box(q(0, 0, -.03), (.14*size, .84*size, .1), 'line', (0, turned, 0), line=0)
    p.box(q(0, .1*size, -.03), (.32*size, .13*size, .1), 'line', (0, turned, 0), line=0)


def window(p, at, turned=0, w=.5, h=.9, glass='gold'):
    """A lit window with a pointed top."""
    q = lambda x, y, z: [a+b for a, b in zip(turn((x, y, z), 0, turned, 0), at)]
    arch = lambda w, h: [(-w/2, -h/2), (w/2, -h/2), (w/2, h*.2), (0, h/2), (-w/2, h*.2)]
    p.plate(arch(w+.2, h+.22), .1, 'pale', q(0, 0, 0), (0, turned, 0), line=0)
    p.plate(arch(w, h), .1, glass, q(0, 0, -.03), (0, turned, 0), line=0)
    p.box(q(0, -.06*h, -.05), (.06, h*.86, .08), 'line', (0, turned, 0), line=0)


def merlon_top(p, kind, x, y, z, w, d, turned=0, h=.62):
    """One tooth of a battlement, standing on y."""
    q = lambda a, b, c: [m+n for m, n in zip(turn((a, b, c), 0, turned, 0), (x, y, z))]
    rot = (0, turned, 0)
    if kind == 'swallow':                       # Two points with a notch between them
        p.plate([(-w/2, 0), (w/2, 0), (w/2, h*1.25), (0, h*.72), (-w/2, h*1.25)], d, 'stone', q(0, 0, 0), rot, line=.03)
        return
    if kind == 'step':
        p.box(q(0, h*.3, 0), (w*1.1, h*.6, d), 'stone', rot, line=.03)
        p.box(q(0, h*.86, 0), (w*.55, h*.56, d), 'cap', rot, line=.03)
        return
    p.box(q(0, h/2, 0), (w, h, d), 'stone', rot, line=.03)
    if kind == 'flat': p.box(q(0, h+.04, 0), (w+.1, .1, d+.1), 'cap', rot, line=.02)
    if kind == 'point':
        a, b = w/2+.04, d/2+.04
        p.solid([[(-a, 0, -b), (a, 0, -b), (a, 0, b), (-a, 0, b)], [(-a, 0, -b), (a, 0, -b), (0, .42, 0)], [(-a, 0, b), (a, 0, b), (0, .42, 0)],
                 [(-a, 0, -b), (-a, 0, b), (0, .42, 0)], [(a, 0, -b), (a, 0, b), (0, .42, 0)]], 'cap', q(0, h, 0), rot, line=.03)


def teeth(p, kind, w, d, y, thick=.34, size=.7, corbels=True, h=.62):
    """A battlement around a rectangle, on corbels."""
    p.box((0, y-.12, 0), (w+.5, .34, d+.5), 'stone', line=.03)
    for turned, long, deep in ((0, w, d), (90, d, w), (180, w, d), (270, d, w)):
        n = max(2, round((long+.5)/1.25))
        for k in range(n):
            x = (k/(n-1)-.5)*(long+.5-size)
            if turned % 180 and k in (0, n-1): continue     # The corners belong to the other two sides.
            at = turn((x, 0, -(deep+.5-thick)/2), 0, turned, 0)
            merlon_top(p, kind, at[0], y+.05, at[2], size, thick, turned, h)
        if corbels:
            for k in range(n+1):
                at = turn(((k/n-.5)*(long-.1), 0, -deep/2-.1), 0, turned, 0)
                p.box((at[0], y-.42, at[2]), (.2, .3, .26), 'pale', (0, turned, 0), line=0)


def round_teeth(p, kind, r, y, count=8, w=.55, thick=.3, h=.5):
    for x, z, turned in ring(count, r-thick/2, .5): merlon_top(p, kind, x, y, z, w, thick, turned, h)


def courses(p, w, d, y0, y1, seed=1):
    """A few stones that stand out of a square tower's sides."""
    k = seed
    for turned, long, deep in ((0, w, d), (90, d, w), (270, d, w)):
        y = y0+.35
        while y < y1-.3:
            k = (k*73+41) % 997
            x = ((k % 100)/100-.5)*(long-1.0)
            at = turn((x, y, -deep/2-.015), 0, turned, 0)
            p.box(at, (.62, .26, .06), 'shade' if k % 3 else 'pale', (0, turned, 0), line=0)
            y += .72


def gable(p, at, w, d, h, ink='roof', over=.3, line=LINE, turned=0):
    """A pitched roof over a w by d house, with its ridge along Z, standing on at."""
    a, b = w/2+over, d/2+over
    p.solid([[(-a, 0, -b), (a, 0, -b), (0, h, -b)], [(-a, 0, b), (a, 0, b), (0, h, b)], [(-a, 0, -b), (-a, 0, b), (0, h, b), (0, h, -b)],
             [(a, 0, -b), (a, 0, b), (0, h, b), (0, h, -b)], [(-a, 0, -b), (a, 0, -b), (a, 0, b), (-a, 0, b)]], ink, at, (0, turned, 0), line)
    slope = math.degrees(math.atan2(h, a)); long = math.hypot(h, a)
    q = lambda x, y, z: [m+n for m, n in zip(turn((x, y, z), 0, turned, 0), at)]
    for s in (-1, 1):                           # Rows of tiles
        for k in (.25, .5, .75):
            mid = (s*a*(1-k), h*k+.015, 0)
            f = [q(*[c+o for c, o in zip(mid, turn((x, 0, z), 0, 0, -s*slope))]) for x, z in ((-.05, -b), (.05, -b), (.05, b), (-.05, b))]
            n = cross(sub(f[1], f[0]), sub(f[2], f[0]))
            p.faces.append((f if n[1] > 0 else f[::-1], 'eave'))
    p.box(q(0, h+.02, 0), (.2, .16, 2*b+.1), 'cap', (0, turned, 0), line=.02)


def step_gable(p, z, w, y, h, thick=.35):
    """A stepped gable wall that stands a little higher than the roof behind it."""
    n = 4
    for k in range(n):
        ww = (w+.5)*(1-k/n)
        p.box((0, y+h*(k+.5)/n+.12*k/n, z), (ww, h/n+.06, thick), 'stone', line=.025)
        for s in (-1, 1): p.box((s*(ww/2-.2), y+h*(k+1)/n+.1, z), (.46, .1, thick+.1), 'cap', line=0)
    p.box((0, y+h+.25, z), (.5, .4, thick), 'stone', line=.025)


def rock(p, w, d, deep, ink='shade'):
    """What a building stands on: footings on land, a cliff over water or the abyss."""
    n = 8
    pts = lambda s, y: [(s*w/2*math.copysign(abs(math.cos(a))**.6, math.cos(a)), y, s*d/2*math.copysign(abs(math.sin(a))**.6, math.sin(a)))
                        for a in (2*math.pi*(k+.5)/n for k in range(n))]
    top, low = pts(1, 0), pts(1.16, -.6)
    p.solid([top, low]+[[top[k], top[(k+1) % n], low[(k+1) % n], low[k]] for k in range(n)], 'pale', line=.03)
    if deep > 1:
        mid, end = pts(.95, -deep*.55), pts(.35, -deep)
        p.solid([low, mid]+[[low[k], low[(k+1) % n], mid[(k+1) % n], mid[k]] for k in range(n)], ink, line=.03)
        p.solid([mid, end]+[[mid[k], mid[(k+1) % n], end[(k+1) % n], end[k]] for k in range(n)], ink, line=.03)


def cone(p, at, r, h, sides=10, ink='roof'):
    """A pointed tower roof with a finial."""
    p.drum(at, [(r, 0), (r*.62, h*.36), (0, h)], sides, ink, line=.035)
    p.drum((at[0], at[1]-.08, at[2]), [(r+.06, 0), (r+.06, .12)], sides, 'eave', line=0)
    p.drum((at[0], at[1]+h-.16, at[2]), [(0, 0), (.12, .14), (0, .34)], 6, 'gold', line=.02)


def curtain(c, open_=True):
    """2.4 m of the arena's wall top: battlements on the outside, corbels and an arrow slit on the inside. The wall itself is already there."""
    p = Prop(); y = c['wall']; kind = c['teeth']
    p.box((0, y+.11, .44), (2.4, .24, .4), 'stone', line=0)
    p.box((0, y+.225, .44), (2.4, .03, .46), 'cap', line=0)
    for x in (-.6, .6):
        if c.get('broken') and not open_ and x > 0:         # Fallen
            p.drum((x, y+.18, .44), [(.3, 0), (.16, .2), (0, .3)], 5, 'stone', (0, 30, 0), line=.03)
            continue
        merlon_top(p, kind, x, y+.22, .44, .72, .36)
    for k in range(4): p.box(((k-1.5)*.6, y-.27, -.66), (.2, .26, .2), 'pale', line=0)
    if c.get('drops'):                                      # Machicolations: a gallery on brackets, with holes to throw things down
        for s, z in ((1, .74),):
            p.box((0, y+.02, z), (2.4, .3, .34), 'stone', line=0)
            for k in range(4):
                p.box(((k-1.5)*.6, y-.3, z-.02), (.22, .44, .3), 'pale', line=.02)
                p.box(((k-1)*.6, y-.12, z+.14), (.34, .16, .08), 'line', line=0)
    if open_: slit(p, (0, y*.5, -.66))
    if open_:
        for x in (-.6, .6): slit(p, (x, y*.5, .66), 180, .9)  # The bottom walls show their outside, and use only this piece.
    if c.get('hoarding') and not open_:                     # A timber roof over the wall-walk
        for s in (-1, 1):
            for z in (-.5, .5): p.box((s*1.08, y+.75, z), (.16, 1.4, .16), 'oak', line=.025)
        for z in (-.5, .5): p.box((0, y+1.4, z), (2.4, .16, .18), 'oak', line=.02)
        p.box((0, y+.62, .56), (2.4, .7, .1), 'oak', line=.02)
        gable(p, (0, y+1.45, 0), 1.3, 2.36, .75, over=.0, turned=90)
        p.box((0, y+2.26, 0), (2.4, .1, .5), 'ivory', line=0)
    return p


def deck(p, y, r, sides):
    """The floor of a tower without a roof: planks and a trapdoor."""
    reach = r/math.sqrt(.5) if sides == 4 else r
    p.flat((0, y, 0), reach, sides, 'shade'); p.flat((0, y+.02, 0), reach*.86, sides, 'oak')
    for x in (-.55, 0, .55): p.box((x*r, y+.02, 0), (.05, .03, 1.2*r), 'line', line=0)
    p.box((.22*r, y+.05, -.2*r), (.62, .08, .62), 'pale', line=.02); p.box((.22*r, y+.08, -.2*r), (.44, .06, .44), 'iron', line=0)


def corner(c):
    """The tower at a corner of the walls."""
    p = Prop(); s = c['corner']; h = s['high']; kind = c['teeth']; foot = c['ground']
    if s['round']:
        r = s['r']; n = 10
        p.drum((0, 0, 0), [(r*1.16, foot), (r*1.12, .2), (r, .7), (r, h-.7)], n, 'stone')
        p.drum((0, 0, 0), [(r+.04, h*.45), (r+.04, h*.45+.14)], n, 'cap', line=0)
        p.drum((0, 0, 0), [(r, h-.75), (r+.38, h-.2), (r+.38, h+.12)], n, 'pale', line=.03)
        for x, z, turned in ring(12, r+.2, .5): p.box((x, h-.52, z), (.17, .34, .3), 'shade', (0, turned, 0), line=0)
        round_teeth(p, kind, r+.38, h+.1, 9)
        for x, z, turned in ring(4, r-.02, .25): slit(p, (x, h*.3+.35, z), turned, .85)
        if s['roof']: cone(p, (0, h+.12, 0), r-.02, s['roof'], n)
        else: deck(p, h+.13, r+.1, n)
    else:
        w = s['r']*2
        p.box((0, (h+foot)/2, 0), (w, h-foot, w), 'stone')
        p.box((0, (foot+.5)/2, 0), (w+.34, .5-foot, w+.34), 'shade', line=.03)
        p.box((0, h*.45, 0), (w+.08, .16, w+.08), 'cap', line=0)
        courses(p, w, w, .6, h-.6, s.get('seed', 3))
        teeth(p, kind, w, w, h, h=.5, size=.6)
        for t in range(4):
            at = turn((0, h*.3+.35, -w/2-.02), 0, t*90, 0); slit(p, at, t*90, .85)
        if s['roof']:
            a = w/2-.12; y = h+.1; e = s['roof']
            p.solid([[(-a, 0, -a), (a, 0, -a), (a, 0, a), (-a, 0, a)]]+[[turn((-a, 0, -a), 0, t, 0), turn((a, 0, -a), 0, t, 0), (0, e, 0)] for t in (0, 90, 180, 270)], 'roof', (0, y, 0))
            p.box((0, y+.04, 0), (2*a+.14, .12, 2*a+.14), 'eave', line=0)
            p.drum((0, y+e-.16, 0), [(0, 0), (.13, .14), (0, .36)], 6, 'gold', line=.02)
        else: deck(p, h+.06, w/2+.1, 4)
    if c.get('ivy'):
        for k in range(14):
            a = k*2.4; r = s['r']+.06
            p.fold((0, -.22, 0), (-.2, 0, .03), (0, .24, -.05), (.2, 0, .03), 'leaf', (r*math.cos(a), .5+(k*37 % 100)/100*(h-1.2), r*math.sin(a)), (0, 90-math.degrees(a)+180, k*50), both=True)
    return p


def gatehouse(c):
    """In the wall opposite the drawbridge, with its portcullis down. The floor ends at 0. Its front stands just over that, because the wall behind it stays."""
    p = Prop(); g = c['gate']; h = g['high']; kind = c['teeth']; foot = c['ground']
    p.box((0, h/2+.1, 1.25), (2.9, h+.2, 2.3), 'stone')
    p.plate([(-1.15, 0), (1.15, 0), (1.15, 1.7), (.75, 2.35), (0, 2.65), (-.75, 2.35), (-1.15, 1.7)], .14, 'line', (0, 0, -.02), line=0)
    for k in range(5): p.box((-.84+k*.42, 1.2 if k in (0, 4) else 1.32, -.12), (.11, 2.1 if k in (0, 4) else 2.36, .09), 'iron', line=0)
    for k in range(5): p.box((0, .42+k*.46, -.15), (2.2 if k < 3 else 1.9 if k == 3 else 1.3, .1, .07), 'iron', line=0)
    for k in range(5):
        for j in range(4): p.box((-.84+k*.42, .42+j*.46, -.19), (.13, .13, .05), 'gold' if g.get('studs') else 'pale', (0, 0, 45), line=0)
    for s in (-1, 1): p.box((s*1.24, .85, -.12), (.24, 1.75, .26), 'pale', line=.02)
    for x, y, lean in ((-1.02, 2.06, -32), (1.02, 2.06, 32), (-.42, 2.62, -66), (.42, 2.62, 66)): p.box((x, y, -.12), (.24, .86, .26), 'pale', (0, 0, lean), line=.02)
    p.box((0, h+.02, .7), (2.9, .3, 1.7), 'stone', line=.03)
    for x in (-.95, 0, .95): merlon_top(p, kind, x, h+.15, .02, .62, .3, h=.5)
    for x in (-1, -.5, 0, .5, 1): p.box((x, h-.28, -.02), (.2, .3, .28), 'pale', line=0)
    p.plate([(x*.62, y*.62) for x, y in SHIELD], .12, 'roof', (0, h-.02, -.2), line=.03)
    p.plate([(0, .2), (.15, 0), (0, -.2), (-.15, 0)], .16, 'gold', (0, h, -.22), line=0)
    for s in (-1, 1):
        x = s*2.2
        if g['round']:
            r = 1.05; q = [(r*1.12, foot), (r*1.1, .15), (r, .5), (r, h)]
            p.drum((x, 0, 1.0), q, 10, 'stone')
            p.drum((x, 0, 1.0), [(r, h-.05), (r+.24, h+.3), (r+.24, h+.55)], 10, 'pale', line=.03)
            for ex, ez, turned in ring(7, r+.08, .5): merlon_top(p, kind, x+ex, h+.53, 1.0+ez, .48, .26, turned, .42)
            if g['roof']: cone(p, (x, h+.55, 1.0), r*.92, g['roof'])
            slit(p, (x, h*.5, 1.0-r-.01), 0, .9)
        else:
            p.box((x, (h+.3+foot)/2, .78), (1.7, h+.3-foot, 2.0), 'stone')
            p.box((x, .2, .78), (1.86, .5, 2.12), 'shade', line=.02)
            p.box((x, h+.4, .78), (2.0, .34, 2.3), 'stone', line=.03)
            for dx in (-.68, 0, .68): merlon_top(p, kind, x+dx, h+.55, -.2, .44, .3, h=.42)
            for dz in (.55, 1.2):
                for e in (-1, 1): merlon_top(p, kind, x+e*.85, h+.55, dz, .44, .3, 90, .42)
            if g['roof']:
                a = .72; e = g['roof']
                p.solid([[(-a, 0, -a), (a, 0, -a), (a, 0, a), (-a, 0, a)]]+[[turn((-a, 0, -a), 0, t, 0), turn((a, 0, -a), 0, t, 0), (0, e, 0)] for t in (0, 90, 180, 270)], 'roof', (x, h+.58, .85))
            slit(p, (x, h*.5, -.24), 0, .9)
    return p


def flag(p, x, y, z, ink='roof', h=1.7):
    p.box((x, y+h/2, z), (.09, h, .09), 'iron', line=0)
    p.leaf([(.05, h), (1.15, h-.12), (.8, h-.36), (1.15, h-.62), (.05, h-.7)], ink, (x, y, z))


def keep(c):
    """Sunstone: the square keep, with a turret on each corner."""
    p = Prop(); w, h = 5.2, 6.6; foot = c['ground']
    p.box((0, (h+foot)/2, 0), (w, h-foot, w), 'stone')
    p.box((0, (foot+.7)/2, 0), (w+.5, .7-foot, w+.5), 'shade', line=.03)
    courses(p, w, w, .8, h-.6, 5)
    for y in (2.6, 4.8): p.box((0, y, 0), (w+.1, .16, w+.1), 'cap', line=0)
    teeth(p, c['teeth'], w-.6, w-.6, h+.1)
    for x in (-1, 1):
        for z in (-1, 1):
            q = (x*w/2, 0, z*w/2)
            p.drum(q, [(.8, foot), (.8, h+.7)], 8, 'stone')
            p.drum(q, [(.8, h+.5), (1.02, h+.85), (1.02, h+1.1)], 8, 'pale', line=.03)
            for ex, ez, turned in ring(6, .88, .5): merlon_top(p, c['teeth'], q[0]+ex, h+1.08, q[2]+ez, .42, .24, turned, .36)
    cone(p, (w/2, h+1.1, w/2), .8, 1.7, 8); cone(p, (-w/2, h+1.1, w/2), .8, 1.7, 8)
    for x in (-1.2, 1.2): window(p, (x, 5.6, -w/2-.03)); window(p, (x, 3.7, -w/2-.03), w=.4, h=.8)
    for y in (3.7, 5.6): window(p, (w/2+.03, y, 0), 270); window(p, (-w/2-.03, y, 0), 90)
    for k in range(5): p.box((0, .15+k*.3, -w/2-1.75+k*.35), (1.5, .3+k*.6, .36), 'pale', line=.02)
    p.plate([(-.5, 0), (.5, 0), (.5, .9), (0, 1.4), (-.5, .9)], .12, 'oak', (0, 1.55, -w/2-.06), line=.03)
    flag(p, 0, h, 0, h=3)
    return p


def hall(c):
    """Sunstone: the great hall, with stepped gables and an oriel window."""
    p = Prop(); w, d, h = 4.4, 8.2, 3.0; foot = c['ground']
    p.box((0, (h+foot)/2, 0), (w, h-foot, d), 'stone')
    p.box((0, .1, 0), (w+.3, .7, d+.3), 'shade', line=.02)
    gable(p, (0, h, 0), w, d-.4, 2.5, over=.25)
    for z in (-d/2, d/2): step_gable(p, z, w, h, 2.6)
    # The oriel hangs on the side that faces the arena.
    p.drum((-w/2, 0, -.9), [(0, .7), (.95, 1.35), (.95, 2.9)], 8, 'pale', line=.03)
    cone(p, (-w/2, 2.9, -.9), 1.02, 1.3, 8)
    for x, z, turned in ring(8, .89, .5):
        if x < -.2: window(p, (-w/2+x, 2.15, -.9+z), turned, .32, .85)
    for z in (-3, 1.1, 2.9): window(p, (-w/2-.03, 1.8, z), 90, .55, 1.3); window(p, (w/2+.03, 1.8, z), 270, .55, 1.3)
    for z in (-3.95, -2.1, .3, 2.0, 3.95): p.box((-w/2-.2, 1.1, z), (.45, 2.3, .4), 'pale', line=.02)
    window(p, (0, 3.7, -d/2-.2), 0, .7, 1.2); p.plate([(-.6, 0), (.6, 0), (.6, 1.2), (0, 1.75), (-.6, 1.2)], .1, 'oak', (0, 0, -d/2-.06), line=.03)
    for z in (-1.9, 1.9):                       # Chimneys
        p.box((1.1, h+2.2, z), (.6, 2.2, .6), 'pale', line=.03); p.box((1.1, h+3.35, z), (.76, .16, .76), 'cap', line=.02)
    return p


def watchtower(c):
    """Moat: a tall tower in stages, with a beacon on top."""
    p = Prop(); rock(p, 5.4, 5.4, -c['ground']+.6)
    p.drum((0, 0, 0), [(1.9, -.1), (1.62, .6), (1.5, 5.0)], 10, 'stone')
    for y in (1.9, 3.6): p.drum((0, 0, 0), [(1.63, y), (1.63, y+.16)], 10, 'cap', line=0)
    p.drum((0, 0, 0), [(1.5, 4.8), (2.15, 5.5), (2.15, 5.8)], 10, 'pale', line=.03)
    round_teeth(p, c['teeth'], 2.15, 5.78, 10)
    p.drum((0, 0, 0), [(1.2, 5.7), (1.2, 7.4)], 10, 'stone')
    for x, z, turned in ring(5, 1.18, .25): window(p, (x, 6.6, z), turned, .4, .85, 'ivory')
    p.drum((0, 0, 0), [(1.2, 7.2), (1.55, 7.55), (1.55, 7.7)], 10, 'pale', line=.03)
    for x, z, turned in ring(5, 1.2): p.box((x, 8.1, z), (.16, .9, .16), 'oak', (0, turned, 0), line=.02)
    p.drum((0, 7.7, 0), [(.5, 0), (.62, .35), (0, 1.0)], 6, 'gold', line=.03)
    cone(p, (0, 8.5, 0), 1.5, 1.7)
    for t in (0, 100, 200, 290):
        at = turn((0, 0, -1.58), 0, t, 0); slit(p, (at[0], 2.9, at[2]), t)
    return p


def lowtower(c):
    """Moat: a squat gun tower that keeps out of the way at the bottom of the screen."""
    p = Prop(); rock(p, 5.2, 5.2, -c['ground']+.6)
    p.drum((0, 0, 0), [(2.0, -.1), (1.75, .5), (1.7, 1.5)], 10, 'stone')
    p.drum((0, 0, 0), [(1.7, 1.35), (2.05, 1.8), (2.05, 2.05)], 10, 'pale', line=.03)
    round_teeth(p, c['teeth'], 2.05, 2.03, 10, h=.45)
    p.drum((0, 2.05, 0), [(.55, 0), (.45, .25)], 8, 'iron', line=.03)
    p.drum((0, 2.3, 0), [(.3, 0), (.42, .25), (0, .6)], 6, 'ember', line=.03)
    for t in (0, 60, 300): at = turn((0, 0, -1.75), 0, t, 0); slit(p, (at[0], .85, at[2]), t, .8)
    return p


def star(p, at, size, thick=.1, ink='gold', rot=(0, 0, 0), line=.03):
    for k in range(4):
        a = k*math.pi/2; u, v = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        f = lambda r, s: (u[0]*r+v[0]*s, u[1]*r+v[1]*s)
        p.plate([f(0, size*.2), f(0, -size*.2), f(size, 0)], thick, ink, at, rot, line)


def chapel(c):
    """Portal: a chapel on its own floating rock, with a rose window and a spire."""
    p = Prop(); w, d, h = 4.0, 5.6, 3.6
    rock(p, 7.6, 7.6, 3.8)
    p.box((0, h/2, 0), (w, h, d), 'stone')
    p.box((0, .25, 0), (w+.3, .5, d+.3), 'shade', line=.02)
    gable(p, (0, h, 0), w, d-.1, 3.0, over=.2)
    p.plate([(-w/2-.15, 0), (w/2+.15, 0), (0, 3.15)], .34, 'stone', (0, h, -d/2), line=.03)
    at = (0, h+.55, -d/2-.2)
    p.drum(at, [(1.05, -.05), (1.05, .06)], 12, 'pale', (90, 0, 0), line=.03)
    for k in range(8):
        a = k*math.pi/4; f = lambda r, t: (r*math.cos(a+t), r*math.sin(a+t))
        p.plate([(0, 0), f(.62, -.3), f(.88, 0), f(.62, .3)], .08, ('ice', 'violet')[k % 2], (at[0], at[1], at[2]-.07), line=0)
    p.drum((at[0], at[1], at[2]-.1), [(.2, -.05), (.2, .06)], 8, 'gold', (90, 0, 0), line=0)
    p.plate([(-.62, 0), (.62, 0), (.62, 1.3), (0, 2.0), (-.62, 1.3)], .16, 'pale', (0, .1, -d/2-.05), line=.02)
    p.plate([(-.44, 0), (.44, 0), (.44, 1.2), (0, 1.75), (-.44, 1.2)], .16, 'oak', (0, .1, -d/2-.09), line=0)
    for s in (-1, 1):
        for z in (-1.7, 0, 1.7): window(p, (s*(w/2+.03), 2.1, z), 90 if s < 0 else 270, .5, 1.7, 'violet' if z else 'ice')
        for z in (-2.7, -.85, .85, 2.7):
            p.box((s*(w/2+.3), 1.2, z), (.6, 2.5, .36), 'pale', line=.02)
            p.drum((s*(w/2+.42), 2.4, z), [(.24, 0), (0, .7)], 4, 'cap', line=.02)
    x, z = -w/2-.55, 1.7                        # The bell tower
    p.box((x, 2.9, z), (1.8, 5.8, 1.8), 'stone'); p.box((x, 4.2, z), (1.92, .16, 1.92), 'cap', line=0)
    for t in (0, 90, 270): q = turn((0, 0, -.93), 0, t, 0); window(p, (x+q[0], 5.0, z+q[2]), t, .5, 1.0, 'gold')
    p.box((x, 5.85, z), (2.1, .2, 2.1), 'pale', line=.03)
    p.drum((x, 5.95, z), [(1.35, 0), (.8, .9), (0, 3.4)], 4, 'roof')
    star(p, (x, 9.6, z), .5)
    return p


def turret(c):
    """Portal: a thin turret on a rock of its own."""
    p = Prop(); rock(p, 3.4, 3.4, 3.0)
    p.drum((0, 0, 0), [(1.1, -.1), (.85, .5), (.8, 5.0)], 8, 'stone')
    for y in (1.7, 3.3): p.drum((0, 0, 0), [(.92, y), (.92, y+.14)], 8, 'cap', line=0)
    p.drum((0, 0, 0), [(.8, 4.8), (1.3, 5.4), (1.3, 6.4)], 8, 'pale', line=.03)
    for x, z, turned in ring(4, 1.22, .75): window(p, (x, 5.95, z), turned, .4, .7, 'ice')
    cone(p, (0, 6.4, 0), 1.45, 2.6, 8)
    for t in (0, 120, 240): at = turn((0, 0, -.86), 0, t, 0); slit(p, (at[0], 2.6, at[2]), t, .8)
    return p


def ruin(c):
    """Bramble: a keep with a fallen corner, taken over by ivy."""
    p = Prop(); w = 6.0; t = .8; foot = c['ground']
    p.box((0, (foot+.25)/2, 0), (w+.7, .25-foot, w+.7), 'shade', line=.03)
    p.box((0, .3, 0), (w-t, .12, w-t), 'oak', line=0)
    # How high each piece of wall still stands, all the way around. The right front corner is the fallen one.
    n = 6; high = dict(back=[7.0, 6.6, 6.9, 5.8, 5.2, 4.4], left=[5.1, 5.7, 6.1, 6.6, 6.4, 7.0], front=[5.1, 4.3, 3.4, 2.3, 1.2, .7], right=[.7, 1.0, 1.7, 2.8, 3.5, 4.4])
    u = w/n
    for k in range(n):
        x = -w/2+(k+.5)*u
        for z, hs in ((w/2-t/2, high['back']), (-w/2+t/2, high['front'])): p.box((x, hs[k]/2, z), (u+.01, hs[k], t), 'stone', line=.03)
        if 0 < k < n-1:
            for a, hs in ((-w/2+t/2, high['left']), (w/2-t/2, high['right'])): p.box((a, hs[k]/2, x), (t, hs[k], u+.01), 'stone', line=.03)
    for k in (0, 2): merlon_top(p, 'flat', -w/2+(k+.5)*u, high['back'][k], w/2-t/2, .8, .5)
    for k in (1, 3): merlon_top(p, 'flat', -w/2+t/2, high['left'][k], -w/2+(k+.5)*u, .8, .5, 90)
    window(p, (-w/2+1.5*u, 2.7, -w/2-.03), 0, .55, 1.2, 'line'); slit(p, (-w/2+.5*u, 1.7, -w/2-.03))
    for x in (-1.6, .2): window(p, (x, 4.4, w/2-t-.03), 0, .55, 1.3, 'leaf')
    for z in (-1.2, 1.2): slit(p, (-w/2-.03, 2.6, z), 90)
    for x, z, s in ((2.9, -3.5, .75), (3.7, -2.4, .55), (2.0, -3.9, .5), (4.0, -3.6, .4), (1.1, -1.7, .6), (2.0, -1.0, .45), (3.8, -.9, .4)):
        p.box((x, s*.3, z), (s*1.3, s*.8, s), 'pale' if s < .5 else 'stone', (8, x*50, 10), line=.03)
    for k in range(34):
        a = (k*61 % 100)/100; b = (k*37 % 100)/100
        if k % 2: at, turned = (-w/2+a*w*.62, .5+b*(4.6-4.2*a), -w/2-.07), 0
        else: at, turned = (-w/2-.07, .5+b*4.6, -w/2+a*w), 90
        p.fold((0, -.3, 0), (-.26, 0, .03), (0, .3, -.07), (.26, 0, .03), 'leaf', at, (0, turned, k*47), both=True)
    p.drum((.4, .3, .5), [(.22, 0), (.16, 3.6)], 6, 'oak', line=.03)         # A tree inside
    for x, y, z, r in ((.4, 4.3, .5, 1.3), (1.2, 3.7, -.1, .85), (-.4, 3.8, 1.0, .8)): p.drum((x, y, z), [(0, -r*.7), (r, -r*.1), (r*.7, r*.5), (0, r*.8)], 6, 'leaf', (0, x*70, 0), line=.03)
    return p


def barbican(c):
    """Forge: an outer gate over the road, with a wall on each side. The road runs along Z through the middle."""
    p = Prop(); foot = -3.6; h = 1.9; kind = c['teeth']
    for s in (-1, 1):
        x = s*2.85
        p.drum((x, 0, 0), [(.5, foot), (1.3, foot*.4), (1.2, .1), (1.05, .5), (1.05, h)], 10, 'stone')
        p.drum((x, 0, 0), [(1.05, h-.2), (1.35, h+.15), (1.35, h+.4)], 10, 'pale', line=.03)
        for ex, ez, turned in ring(8, 1.2, .5): merlon_top(p, kind, x+ex, h+.38, ez, .46, .26, turned, .4)
        p.drum((x, h+.35, 0), [(.5, 0), (.42, .2)], 8, 'iron', line=.03); p.drum((x, h+.5, 0), [(.28, 0), (.38, .22), (0, .6)], 6, 'ember', line=.03)
        for t in (0, 180): at = turn((0, 0, -1.08), 0, t, 0); slit(p, (x+at[0], .95, at[2]), t, .8)
        x = s*4.65                              # Out to the wall of the notch
        p.box((x, .3, 0), (1.9, 2.0, .7), 'stone', line=.03); p.box((x, 1.33, 0), (1.94, .1, .84), 'cap', line=0)
        for dx in (-.5, .4): merlon_top(p, kind, x+s*dx, 1.36, -.12, .56, .34, h=.42)
        for dx in (-.6, 0, .6): p.box((x+dx, 1.05, -.42), (.18, .28, .22), 'pale', line=0)
    return p


def foundry(c):
    """Forge: the keep is a furnace."""
    p = Prop(); w, h = 5.0, 4.8
    rock(p, 6.6, 6.0, 3.8)
    p.box((0, h/2, 0), (w, h, 4.2), 'stone')
    p.box((0, .3, 0), (w+.4, .6, 4.6), 'shade', line=.03)
    teeth(p, c['teeth'], w-.1, 4.1, h+.05)
    for x in (-1.6, 0, 1.6):                    # Machicolations over glowing vents
        p.plate([(-.42, 0), (.42, 0), (.42, 1.5), (0, 2.1), (-.42, 1.5)], .12, 'pale', (x, 1.5, -2.12), line=.02)
        p.plate([(-.28, 0), (.28, 0), (.28, 1.4), (0, 1.85), (-.28, 1.4)], .14, 'ember', (x, 1.6, -2.14), line=0)
        p.plate([(-.14, 0), (.14, 0), (0, 1.1)], .16, 'gold', (x, 1.6, -2.16), line=0)
    for s in (-1, 1):
        for z in (-.8, .9): window(p, (s*(w/2+.03), 2.6, z), 90 if s < 0 else 270, .5, 1.2, 'ember')
        p.drum((s*1.35, h, .5), [(.85, 0), (.6, 2.6), (.78, 2.75), (.78, 3.0)], 8, 'stone', line=.035)
        p.drum((s*1.35, h, .5), [(.7, 1.4), (.72, 1.6)], 8, 'cap', line=0)
        p.flat((s*1.35, h+3.02, .5), .62, 8, 'ember')
    return p


def longhouse(c):
    """Fjord: the lord's hall, long and low, with snow on its roof."""
    p = Prop(); w, d, h = 3.6, 8.6, 1.9; foot = c['ground']
    rock(p, 6.4, 10.4, -foot+.6)
    for k in range(9): p.box((0, h/2, -d/2+(k+.5)*d/9), (w, h, d/9), 'oak' if k % 2 else 'shade', line=.02)
    gable(p, (0, h-.1, 0), w, d, 3.0, over=.65)
    for s in (-1, 1):
        for k in range(9):                      # Snow that has not slid off yet
            a = w/2+.65; z0, z1 = (-(d/2+.6)+j*(d+1.2)/9 for j in (k, k+1)); low = (.62, .5, .7, .58, .44, .66, .55, .72, .6)[k]
            f = [(s*(a*(1-q)+.03), 3.0*q+h-.06, z) for q, z in ((low, z0), (low, z1), (1, z1), (1, z0))]
            n = cross(sub(f[1], f[0]), sub(f[2], f[0])); p.faces.append(([list(q) for q in (f if n[1] > 0 else f[::-1])], 'ivory'))
        for z in (-d/2-.6, d/2+.6): p.box((s*-.55, h+3.05, z), (.2, 2.1, .16), 'oak', (0, 0, s*37), line=.025)
        for z in (-3, -1, 1, 3): p.plate([(.42*math.cos(a*math.pi/4), .42*math.sin(a*math.pi/4)) for a in range(8)], .1, ('teal', 'gold')[int(z+3)//2 % 2], (s*(w/2+.08), 1.0, z), (0, 90, 0), line=.03)
    p.plate([(-.6, 0), (.6, 0), (.6, 1.5), (-.6, 1.5)], .14, 'gold', (0, 0, -d/2-.06), line=.03); p.box((0, .72, -d/2-.14), (.08, 1.4, .06), 'line', line=0)
    p.plate([(0, .55), (.45, 0), (0, -.55), (-.45, 0)], .1, 'ice', (0, 2.75, -d/2-.05), line=.03)
    return p


def citadel(c):
    """Jackal: a round keep in three tiers under a gold dome."""
    p = Prop(); foot = c['ground']; n = 14
    for r, y, h in ((3.5, foot, 3.4), (2.6, 3.0, 5.6), (1.7, 5.4, 7.4)):
        p.drum((0, 0, 0), [(r*1.06, y), (r, h)], n, 'stone')
        p.drum((0, 0, 0), [(r*1.05, h-1.25), (r*1.045, h-.95)], n, 'teal', line=0)
        p.drum((0, 0, 0), [(r, h-.4), (r+.3, h), (r+.3, h+.22)], n, 'pale', line=.03)
        round_teeth(p, c['teeth'], r+.3, h+.2, round(r*3.1), .72, .34, .55)
    p.drum((0, 7.5, 0), [(1.35, 0), (1.45, .5), (1.05, 1.25), (0, 1.75)], 10, 'gold'); p.drum((0, 9.15, 0), [(0, 0), (.14, .16), (0, .6)], 6, 'teal', line=.02)
    for t in (-40, 0, 40, 80, 280):
        for r, y in ((3.56, 1.5), (2.65, 4.1)): at = turn((0, 0, -r), 0, t+(18 if r < 3 else 0), 0); slit(p, (at[0], y, at[2]), t+(18 if r < 3 else 0), .95)
    for t in (-60, 0, 60): at = turn((0, 0, -1.74), 0, t, 0); window(p, (at[0], 6.35, at[2]), t, .4, .8)
    p.plate([(-.6, 0), (.6, 0), (.5, 1.7), (-.5, 1.7)], .2, 'teal', (0, 0, -3.68), line=.03); p.plate([(-.36, 0), (.36, 0), (.3, 1.4), (-.3, 1.4)], .22, 'line', (0, 0, -3.72), line=0)
    return p


def apartments(c):
    """Grove: the royal apartments, three gabled houses in a row with timber frames."""
    p = Prop(); foot = c['ground']
    for x, w, d, h, top, ink in ((-2.75, 2.6, 3.4, 2.9, 1.9, 'roof'), (0, 2.9, 4.0, 3.9, 2.2, 'ember'), (2.8, 2.7, 3.2, 3.2, 1.9, 'roof')):
        p.box((x, (1.3+foot)/2, 0), (w, 1.3-foot, d), 'stone', line=.03)
        p.box((x, (h+1.3)/2, 0), (w+.16, h-1.3, d+.16), 'ivory')
        gable(p, (x, h, 0), w, d, top, ink, over=.32)
        f = -d/2-.1
        p.plate([(-w/2-.06, 0), (w/2+.06, 0), (0, top-.12)], .12, 'ivory', (x, h, f-.24), line=.02)
        for y in (1.34, h-.04): p.box((x, y, f), (w+.24, .16, .12), 'oak', line=0)
        for dx in (-w/2, 0, w/2): p.box((x+dx, (h+1.3)/2, f), (.15, h-1.3, .12), 'oak', line=0)
        for s in (-1, 1): p.box((x+s*w*.25, (h+1.3)/2, f), (.11, math.hypot(w/2, h-1.3)*.94, .1), 'oak', (0, 0, s*math.degrees(math.atan2(w/2, h-1.3))), line=0)
        for s in (-1, 1): p.box((x+s*w*.25, (h+1.3)/2, f-.04), (.52, .72, .1), 'gold', line=.03)
        window(p, (x, h+.55, f-.32), 0, .42, .8)
        for z in (-.7, .7):
            for s in (-1, 1): p.box((x+s*(w/2+.1), (h+1.3)/2+.1, z), (.1, .7, .5), 'gold', line=.03)
    p.plate([(-.46, 0), (.46, 0), (.46, .95), (0, 1.25), (-.46, .95)], .12, 'oak', (0, 0, -2.04), line=.03)
    for x in (-2.75, 2.8): p.plate([(-.36, 0), (.36, 0), (.36, .8), (0, 1.05), (-.36, .8)], .12, 'oak', (x, 0, -1.74), line=.03)
    p.box((1.45, 5.4, .8), (.6, 2.4, .6), 'stone', line=.03); p.box((1.45, 6.65, .8), (.76, .16, .76), 'cap', line=.02)
    return p


def well(c):
    """Grove: the castle's well."""
    p = Prop(); foot = c['ground']
    p.drum((0, 0, 0), [(1.7, foot), (1.6, foot+.16)], 10, 'pale', line=.03)
    p.drum((0, 0, 0), [(1.0, foot), (.95, .45)], 10, 'stone'); p.drum((0, 0, 0), [(1.08, .4), (1.08, .58)], 10, 'pale', line=.03); p.flat((0, .6, 0), .78, 10, 'teal')
    for s in (-1, 1): p.box((s*.95, 1.1, 0), (.17, 2.0, .17), 'oak', line=.025)
    p.box((0, 1.6, 0), (2.0, .13, .13), 'oak', line=.02); p.box((0, 1.2, 0), (.05, .8, .05), 'line', line=0); p.drum((0, .7, 0), [(.2, 0), (.26, .34)], 8, 'oak', line=.025)
    gable(p, (0, 2.0, 0), 1.5, 2.2, .85, over=.12, turned=90)
    return p


def clockkeep(c):
    """Brass: a square keep whose front is a clock."""
    p = Prop(); w, h = 5.6, 6.0; foot = c['ground']
    rock(p, 7.4, 7.4, -foot+.6)
    p.box((0, h/2, 0), (w, h, w), 'stone'); p.box((0, .35, 0), (w+.4, .7, w+.4), 'shade', line=.03)
    courses(p, w, w, .8, h-.6, 7)
    teeth(p, c['teeth'], w-.1, w-.1, h+.05)
    at = (0, 3.6, -w/2)
    for k in range(12): a = k*math.pi/6; p.box((2.0*math.cos(a), at[1]+2.0*math.sin(a), at[2]-.12), (.5, .42, .24), 'gold', (0, 0, math.degrees(a)), line=.02)
    p.drum((at[0], at[1], at[2]-.1), [(1.95, -.1), (1.95, .1)], 16, 'gold', (90, 0, 0), line=.03)
    p.drum((at[0], at[1], at[2]-.2), [(1.62, -.05), (1.62, .06)], 16, 'ivory', (90, 0, 0), line=0)
    for k in range(12): a = k*math.pi/6; p.box((1.36*math.cos(a), at[1]+1.36*math.sin(a), at[2]-.27), (.34 if k % 3 == 0 else .2, .1, .04), 'line', (0, 0, math.degrees(a)), line=0)
    for long, lean in ((.8, 60), (1.2, -20)): a = math.radians(90-lean); p.box((long*.42*math.cos(a), at[1]+long*.42*math.sin(a), at[2]-.31), (long, .13, .05), 'ember', (0, 0, 90-lean), line=0)
    p.drum((at[0], at[1], at[2]-.33), [(.17, -.04), (.17, .05)], 8, 'ember', (90, 0, 0), line=0)
    for s in (-1, 1):
        for z in (-1.4, 1.4): window(p, (s*(w/2+.03), 4.0, z), 90 if s < 0 else 270, .5, 1.2)
    p.box((0, h+.9, .4), (2.6, 1.6, 2.6), 'stone'); p.box((0, h+1.72, .4), (2.9, .16, 2.9), 'cap', line=.02)
    a = 1.4; p.solid([[(-a, 0, -a), (a, 0, -a), (a, 0, a), (-a, 0, a)]]+[[turn((-a, 0, -a), 0, t, 0), turn((a, 0, -a), 0, t, 0), (0, 1.9, 0)] for t in (0, 90, 180, 270)], 'roof', (0, h+1.8, .4))
    for t in (0, 90, 270): q = turn((0, 0, -1.33), 0, t, 0); window(p, (q[0], h+.95, .4+q[2]), t, .5, .9)
    return p


def stormkeep(c):
    """Tempest: the tallest keep, with a turret hanging from each corner."""
    p = Prop(); w, h = 4.2, 6.4; rock(p, 5.6, 5.6, 3.8)
    p.box((0, h/2, 0), (w, h, w), 'stone'); p.box((0, .5, 0), (w+.5, 1.0, w+.5), 'shade', line=.03)
    courses(p, w, w, 1.1, h-.6, 11)
    for y in (2.4, 4.4): p.box((0, y, 0), (w+.1, .16, w+.1), 'cap', line=0)
    teeth(p, c['teeth'], w-.5, w-.5, h+.05)
    for x in (-1, 1):
        for z in (-1, 1): hang(p, c, x*w/2, h-2.3, z*w/2, .82, 2.1, 2.0)
    for t in (0, 90, 270):
        q = turn((0, 0, -w/2-.03), 0, t, 0); window(p, (q[0], 5.4, q[2]), t, .7, 1.4, 'ice'); slit(p, (q[0], 3.4, q[2]), t); slit(p, (q[0], 1.7, q[2]), t)
    p.drum((0, h, 0), [(1.3, 0), (1.3, 1.6)], 8, 'stone'); cone(p, (0, h+1.6, 0), 1.5, 2.4, 8, 'violet')
    return p


def hang(p, c, x, y, z, r, h, roof):
    """A turret on the corner of a wall, carried by a cone of corbels instead of standing on the ground."""
    p.drum((x, y, z), [(0, -r*1.5), (r*.5, -r*.85), (r*.55, -r*.6), (r*.95, -.1), (r, 0)], 8, 'pale', line=.03)
    p.drum((x, y, z), [(r, 0), (r, h)], 8, 'stone')
    p.drum((x, y+h-.28, z), [(r, 0), (r+.16, .2), (r+.16, .36)], 8, 'pale', line=.03)
    for ex, ez, turned in ring(4, r-.01, .75): slit(p, (x+ex, y+h*.5, z+ez), turned, .62)
    cone(p, (x, y+h+.08, z), r+.14, roof, 8)


def bartizan(c):
    """Tempest: one that hangs on a corner of the arena's wall."""
    p = Prop(); hang(p, c, 0, 1.7, 0, .8, 1.9, 1.6)
    return p


# teeth: the shape of the battlements. wall: how high the arena's wall is. ground: where the land or the water is, or how deep a tower's foot reaches.
# shades: stone, darker, paler, the wall's coping, roof, and the lines in the roof. The stones match the painted walls.
CASTLES = {
    1: dict(teeth='flat', wall=2.1, ground=-.5, corner=dict(round=True, r=1.3, high=4.3, roof=2.5), gate=dict(round=True, high=3.5, roof=1.7),
            shades=['938168', '6E6050', 'B4A083', '7A6A58', 'B8432E', '8C2F22'], parts=[keep, hall]),
    2: dict(teeth='swallow', wall=2.1, ground=-.7, corner=dict(round=True, r=1.35, high=4.7, roof=0), gate=dict(round=False, high=3.5, roof=1.2),
            shades=['7A7A76', '585B5C', 'A09C92', '876B51', '2F8E92', '1F6A70'], parts=[watchtower, lowtower]),
    3: dict(teeth='point', wall=2.1, ground=-1.1, corner=dict(round=True, r=1.0, high=3.6, roof=2.5), gate=dict(round=True, high=3.5, roof=2.4),
            shades=['6D5F72', '4E4458', '91809A', '946F7E', '6C4FB8', '4B3590'], parts=[chapel, turret]),
    4: dict(teeth='flat', wall=1.7, ground=-.5, broken=True, ivy=True, corner=dict(round=False, r=1.15, high=3.6, roof=0, seed=4), gate=dict(round=False, high=3.2, roof=0),
            shades=['888169', '646150', 'A79E80', '5F8A58', '5C8C3A', '42682A'], parts=[ruin]),
    5: dict(teeth='flat', wall=2.1, ground=-1.1, drops=True, corner=dict(round=True, r=1.3, high=3.5, roof=0), gate=dict(round=False, high=3.5, roof=0, studs=True),
            shades=['5C4A4A', '40343A', '7C6460', '8E3426', 'C2481F', '8C2F16'], parts=[foundry, barbican]),
    6: dict(teeth='flat', wall=2.1, ground=-.7, hoarding=True, corner=dict(round=False, r=1.25, high=4.6, roof=2.1, seed=6), gate=dict(round=False, high=3.5, roof=1.5),
            shades=['5B7480', '41555F', '86A0AA', '2B3A54', '2B4A78', '1D3357'], parts=[longhouse]),
    7: dict(teeth='step', wall=2.1, ground=-.5, corner=dict(round=True, r=1.4, high=4.6, roof=0), gate=dict(round=True, high=3.6, roof=0, studs=True),
            shades=['A2683F', '7A4C30', 'C78B57', '1C6470', 'E0A33C', 'A87426'], parts=[citadel]),
    8: dict(teeth='flat', wall=1.7, ground=-.5, corner=dict(round=False, r=1.05, high=3.2, roof=1.7, seed=8), gate=dict(round=False, high=3.2, roof=1.3),
            shades=['6E5058', '4F3A43', '937078', '8F2A3C', 'A6303F', '751F2C'], parts=[apartments, well]),
    9: dict(teeth='step', wall=2.1, ground=-.7, corner=dict(round=False, r=1.3, high=4.7, roof=1.7, seed=9), gate=dict(round=False, high=3.5, roof=1.2, studs=True),
            shades=['4C5058', '363A44', '6E7078', '8A5536', 'C08A32', '8C6020'], parts=[clockkeep]),
    10: dict(teeth='point', wall=2.1, ground=-1.1, corner=dict(round=True, r=1.15, high=3.9, roof=2.1), gate=dict(round=True, high=3.5, roof=2.2),
             shades=['444C68', '30364E', '66708E', '5A48A0', '2C9C9C', '1D6E74'], parts=[stormkeep, bartizan])}


ARENAS = {1: dict(spout=spout(), merlon=merlon(), banner=banner(),
                  foliage0=sunflowers([(-.2, .12, 1.15, .3, 6), (.24, -.02, .86, .26, -8), (-.04, -.28, .58, .22, 4)]),
                  foliage1=sunflowers([(.16, .14, 1.25, .3, -5), (-.26, -.06, .74, .27, 9)])),
          2: dict(merlon=shell(), banner=anchor(),
                  foliage0=reeds([(20, 1.0, .3), (75, .8, .34), (130, 1.05, .26), (185, .85, .36), (240, .7, .3), (300, .95, .34)],
                                 [(-.12, .06, 1.2, 7), (.16, .1, 1.0, -8), (.02, -.14, .78, -2)], (.3, -.34)),
                  foliage1=reeds([(0, .9, .34), (60, 1.05, .28), (115, .8, .34), (170, 1.0, .3), (230, .75, .34), (290, .85, .3)],
                                 [(.12, .08, 1.28, -6), (-.16, .02, .9, 9)], (-.34, -.3))),
          3: dict(spout=owl(), merlon=book(), banner=moon(),
                  foliage0=moonflowers([(-.18, .12, 1.0, .34, 8), (.22, 0, .74, .3, -9), (-.02, -.28, .46, .25, 3)]),
                  foliage1=moonflowers([(.16, .12, 1.1, .34, -6), (-.24, -.08, .66, .3, 10)])),
          4: dict(spout=frog(), merlon=stump(), banner=ivy(),
                  foliage0=thistles([(-.16, .12, 1.0, .24, 8), (.22, .02, .74, .22, -9), (-.04, -.26, .5, .19, 3)]),
                  foliage1=thistles([(.16, .1, 1.1, .25, -6), (-.24, -.06, .7, .22, 10)])),
          5: dict(merlon=anvil(), banner=hammer()),
          6: dict(merlon=roundshield(), banner=snowflake()),
          7: dict(merlon=scarab(), banner=ankh()),
          8: dict(merlon=lantern(), banner=lanterns(),
                  foliage0=irises([(-.18, .12, 1.0, .34, 8), (.22, 0, .76, .3, -9), (0, -.24, .54, .27, 2)]),
                  foliage1=irises([(.16, .12, 1.08, .34, -6), (-.22, -.06, .72, .3, 9)])),
          9: dict(merlon=cog(), banner=hourglass()),
          10: dict(merlon=crown(), banner=bolt())}
for arena, (part, ink) in WALLS.items(): ARENAS[arena].update({f'{size}{n}': wall(part, ink, n, size) for size in BROKEN for n in range(3)})
for arena, style in TRAPS.items(): ARENAS[arena].update(grate=grate(style), spikes=spikes(style))
for arena, style in GATES.items(): ARENAS[arena].update(tower=tower(style), bridge=bridge(style), road=road(style), step=step(style), chain=chain())
for arena in GATES.keys()-{5}: ARENAS[arena]['portal'] = portal(GATES[arena])  # The forge has none.
for arena, c in CASTLES.items():
    ARENAS[arena].update(curtain0=curtain(c), curtain1=curtain(c, False), corner=corner(c), gatehouse=gatehouse(c), **{part.__name__: part(c) for part in c['parts']})

if __name__ == '__main__':
    for arena, props in ARENAS.items():
        folder = os.path.join(OUT, str(arena))
        for name, prop in props.items():
            prop.save(folder, name)
            print(arena, name, prop.triangles(), 'triangles')
        inks(os.path.join(folder, 'inks.png'), arena)
    veil().save(os.path.join(OUT, 'Portal'), 'veil')
