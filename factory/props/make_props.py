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


def banner():
    """Hangs from its top edge, with forked ends."""
    p = Prop()
    p.plate([(-.4, 0), (.4, 0), (.4, -.98), (-.4, -.98)], .04, 'ember', line=0)
    for s in (-1, 1): p.plate([(s*.4, -.98), (0, -.98), (s*.4, -1.28)], .04, 'ember', line=0)
    for s in (-1, 1): p.box((s*.37, -.56, 0), (.06, 1.12, .055), 'gold', line=0)
    p.box((0, -.1, 0), (.8, .1, .055), 'gold', line=0)
    p.plate([(0, -.28), (.22, -.55), (0, -.82), (-.22, -.55)], .06, 'gold', line=0)
    p.plate([(0, -.42), (.1, -.55), (0, -.68), (-.1, -.55)], .075, 'ivory', line=0)
    return p


ARENAS = {1: dict(spout=spout(), sun=sundisc(), merlon=merlon(), banner=banner(),
                  foliage0=sunflowers([(-.2, .12, 1.15, .3, 6), (.24, -.02, .86, .26, -8), (-.04, -.28, .58, .22, 4)]),
                  foliage1=sunflowers([(.16, .14, 1.25, .3, -5), (-.26, -.06, .74, .27, 9)]))}

if __name__ == '__main__':
    for arena, props in ARENAS.items():
        folder = os.path.join(OUT, str(arena))
        for name, prop in props.items():
            prop.save(folder, name)
            print(arena, name, prop.triangles(), 'triangles')
        inks(os.path.join(folder, 'inks.png'))
