"""Makes the relics in Assets/Resources/Props/Relics as models, and a picture of each in Assets/Resources/Scenery/Relics.

Run: python factory/props/make_relics.py   (needs numpy and Pillow for the pictures)
Sizes are in metres, Y is up and -Z faces the camera. A relic stands on 0 and is about 1.5 m tall, so its outline and
its colours have to tell it apart from the game camera. The small parts show in the pictures.
Each one is modelled on a kind of reliquary people made in the Middle Ages, and none is a copy of a real one.
"""
import math, os

from make_props import INKS, Prop, colour_image

HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.join(HERE, '..', '..', 'Assets', 'Resources')
# After the inks. Garnet is much darker than the red that means danger.
SHADES = dict(silver='C9D2DA', steel='8793A1', bronze='B07E22', garnet='8A1730', bone='E2D2A6', sapphire='2C56B0')
LINE = .028


class Relic(Prop):
    def gem(self, at, size, ink, rot=(0, 0, 0), rim='bronze'):
        """A cut stone in a raised setting. Its face is -Z."""
        cut = [(size*.5*math.cos(math.pi*(k+.5)/4), size*.5*math.sin(math.pi*(k+.5)/4)) for k in range(8)]
        self.plate([(x*1.45, y*1.45) for x, y in cut], size*.35, rim, at, rot, line=0)
        self.plate(cut, size*.8, ink, at, rot, line=0)

    def pearl(self, at, size, ink='ivory'):
        self.drum(at, [(0, -size*.5), (size*.5, 0), (0, size*.5)], 6, ink, line=0)

    def around(self, y, r, count, size, inks, start=0, tilt=0, rim='bronze'):
        """Stones in a ring around the middle, facing out."""
        for i in range(count):
            a = start+360*i/count
            self.gem((-r*math.sin(math.radians(a)), y, -r*math.cos(math.radians(a))), size, inks[i % len(inks)], (tilt, a, 0), rim)

    def limb(self, a, b, r0, r1, ink, sides=8, line=LINE):
        """A tapering round bar from one point to another."""
        d = [q-p for p, q in zip(a, b)]; n = math.sqrt(sum(x*x for x in d))
        lean = math.degrees(math.acos(max(-1, min(1, d[1]/n)))); side = math.degrees(math.atan2(d[0], d[2]))
        self.drum(a, [(r0, 0), (r1, n)], sides, ink, (lean, side, 0), line)

    def foot(self, r, h, sides=8, ink='gold'):
        """The stepped base that most reliquaries stand on, with stones on its slope."""
        self.drum((0, 0, 0), [(r, 0), (r, h*.3)], sides, 'bronze', line=LINE)
        self.drum((0, h*.3, 0), [(r*.9, 0), (r*.62, h*.7)], sides, ink, line=LINE)
        self.around(h*.62, r*.77, sides, r*.17, ['garnet', 'sapphire', 'leaf', 'sapphire'], 360/sides/2, 35)


def arm():
    """An arm reliquary: a silver sleeve with jewelled bands, and a hand raised in blessing."""
    p = Relic()
    p.foot(.42, .2)
    p.drum((0, .2, 0), [(.27, 0), (.235, .42), (.2, .74)], 12, 'silver')
    # The folds of the sleeve.
    for k in range(6):
        a = k*60+30; s, c = math.sin(math.radians(a)), math.cos(math.radians(a))
        p.limb((s*.262, .27, -c*.262), (s*.2, .9, -c*.2), .03, .02, 'steel', 4, line=0)
    for y, r in ((.24, .285), (.88, .222)):
        p.drum((0, y, 0), [(r, 0), (r+.012, .05), (r, .1)], 12, 'gold')
        p.around(y+.05, r+.008, 10, .06, ['garnet', 'sapphire'], 0)
    # A window of rock crystal shows the bone inside.
    p.box((0, .61, -.235), (.17, .34, .06), 'gold', (-6, 0, 0), line=.02)
    p.box((0, .61, -.255), (.115, .28, .05), 'ice', (-6, 0, 0), line=0)
    p.limb((0, .52, -.285), (0, .7, -.268), .022, .022, 'bone', 6, line=0)
    for y, z in ((.51, -.287), (.71, -.267)):
        for x in (-.02, .02): p.pearl((x, y, z), .05, 'bone')
    # The hand: thumb and two fingers up, two fingers folded.
    p.drum((0, .98, 0), [(.105, 0), (.1, .07)], 10, 'silver', line=.02)
    p.box((0, 1.13, 0), (.27, .2, .12), 'silver')
    for x, top, r in ((-.09, 1.55, .038), (0, 1.6, .04)):
        p.limb((x, 1.2, 0), (x, 1.4, -.006), r+.004, r, 'silver', 8, .022)
        p.limb((x, 1.38, -.006), (x, top, .004), r, r*.72, 'silver', 8, .022)
        p.box((x, top-.045, -.03), (.035, .05, .02), 'ivory', line=0)
        p.drum((x, 1.29, -.003), [(r+.012, 0), (r+.012, .03)], 8, 'gold', line=0)
    for x in (.075, .125):
        p.limb((x, 1.2, -.01), (x, 1.28, -.07), .04, .038, 'silver', 8, .02)
        p.limb((x, 1.275, -.075), (x, 1.17, -.105), .038, .03, 'silver', 8, .02)
    p.limb((-.13, 1.08, -.02), (-.235, 1.24, -.05), .046, .04, 'silver', 8, .022)
    p.limb((-.235, 1.23, -.05), (-.225, 1.38, -.055), .04, .028, 'silver', 8, .022)
    p.gem((0, 1.12, -.066), .085, 'garnet')
    return p


def phial():
    """A phial of rock crystal in a gold mount, as made for drops of blood."""
    p = Relic()
    p.foot(.4, .2)
    p.drum((0, .18, 0), [(.1, 0), (.06, .08), (.06, .22), (.12, .28)], 8, 'gold')
    p.drum((0, .26, 0), [(.07, 0), (.13, .05), (.07, .1)], 8, 'bronze', line=.02)
    p.around(.31, .115, 8, .04, ['ivory', 'leaf'])
    p.drum((0, .45, 0), [(.14, 0), (.27, .1), (.27, .14)], 8, 'gold')
    # The crystal, with the blood in its lower part.
    p.drum((0, .57, 0), [(.19, 0), (.235, .12), (.235, .32)], 8, 'garnet')
    p.drum((0, .895, 0), [(.236, 0), (.236, .015)], 8, 'ember', line=0)
    p.drum((0, .91, 0), [(.235, 0), (.225, .1), (.13, .23)], 8, 'ice')
    # Light on the crystal's edges.
    for x, y, h in ((-.1, .8, .26), (-.055, .74, .1)): p.box((x, y, -.225), (.026, h, .02), 'ember', line=0)
    p.box((-.095, 1.0, -.205), (.028, .11, .03), 'ivory', (14, 0, 0), line=0)
    # The cage that holds it.
    for k in range(4):
        a = math.radians(k*90+45); s, c = math.sin(a), math.cos(a)
        p.limb((s*.255, .56, -c*.255), (s*.255, 1.02, -c*.255), .024, .02, 'gold', 6, .016)
        p.limb((s*.255, 1.0, -c*.255), (s*.12, 1.17, -c*.12), .02, .02, 'gold', 6, .016)
        p.pearl((s*.275, 1.03, -c*.275), .075)
    p.drum((0, .74, 0), [(.262, 0), (.262, .035)], 8, 'gold', line=.014)
    p.around(.757, .245, 8, .055, ['sapphire', 'leaf'], 22.5)
    # The lid, a little spire with a cross.
    p.drum((0, 1.12, 0), [(.17, 0), (.18, .04), (.12, .09)], 8, 'gold')
    p.around(1.15, .165, 8, .045, ['garnet', 'ivory'])
    p.drum((0, 1.2, 0), [(.12, 0), (.03, .19)], 8, 'bronze')
    p.pearl((0, 1.4, 0), .09, 'gold')
    p.box((0, 1.5, 0), (.05, .19, .04), 'gold', line=.02)
    p.box((0, 1.525, 0), (.15, .05, .04), 'gold', line=.02)
    p.gem((0, 1.525, -.02), .035, 'garnet')
    return p


def thorn():
    """One long thorn upright in a jewelled frame, over a small castle."""
    p = Relic()
    # The castle it stands on.
    p.drum((0, 0, 0), [(.42, 0), (.42, .05), (.36, .08)], 8, 'bronze')
    p.box((0, .17, 0), (.5, .2, .24), 'gold')
    for x in (-.17, 0, .17): p.box((x, .16, -.122), (.07, .12, .02), 'sapphire', line=0)
    for x in (-.27, .27):
        p.drum((x, .06, 0), [(.085, 0), (.085, .28), (.105, .3), (.105, .34)], 8, 'gold')
        p.drum((x, .4, 0), [(.1, 0), (0, .17)], 8, 'sapphire', line=.02)
        p.box((x, .24, -.085), (.03, .1, .02), 'line', line=0)
        p.pearl((x, .59, 0), .05)
    for x in (-.16, -.055, .055, .16): p.box((x, .3, 0), (.06, .06, .22), 'gold', line=.014)
    p.drum((0, .26, 0), [(.09, 0), (.06, .14)], 8, 'bronze', line=.02)
    # The frame, a pointed oval of stones and pearls around dark blue enamel.
    oval = [(math.sin(2*math.pi*k/20), -math.cos(2*math.pi*k/20)) for k in range(20)]
    shape = lambda w, h: [(x*w*(1-.12*max(0, y)), .93+y*h*(1.08 if y > 0 else 1)) for x, y in oval]
    p.plate(shape(.4, .56), .1, 'gold')
    p.plate(shape(.29, .45), .125, 'sapphire', line=0)
    for k, (x, y) in enumerate(shape(.345, .505)):
        if k % 2: p.pearl((x, y, -.07), .07)
        else: p.gem((x, y, -.045), .062, 'garnet' if k % 4 else 'leaf')
    # Rays behind the thorn.
    for k in range(12):
        a = 2*math.pi*k/12; u, w = (math.sin(a), math.cos(a)), (math.cos(a), -math.sin(a))
        q = lambda r, s: (u[0]*r*.72+w[0]*s, .93+u[1]*r+w[1]*s)
        p.plate([q(.1, .022), q(.1, -.022), q(.34, 0)], .15, 'bronze', line=0)
    # The thorn: long, thin and a little curved, held at its root by a gold ring.
    way = [(.02, .5), (.03, .62), (.034, .78), (.026, .96), (.004, 1.14), (-.03, 1.36)]
    size = [.04, .05, .042, .032, .02, .003]
    for (a, b), (c, d), r0, r1 in zip(way, way[1:], size, size[1:]):
        p.limb((a, b, -.13), (c, d, -.13), r0, r1, 'oak', 7, .02)
    p.box((.022, .84, -.172), (.014, .4, .012), 'bone', (0, 0, 2), line=0)
    p.limb((.02, .5, -.13), (.026, .57, -.13), .066, .072, 'gold', 8, .02)
    p.gem((.023, .535, -.2), .05, 'garnet', rim='ivory')
    p.gem((0, 1.49, -.05), .1, 'garnet')
    p.drum((0, 1.53, 0), [(.05, 0), (0, .13)], 6, 'gold', line=.02)
    for s in (-1, 1): p.pearl((s*.42, .93, 0), .1, 'gold')
    return p


def skull():
    """A gilded skull with a jewelled circlet, on a garnet cushion."""
    p = Relic()
    p.foot(.44, .16)
    p.drum((0, .15, 0), [(.3, 0), (.4, .08), (.4, .13), (.29, .2)], 8, 'garnet')
    for k in range(4):
        a = math.radians(45+90*k); x, z = .39*math.sin(a), -.39*math.cos(a)
        p.pearl((x, .25, z), .1, 'gold')
        p.drum((x*1.06, .1, z*1.06), [(.045, 0), (.02, .12)], 6, 'gold', line=.016)
    # The skull itself: a round back, a narrower face and cheekbones.
    y = .34
    p.drum((0, y+.2, .06), [(.22, 0), (.32, .13), (.35, .3), (.31, .48), (.2, .6), (0, .65)], 14, 'gold')
    p.drum((0, y+.13, -.1), [(.15, 0), (.2, .12), (.255, .26), (.25, .4)], 10, 'gold', line=.022)
    for s in (-1, 1):
        # Deep sockets with a rim, and a stone far back in each.
        p.drum((s*.108, y+.36, -.372), [(.106, 0), (.106, .1)], 10, 'bronze', (90, 0, 0), line=0)
        p.drum((s*.108, y+.36, -.38), [(.086, 0), (.086, .1)], 10, 'line', (90, 0, 0), line=0)
        p.drum((s*.108, y+.352, -.388), [(.03, 0), (.03, .03)], 6, 'garnet', (90, 0, 0), line=0)
        p.limb((s*.1, y+.235, -.33), (s*.255, y+.285, -.16), .045, .05, 'gold', 8, .018)
    p.plate([(0, .085), (.05, -.035), (.012, -.02), (-.012, -.02), (-.05, -.035)], .05, 'line', (0, y+.245, -.335), line=0)
    # Teeth and jaw.
    p.box((0, y+.12, -.2), (.24, .15, .2), 'bronze', line=.02)
    for k in range(6):
        for row, h in ((.152, .06), (.086, .052)): p.box(((k-2.5)*.039, y+row, -.305), (.033, h, .03), 'ivory', line=0)
    p.box((0, y+.03, -.18), (.22, .07, .2), 'gold', line=.02)
    # The circlet, with fleurons all around.
    p.drum((0, y+.53, .03), [(.385, 0), (.395, .05), (.385, .11)], 14, 'bronze')
    p.around(y+.585, .385, 14, .075, ['garnet', 'sapphire', 'leaf', 'sapphire'], 0, rim='ivory')
    for k in range(7):
        a = 360*k/7; s, c = math.sin(math.radians(a)), math.cos(math.radians(a)); at = (-s*.385, y+.7, .03-c*.385)
        p.plate([(-.035, -.07), (.035, -.07), (.03, 0), (.075, .05), (0, .15), (-.075, .05), (-.03, 0)], .04, 'gold', at, (0, a, 0), line=.018)
        p.pearl((at[0], y+.885, at[2]), .06)
    return p


def foot():
    """A gold foot in a jewelled sandal, on a casket with enamel sides."""
    p = Relic()
    # The casket, on four round feet.
    for x in (-.4, .4):
        for z in (-.2, .2): p.pearl((x, .05, z), .12, 'bronze')
    p.box((0, .28, 0), (1.0, .36, .52), 'gold')
    p.box((0, .1, 0), (1.06, .05, .58), 'bronze')
    p.box((0, .475, 0), (1.08, .06, .6), 'bronze')
    for x in (-.33, 0, .33):
        p.box((x, .29, -.262), (.25, .24, .02), 'sapphire', line=0)
        # A small lion mask or a flower in each field.
        if x: 
            for k in range(4):
                a = math.radians(45+90*k); p.gem((x+.062*math.cos(a), .29+.062*math.sin(a), -.27), .05, 'leaf', rim='gold')
            p.gem((x, .29, -.275), .055, 'garnet', rim='gold')
        else:
            p.plate([(.085*math.cos(math.pi*k/4), .085*math.sin(math.pi*k/4)) for k in range(8)], .03, 'gold', (0, .29, -.272), line=0)
            for s in (-1, 1): p.box((s*.032, .31, -.29), (.02, .02, .02), 'line', line=0)
            p.box((0, .265, -.29), (.05, .03, .02), 'bronze', line=0)
    for k in range(9): p.gem(((k-4)*.118, .475, -.3), .045, ['garnet', 'ivory', 'leaf'][k % 3])
    for s in (-1, 1): p.gem((s*.505, .29, 0), .14, 'garnet', (0, s*-90, 0))
    # The foot points left and a little to the front, so the toes show from the camera.
    def at(q):
        a = math.radians(-24); x, y, z = q
        return (x*math.cos(a)+z*math.sin(a)+.05, y+.505, -x*math.sin(a)+z*math.cos(a))
    turned = lambda x=0, y=0, z=0: (x, y-24, z)
    def slab(outline, z0, z1, ink, line=LINE):  # A side view, as thick as from z0 to z1
        p.plate(outline, z1-z0, ink, at((0, 0, (z0+z1)/2)), turned(), line)
    p.plate([(-.5, 0), (.3, 0), (.3, .045), (-.5, .045)], .33, 'oak', at((0, 0, 0)), turned())
    slab([(-.3, .045), (.27, .045), (.29, .14), (.22, .3), (.02, .34), (-.14, .26), (-.3, .15)], -.125, .125, 'gold')
    p.limb(at((.13, .24, 0)), at((.145, .84, 0)), .125, .15, 'gold', 12)
    for s in (-1, 1): p.pearl(at((.12, .27, s*.125)), .1, 'gold')
    # Toes, from the big one in front.
    for k, (z, long, r) in enumerate(((-.095, .2, .058), (-.03, .19, .043), (.022, .17, .04), (.07, .145, .037), (.112, .11, .034))):
        p.limb(at((-.27, .1, z)), at((-.29-long, .075, z)), r+.008, r*.85, 'gold', 8, .008)
        p.box(at((-.275-long*.93, .1+r*.35, z)), (.05, .018, r*1.1), 'ivory', turned(), line=0)
    # The sandal's straps, and the band around the ankle.
    for x0, x1, y in ((-.2, -.12, .3), (-.02, .06, .385)):
        slab([(x0, .045), (x1, .045), (x1+.02, y), (x0+.02, y-.05)], -.14, .14, 'garnet', .016)
        p.gem(at(((x0+x1)/2+.01, y*.6, -.145)), .06, 'leaf', turned())
    p.gem(at((-.07, .335, 0)), .1, 'sapphire', turned(62, 0, 0))
    for y, r in ((.42, .152), (.78, .165)):
        p.drum(at((.135+y*.01, y, 0)), [(r, 0), (r+.012, .04), (r, .08)], 12, 'bronze', line=.018)
        for k in range(10):
            a = k*36; s, c = math.sin(math.radians(a)), math.cos(math.radians(a)); m = at((.137+y*.01, y+.04, 0))
            p.gem((m[0]-s*(r+.004), m[1], m[2]-c*(r+.004)), .05, ['garnet', 'sapphire'][k % 2], (0, a, 0), 'ivory')
    top = at((.145, .84, 0)); p.drum(top, [(.13, 0), (.13, .03)], 12, 'ice', line=0)
    return p


def feathers(p, side):
    """A raised wing: three rows of feathers, the longest at the back."""
    for row, (count, long, wide, ink, z, reach) in enumerate(((7, .62, .1, 'gold', .1, 1), (6, .4, .09, 'bronze', .075, .9), (5, .22, .08, 'ivory', .05, .75))):
        for k in range(count):
            t = k/(count-1)
            # The arm of the wing goes up and out, and the feathers fan from straight up to almost down.
            x, y = .1+.34*t*reach, .86+.3*math.sin(t*1.9)*reach
            a = 8+t*62+row*4; length = long*(1-.28*abs(t-.35))
            q = [(-wide*.35, 0), (wide*.35, 0), (wide*.5, length*.7), (0, length), (-wide*.5, length*.7)]
            p.plate([(u*side, v) for u, v in q], .03, ink, (side*x, y, z-.002*k), (0, 0, -side*a), line=.013)
    p.limb((side*.08, .84, .07), (side*.27, 1.1, .05), .05, .045, 'gold', 6, .016)
    p.limb((side*.27, 1.1, .05), (side*.45, 1.08, .05), .045, .03, 'gold', 6, .016)


def angel():
    """A gilded angel with raised wings, who holds a relic in a crystal case."""
    p = Relic()
    # The robe, with folds down to the hem.
    p.drum((0, 0, 0), [(.3, 0), (.27, .06), (.17, .46), (.15, .62)], 12, 'gold')
    for k in range(9):
        a = k*40; s, c = math.sin(math.radians(a)), math.cos(math.radians(a))
        p.limb((s*.285, .04, -c*.285), (s*.165, .52, -c*.165), .032, .012, 'bronze', 4, line=0)
    p.drum((0, .015, 0), [(.308, 0), (.3, .05)], 12, 'sapphire', line=0)
    p.drum((0, .58, 0), [(.155, 0), (.16, .05)], 12, 'garnet', line=.014)
    p.drum((0, .62, 0), [(.15, 0), (.19, .18), (.15, .27), (.07, .32)], 10, 'gold')
    for s in (-1, 1): feathers(p, s)
    # Head, hair and halo.
    p.plate([(.235*math.cos(math.pi*k/8), .235*math.sin(math.pi*k/8)) for k in range(16)], .03, 'bronze', (0, 1.13, .07), line=.02)
    p.plate([(.19*math.cos(math.pi*k/8), .19*math.sin(math.pi*k/8)) for k in range(16)], .036, 'gold', (0, 1.13, .068), line=0)
    for k in range(12):
        a = math.pi*k/6; p.pearl((.212*math.cos(a), 1.13+.212*math.sin(a), .045), .034)
    p.drum((0, .92, 0), [(.05, 0), (.05, .08)], 8, 'ivory', line=0)
    p.drum((0, .98, 0), [(.055, 0), (.105, .07), (.115, .15), (.09, .23), (0, .27)], 10, 'ivory', line=.02)
    p.drum((0, 1.06, .03), [(.118, 0), (.135, .09), (.11, .18), (0, .23)], 10, 'oak', line=.018)
    for s in (-1, 1):
        p.limb((s*.115, 1.16, 0), (s*.125, .97, .01), .045, .03, 'oak', 6, .014)
        p.box((s*.042, 1.125, -.105), (.024, .03, .02), 'line', line=0)
    p.box((0, 1.055, -.092), (.04, .012, .02), 'garnet', line=0)
    p.box((0, 1.225, -.085), (.2, .025, .06), 'gold', line=0)
    p.gem((0, 1.235, -.115), .035, 'garnet')
    # Arms and the case they hold.
    for s in (-1, 1):
        p.limb((s*.17, .84, -.01), (s*.2, .66, -.12), .07, .062, 'gold', 8, .02)
        p.limb((s*.2, .66, -.12), (s*.095, .68, -.27), .07, .045, 'gold', 8, .02)
        p.pearl((s*.085, .68, -.28), .085)
    p.drum((0, .54, -.31), [(.1, 0), (.1, .035), (.07, .06)], 8, 'bronze', line=.018)
    p.drum((0, .6, -.31), [(.075, 0), (.075, .24)], 8, 'ice', line=.018)
    p.box((0, .72, -.388), (.035, .15, .012), 'bone', (0, 0, 12), line=0)
    for y in (.655, .785): p.box((.0+(.72-y)*.2, y, -.39), (.055, .03, .014), 'bone', (0, 0, 12), line=0)
    p.drum((0, .84, -.31), [(.1, 0), (.1, .03), (0, .13)], 8, 'bronze', line=.018)
    p.pearl((0, .985, -.31), .05, 'gold')
    return p


def altar():
    """A stone altar with arches, a white cloth and two candles."""
    p = Relic()
    p.box((0, .05, 0), (1.5, .1, 1.1), 'iron')
    p.box((0, .33, 0), (1.12, .48, .8), 'steel')
    for x in (-.37, 0, .37):
        arch = [(-.12, -.17), (.12, -.17), (.12, .06), (.07, .15), (0, .18), (-.07, .15), (-.12, .06)]
        p.plate(arch, .03, 'iron', (x, .31, -.405), line=0)
    p.box((0, .6, 0), (1.3, .08, .96), 'steel')
    p.box((0, .645, 0), (.74, .025, .99), 'ivory', line=.016)
    p.box((0, .5, -.49), (.74, .3, .02), 'ivory', line=.016)
    p.box((0, .375, -.503), (.74, .045, .012), 'gold', line=0)
    for k in range(9): p.plate([(-.03, 0), (.03, 0), (0, -.07)], .015, 'gold', ((k-4)*.082, .35, -.5), line=0)
    p.plate([(0, .09), (.07, 0), (0, -.09), (-.07, 0)], .015, 'garnet', (0, .5, -.503), line=0)
    for s in (-1, 1):
        p.drum((s*.54, .64, -.3), [(.085, 0), (.035, .05), (.035, .1), (.06, .13)], 8, 'gold', line=.02)
        p.drum((s*.54, .77, -.3), [(.04, 0), (.036, .2)], 8, 'ivory', line=.02)
        p.drum((s*.54, .98, -.3), [(.012, 0), (.045, .055), (0, .16)], 6, 'ember', line=0)
        p.drum((s*.54, .985, -.315), [(.008, 0), (.024, .04), (0, .1)], 6, 'gold', line=0)
    return p


RELICS = dict(SilverArm=arm, BloodPhial=phial, Thorn=thorn, GoldenSkull=skull, GoldenFoot=foot, Angel=angel)


def picture(prop, size=256, sharp=4, turn=-16, tilt=16):
    """The relic from the front and a little above, lit like the arena, on nothing."""
    import numpy as np
    from PIL import Image
    colours = {name: np.array([int(c[i:i+2], 16)/255 for i in (0, 2, 4)])**2.2 for name, c in {**INKS, **SHADES}.items()}
    n = size*sharp
    a, b = math.radians(turn), math.radians(tilt)
    spin = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
    nod = np.array([[1, 0, 0], [0, math.cos(b), math.sin(b)], [0, -math.sin(b), math.cos(b)]])
    view = nod @ spin
    faces = [(np.array(f, float) @ view.T, ink) for f, ink in prop.faces]
    points = np.concatenate([f for f, _ in faces]); low, high = points.min(0), points.max(0)
    k = n*.95/max(high[0]-low[0], high[1]-low[1]); middle = (low+high)/2
    image, depth = np.zeros((n, n, 4)), np.full((n, n), 1e9)
    sun = np.array([-.5, .68, -.53]); sun /= np.linalg.norm(sun); half = sun+[0, 0, -1]; half /= np.linalg.norm(half)
    for f, ink in faces:
        normal = np.cross(f[1]-f[0], f[2]-f[0]); normal /= np.linalg.norm(normal) or 1
        if normal[2] >= 0: continue
        metal = ink in ('gold', 'bronze', 'silver', 'steel'); gem = ink in ('garnet', 'sapphire', 'leaf', 'ice')
        light = .34+.24*(normal[1]*.5+.5)+.95*max(0, normal@sun)
        colour = colours[ink]*(1 if ink == 'line' else light)
        if metal or gem: colour = colour+(.75 if metal else .5)*max(0, normal@half)**(14 if metal else 40)*(colours[ink]*.6+.4)
        colour = np.clip(colour, 0, 1)**(1/2.2)
        q = np.stack([(f[:, 0]-middle[0])*k+n/2, n/2-(f[:, 1]-middle[1])*k, f[:, 2]], 1)
        for i in range(1, len(q)-1):
            t = q[[0, i, i+1]]; x0, y0 = np.floor(t[:, :2].min(0)).astype(int).clip(0); x1, y1 = np.ceil(t[:, :2].max(0)).astype(int).clip(max=n-1)
            area = (t[1, 0]-t[0, 0])*(t[2, 1]-t[0, 1])-(t[2, 0]-t[0, 0])*(t[1, 1]-t[0, 1])
            if abs(area) < 1e-9 or x1 < x0 or y1 < y0: continue
            x, y = np.meshgrid(np.arange(x0, x1+1)+.5, np.arange(y0, y1+1)+.5)
            u = ((t[1, 0]-x)*(t[2, 1]-y)-(t[2, 0]-x)*(t[1, 1]-y))/area; v = ((t[2, 0]-x)*(t[0, 1]-y)-(t[0, 0]-x)*(t[2, 1]-y))/area; w = 1-u-v
            z = u*t[0, 2]+v*t[1, 2]+w*t[2, 2]
            spot = depth[y0:y1+1, x0:x1+1]; here = (u >= -1e-6) & (v >= -1e-6) & (w >= -1e-6) & (z < spot)
            spot[here] = z[here]; image[y0:y1+1, x0:x1+1][here] = [*colour, 1]
    # Average the small pixels by their share of cover, so the edge stays clean on any background.
    image = image.reshape(size, sharp, size, sharp, 4); cover = image[..., 3].mean((1, 3))
    rgb = (image[..., :3]*image[..., 3:]).sum((1, 3))/np.maximum(image[..., 3].sum((1, 3)), 1)[..., None]
    return Image.fromarray((np.dstack([rgb, cover])*255+.5).astype('uint8'), 'RGBA')


if __name__ == '__main__':
    models, pictures = os.path.join(RES, 'Props', 'Relics'), os.path.join(RES, 'Scenery', 'Relics')
    os.makedirs(pictures, exist_ok=True)
    altar().save(models, 'altar', list(SHADES))
    print('altar', altar().triangles(), 'triangles')
    for name, make in RELICS.items():
        relic = make()
        relic.save(models, name, list(SHADES))
        picture(relic).save(os.path.join(pictures, name+'.png'))
        print(name, relic.triangles(), 'triangles')
    colour_image(os.path.join(models, 'inks.png'), [*INKS.values(), *SHADES.values()])
