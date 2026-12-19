"""Builds the Architecture base plateau from Kayla's painted map: the octagon the Mainframe stands on is raised,
and the stairs painted on its west, south-west and south sides (where the three lanes arrive) become real steps.
Run: python3 tools/arch_plateau.py Assets/NeonStrike/Art/Map/ArchPlateau.json -- NeonStrikeSetup loads that file as-is (so this preview and the game
use the same numbers). World metres, x right / z up the painting (+z = Architecture side)."""
import json, math, sys

H = 1.2            # plateau top above the lanes
RISE = 0.2         # 6 risers: the rim + 5 painted stair lines
TREADS = 5
SPACING = 0.53     # painted line spacing (measured 0.50-0.56)
LIP = 0.06         # neon edge on top of each step...
BAND = 0.05        # ...wrapping down the riser
EDGE = 60.6        # map square (under the border wall)

# Rim = top edge of the painted stairs (traced on the painting with a 1 m grid)
RIM = [(40.17, 48.2), (40.17, 44.75), (45.0, 40.0), (48.8, 40.0)]
PANEL = (36.8, 40.17, 48.2, 50.3, 1.55)    # glowing console at the north end of the west stairs (x0,x1,z0,z1,top)
PILLAR = (48.8, 50.6, 36.6, 40.2, 1.9)     # glowing pillar at the east end of the south stairs
WALL_W = ((40.17, 48.2), (40.17, EDGE))    # plateau side facing west (dark frame), north of the console
WALL_S = ((48.8, 40.0), (EDGE, 40.0))      # plateau side facing south, east of the pillar

STONE = (184/255, 204/255, 220/255)        # the painted stairs' light colour
CYAN = (0.0, 0.94, 1.0)

def sub(a, b): return (a[0]-b[0], a[1]-b[1])
def add(a, b): return (a[0]+b[0], a[1]+b[1])
def mul(a, k): return (a[0]*k, a[1]*k)
def dot(a, b): return a[0]*b[0]+a[1]*b[1]
def norm(a):
    l = math.hypot(*a); return (a[0]/l, a[1]/l)

dirs = [norm(sub(RIM[i+1], RIM[i])) for i in range(len(RIM)-1)]
outs = [(d[1], -d[0]) for d in dirs]          # outward (away from the plateau)

def offset_line(d):
    """The rim pushed out by d metres, corners mitred like the painting's lines."""
    pts = [add(RIM[0], mul(outs[0], d))]
    for i in range(1, len(RIM)-1):
        n0, n1 = outs[i-1], outs[i]
        miter = mul(add(n0, n1), 1.0/(1.0+dot(n0, n1)))
        pts.append(add(RIM[i], mul(miter, d)))
    pts.append(add(RIM[-1], mul(outs[-1], d)))
    return pts

def paint_uv(x, z): return ((x+60)/120, (z+60)/120)

class M:
    def __init__(s): s.v, s.uv, s.col, s.tris = [], [], [], [[], []]
    def face(s, sm, n, pts, cols):
        """pts: 4 (x,y,z) corners round the edge; n: (x,y,z) facing."""
        i = len(s.v)
        for p, c in zip(pts, cols):
            s.v.append(p); s.uv.append(paint_uv(p[0], p[2])); s.col.append(c)
        a, b, c, d = pts
        ca = (c[0]-a[0], c[1]-a[1], c[2]-a[2]); db = (d[0]-b[0], d[1]-b[1], d[2]-b[2])
        cr = (ca[1]*db[2]-ca[2]*db[1], ca[2]*db[0]-ca[0]*db[2], ca[0]*db[1]-ca[1]*db[0])
        keep = cr[0]*n[0]+cr[1]*n[1]+cr[2]*n[2] > 0   # Unity: clockwise from the front = cross(c-a, d-b) toward viewer
        s.tris[sm] += [i, i+1, i+2, i, i+2, i+3] if keep else [i, i+2, i+1, i, i+3, i+2]
    def poly(s, sm, pts2, y, col, up=True):
        """Flat polygon (x, z) at height y, ear-clipped."""
        idx = list(range(len(pts2)))
        area = sum(pts2[i][0]*pts2[(i+1) % len(pts2)][1]-pts2[(i+1) % len(pts2)][0]*pts2[i][1] for i in idx)/2
        ccw = area > 0
        base = len(s.v)
        for p in pts2:
            s.v.append((p[0], y, p[1])); s.uv.append(paint_uv(*p)); s.col.append(col)
        def cross(o, a, b): return (a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
        tris = []
        while len(idx) > 3:
            for k in range(len(idx)):
                i0, i1, i2 = idx[k-1], idx[k], idx[(k+1) % len(idx)]
                a, b, c = pts2[i0], pts2[i1], pts2[i2]
                cv = cross(a, b, c)
                if (cv > 1e-9) != ccw: continue
                if any(j not in (i0, i1, i2) and inside(pts2[j], a, b, c) for j in idx): continue
                tris.append((i0, i1, i2)); idx.pop(k); break
            else:
                raise SystemExit('ear clipping failed')
        tris.append(tuple(idx))
        for t in tris:
            # facing up in Unity (clockwise seen from above): in x-z with z up, that is clockwise = negative area
            a, b, c = (pts2[i] for i in t)
            if (cross(a, b, c) > 0) == up: t = (t[0], t[2], t[1])
            s.tris[sm] += [base+t[0], base+t[1], base+t[2]]

def inside(p, a, b, c):
    def sgn(p1, p2, p3): return (p1[0]-p3[0])*(p2[1]-p3[1])-(p2[0]-p3[0])*(p1[1]-p3[1])
    d1, d2, d3 = sgn(p, a, b), sgn(p, b, c), sgn(p, c, a)
    neg = d1 < -1e-9 or d2 < -1e-9 or d3 < -1e-9
    pos = d1 > 1e-9 or d2 > 1e-9 or d3 > 1e-9
    return not (neg and pos)

def shade(c, k): return (c[0]*k, c[1]*k, c[2]*k, 1.0)
WHITE = (1.0, 1.0, 1.0, 1.0)

def build():
    look, walk = M(), M()
    PAINT, FLAT = 0, 1
    # ── plateau top (painting) ──
    plateau = [(WALL_W[1][0], WALL_W[1][1])] + RIM + [WALL_S[1], (EDGE, EDGE)]
    look.poly(PAINT, plateau, H, WHITE)
    # neon edge along the rim on the plateau top (just above it)
    rim_in = offset_line(-LIP)
    for i in range(len(RIM)-1):
        a, b = RIM[i], RIM[i+1]; ai, bi = rim_in[i], rim_in[i+1]
        y = H + 0.004
        look.face(FLAT, (0, 1, 0), [(ai[0], y, ai[1]), (bi[0], y, bi[1]), (b[0], y, b[1]), (a[0], y, a[1])], [CYAN+(1,)]*4)
    # ── steps ──
    lines = [offset_line(SPACING*k) for k in range(TREADS+1)]
    for k in range(TREADS+1):          # riser k at lines[k], from H-RISE*k down by RISE
        top, bot = H-RISE*k, H-RISE*(k+1)
        glow = 1.0 if k == 0 else 0.75
        neon = (CYAN[0]*glow, CYAN[1]*glow, CYAN[2]*glow, 1.0)
        L = lines[k]
        for i in range(len(L)-1):
            a, b = L[i], L[i+1]; n = outs[i]
            nn = (n[0], 0, n[1])
            look.face(FLAT, nn, [(a[0], top, a[1]), (b[0], top, b[1]), (b[0], top-BAND, b[1]), (a[0], top-BAND, a[1])], [neon]*4)
            look.face(FLAT, nn, [(a[0], top-BAND, a[1]), (b[0], top-BAND, b[1]), (b[0], bot, b[1]), (a[0], bot, a[1])],
                      [shade(STONE, 0.62), shade(STONE, 0.62), shade(STONE, 0.44), shade(STONE, 0.44)])
        if k == TREADS: break
        # tread k+1 from lines[k] (foot of the riser above: in shade) out to lines[k+1] (the nosing: lit, neon lip)
        y = bot
        inner, outer = lines[k], offset_line(SPACING*(k+1)-LIP)
        nose = lines[k+1]
        glow2 = 0.75
        neon2 = (CYAN[0]*glow2, CYAN[1]*glow2, CYAN[2]*glow2, 1.0)
        for i in range(len(inner)-1):
            a, b, c, d = inner[i], inner[i+1], outer[i+1], outer[i]
            look.face(FLAT, (0, 1, 0), [(a[0], y, a[1]), (b[0], y, b[1]), (c[0], y, c[1]), (d[0], y, d[1])],
                      [shade(STONE, 0.74), shade(STONE, 0.74), shade(STONE, 1.0), shade(STONE, 1.0)])
            e, f = nose[i+1], nose[i]
            look.face(FLAT, (0, 1, 0), [(d[0], y, d[1]), (c[0], y, c[1]), (e[0], y, e[1]), (f[0], y, f[1])], [neon2]*4)
    # ── plateau sides where there are no stairs (painted dark frame, in shade, neon cap) ──
    for (a, b), n in ((WALL_W, (-1, 0, 0)), (WALL_S, (0, 0, -1))):
        sa = (a[0]+n[0]*0.15, a[1]+n[2]*0.15); sb = (b[0]+n[0]*0.15, b[1]+n[2]*0.15)   # sample the frame just outside
        look.face(FLAT, n, [(a[0], H, a[1]), (b[0], H, b[1]), (b[0], H-BAND, b[1]), (a[0], H-BAND, a[1])], [CYAN+(1,)]*4)
        i = len(look.v)
        look.face(PAINT, n, [(a[0], H-BAND, a[1]), (b[0], H-BAND, b[1]), (b[0], 0, b[1]), (a[0], 0, a[1])],
                  [shade((1, 1, 1), 0.62)]*2 + [shade((1, 1, 1), 0.45)]*2)
        look.uv[i:i+4] = [paint_uv(*sa), paint_uv(*sb), paint_uv(*sb), paint_uv(*sa)]
    # ── console and pillar framing the stairs (their painted tops raised, sides in shade) ──
    for (x0, x1, z0, z1, top) in (PANEL, PILLAR):
        look.poly(PAINT, [(x0, z0), (x1, z0), (x1, z1), (x0, z1)], top, WHITE)
        sides = [((x0, z0), (x0, z1), (-1, 0, 0)), ((x1, z1), (x1, z0), (1, 0, 0)),
                 ((x0, z0), (x1, z0), (0, 0, -1)), ((x1, z1), (x0, z1), (0, 0, 1))]
        for a, b, n in sides:
            i = len(look.v)
            look.face(PAINT, n, [(a[0], top, a[1]), (b[0], top, b[1]), (b[0], 0, b[1]), (a[0], 0, a[1])],
                      [shade((1, 1, 1), 0.6)]*2 + [shade((1, 1, 1), 0.4)]*2)
            ia = (a[0]-n[0]*0.1, a[1]-n[2]*0.1); ib = (b[0]-n[0]*0.1, b[1]-n[2]*0.1)
            look.uv[i:i+4] = [paint_uv(*ia), paint_uv(*ib), paint_uv(*ib), paint_uv(*ia)]

    # ── walk surface: the plateau (stopping half a tread inside the rim) + one straight ramp per stair side ──
    start, end = -SPACING*0.5, SPACING*(TREADS+0.5)        # ramp passes through the middle of every tread
    q = offset_line(start)
    walk_poly = [(WALL_W[1][0], WALL_W[1][1]), WALL_W[0]] + q + [(RIM[-1][0], WALL_S[0][1]), WALL_S[1], (EDGE, EDGE)]
    walk.poly(0, walk_poly, H, WHITE)
    e = offset_line(end)
    for i in range(len(q)-1):
        a, b, c, d = q[i], q[i+1], e[i+1], e[i]
        walk.face(0, (0, 1, 0), [(a[0], H, a[1]), (b[0], H, b[1]), (c[0], 0, c[1]), (d[0], 0, d[1])], [WHITE]*4)

    # ── solid blocks: plateau sides without stairs, console, pillar (taller than they look so nobody climbs them) ──
    solids = [  # centre x, y, z, size x, y, z
        (WALL_W[0][0]-0.15, 1.2, (WALL_W[0][1]+WALL_W[1][1])/2, 0.3, 2.4, WALL_W[1][1]-WALL_W[0][1]),
        ((WALL_S[0][0]+WALL_S[1][0])/2, 1.2, WALL_S[0][1]-0.15, WALL_S[1][0]-WALL_S[0][0], 2.4, 0.3),
    ]
    for (x0, x1, z0, z1, top) in (PANEL, PILLAR):
        solids.append(((x0+x1)/2, 1.3, (z0+z1)/2, x1-x0, 2.6, z1-z0))

    def pack(m):
        return {"v": [round(c, 4) for p in m.v for c in p], "uv": [round(c, 5) for p in m.uv for c in p],
                "col": [round(c, 3) for p in m.col for c in p], "paint": m.tris[0], "flat": m.tris[1]}
    return {"height": H, "plateau": [round(c, 3) for p in plateau for c in p], "look": pack(look),
            "walk": pack(walk), "solids": [round(c, 3) for s in solids for c in s],
            "checks": {"top": [47.0, 47.0], "stairs": [40.17-SPACING*2.5, 46.5], "lane": [35.0, 46.0]}}

if __name__ == '__main__':
    data = build()
    out = sys.argv[1]
    json.dump(data, open(out, 'w'), separators=(',', ':'))
    print('look verts', len(data['look']['v'])//3, 'tris', (len(data['look']['paint'])+len(data['look']['flat']))//3,
          'walk verts', len(data['walk']['v'])//3, 'solids', len(data['solids'])//6)
