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

    def save(self, folder, name):
        os.makedirs(folder, exist_ok=True)
        with open(os.path.join(folder, name+'.obj'), 'w', newline='\n') as out:
            out.write('# Made by factory/props/make_props.py\n')
            for i in range(len(NAMES)): out.write(f'vt {(i+.5)/16:.5f} 0.5\n')
            v = 1
            for k, (f, ink) in enumerate(self.faces):
                n = unit(cross(sub(f[1], f[0]), sub(f[2], f[0])))
                # Unity mirrors X when it reads an .obj, so the file holds the mirror image.
                for p in f: out.write(f'v {-p[0]:.4f} {p[1]:.4f} {p[2]:.4f}\n')
                out.write(f'vn {-n[0]:.4f} {n[1]:.4f} {n[2]:.4f}\n')
                out.write('f '+' '.join(f'{v+i}/{NAMES.index(ink)+1}/{k+1}' for i in reversed(range(len(f))))+'\n')
                v += len(f)


def inks(path):
    """One 16 pixel square for each ink, in a row."""
    rgb = [bytes.fromhex(INKS[n]) for n in NAMES]+[b'\0\0\0']*(16-len(NAMES))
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


def sundisc():
    """Lies flat, because the camera looks down on it."""
    p = Prop()
    sun(p, (0, 0, 0), (90, 0, 0), .5, .1)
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


# ---- Arena 3, Arcane Portal Sanctum: a wizards' library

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


def crescent():
    """A moon that lies flat. It is one color, so it needs no outline."""
    p = Prop()
    for f in arc(.55, .3, 50, 310, 8): p.plate(f, .14, 'gold', (.06, 0, 0), (90, 0, 0), line=0)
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


def clover():
    """Lies flat. It is one color, so it needs no outline."""
    p = Prop()
    for i in range(4):
        for s in (-1, 1): p.plate([(0, .05), (s*.24, .26), (s*.22, .44), (s*.1, .5), (0, .42)], .14, 'gold', rot=(90, i*90, 0), line=0)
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


# ---- Arena 6, Frostglass Fjord: a longship's shields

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


# ---- Arena 9, Brass Meridian: clockwork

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


# ---- Arena 10, Tempest Crown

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
    if style.get('ditch'):                      # Where the arena stands on dry land, so that the bridge has something to cross.
        p.box((0, -.42, .72), (9.4, .2, 2.1), style['frame'], line=.03)
        p.box((0, -.4, .72), (8.9, .2, 1.6), 'teal', line=0)
        for x, z, w in ((-3.6, .3, .8), (-2.6, 1.1, .6), (-3.2, .8, .4), (2.7, .5, .7), (3.6, 1.0, .9), (2.4, 1.2, .4)):
            p.box((x, -.295, z), (w, .02, .07), 'ivory', line=0)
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


GATES = {1: dict(stone='oak', deck='ivory', frame='oak', trim='gold', roof='ember', road='stones', ditch=True),
         2: dict(stone='oak', deck='oak', frame='iron', trim='ivory', roof='teal', road='planks'),
         3: dict(stone='iron', deck='violet', frame='iron', trim='gold', roof='violet', road='stones'),
         4: dict(stone='oak', deck='oak', frame='leaf', trim='ember', roof='leaf', road='planks', ditch=True),
         5: dict(stone='iron', deck='iron', frame='ember', trim='gold', roof='ember', road='stones'),
         6: dict(stone='ice', deck='oak', frame='teal', trim='ivory', roof='teal', road='planks'),
         7: dict(stone='gold', deck='oak', frame='teal', trim='ivory', roof='teal', road='stones', ditch=True),
         8: dict(stone='oak', deck='oak', frame='ember', trim='gold', roof='ember', road='planks', ditch=True),
         9: dict(stone='iron', deck='gold', frame='iron', trim='ember', roof='gold', road='planks'),
         10: dict(stone='iron', deck='teal', frame='iron', trim='gold', roof='teal', road='stones')}


ARENAS = {1: dict(spout=spout(), centerpiece=sundisc(), merlon=merlon(), banner=banner(),
                  foliage0=sunflowers([(-.2, .12, 1.15, .3, 6), (.24, -.02, .86, .26, -8), (-.04, -.28, .58, .22, 4)]),
                  foliage1=sunflowers([(.16, .14, 1.25, .3, -5), (-.26, -.06, .74, .27, 9)])),
          2: dict(merlon=shell(), banner=anchor(),
                  foliage0=reeds([(20, 1.0, .3), (75, .8, .34), (130, 1.05, .26), (185, .85, .36), (240, .7, .3), (300, .95, .34)],
                                 [(-.12, .06, 1.2, 7), (.16, .1, 1.0, -8), (.02, -.14, .78, -2)], (.3, -.34)),
                  foliage1=reeds([(0, .9, .34), (60, 1.05, .28), (115, .8, .34), (170, 1.0, .3), (230, .75, .34), (290, .85, .3)],
                                 [(.12, .08, 1.28, -6), (-.16, .02, .9, 9)], (-.34, -.3))),
          3: dict(spout=owl(), centerpiece=crescent(), merlon=book(), banner=moon(),
                  foliage0=moonflowers([(-.18, .12, 1.0, .34, 8), (.22, 0, .74, .3, -9), (-.02, -.28, .46, .25, 3)]),
                  foliage1=moonflowers([(.16, .12, 1.1, .34, -6), (-.24, -.08, .66, .3, 10)])),
          4: dict(spout=frog(), centerpiece=clover(), merlon=stump(), banner=ivy(),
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
for arena, style in GATES.items(): ARENAS[arena].update(tower=tower(style), bridge=bridge(style), road=road(style), step=step(style), chain=chain())

if __name__ == '__main__':
    for arena, props in ARENAS.items():
        folder = os.path.join(OUT, str(arena))
        for name, prop in props.items():
            prop.save(folder, name)
            print(arena, name, prop.triangles(), 'triangles')
        inks(os.path.join(folder, 'inks.png'))
