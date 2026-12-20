"""Raised sidewalks: the city blocks painted on Kayla's map (traced by flood.py + polys2.py into blocks.json)
become 0.35 m curbs. Writes Art/Map/CityBlocks.json for NeonStrikeSetup:
  look  - block tops (wearing the painting), curb faces (the painted curb colour, in shade) and a soft contact
          shadow on the street along every curb (multiply-blended, submesh 'shadow')
  walk  - what heroes and minions stand on: each top, plus a 0.7 m bevel over the curb so nobody pops up a step
  areaXZ/areaStart/areaHeight - the block outlines, so props, camps and spawns can sit on them."""
import json, sys, numpy as np, mapbox_earcut as earcut
from shapely.geometry import Polygon, box
from shapely.ops import unary_union
H = 0.35; BEVEL = 0.35; SHADOW = 0.75; EDGE = 60.6
src, out = sys.argv[1], sys.argv[2]
B = json.load(open(src))
polys = []
for name, lst in B.items():
    g = unary_union([Polygon(p) for p in lst])
    if name == 'B':   # the west column runs off the map edge; its rooftop outlines there aren't street
        g = unary_union([g, box(-EDGE, -5.4, -56.8, 54.2)]).buffer(0.5, join_style=1).buffer(-0.5, join_style=1)
    g = g.intersection(box(-EDGE, -EDGE, EDGE, EDGE))
    polys += [g] if g.geom_type == 'Polygon' else [x for x in g.geoms if x.geom_type == 'Polygon']
polys = [p.simplify(0.03) for p in polys if p.area > 3]
def snap(p):
    """Blocks that run off the map: put their outline exactly on the border (no curb or ramp there)."""
    def s(c):
        x, z = c
        if abs(x) > EDGE - 0.35: x = EDGE if x > 0 else -EDGE
        if abs(z) > EDGE - 0.35: z = EDGE if z > 0 else -EDGE
        return (x, z)
    q = Polygon([s(c) for c in p.exterior.coords]).buffer(0)
    if q.geom_type != 'Polygon': q = max(q.geoms, key=lambda g: g.area)
    return q.simplify(0.01)
polys = [snap(p) for p in polys]
def uv(x, z): return ((x+60)/120, (z+60)/120)
def on_edge(x, z): return abs(x) >= EDGE-0.05 or abs(z) >= EDGE-0.05
class M:
    def __init__(s): s.v, s.uv, s.col = [], [], []; s.tris = {'paint': [], 'flat': [], 'shadow': []}
    def vert(s, x, y, z, c, u=None):
        s.v.append((x, y, z)); s.uv.append(u or uv(x, z)); s.col.append(c); return len(s.v)-1
    def fill(s, sm, rings, ys, cols):
        """Triangulate a polygon with holes (rings[0] outer); ys/cols per ring. Faces up."""
        flat = np.array([pt for r in rings for pt in r], dtype=np.float64)
        ends = np.cumsum([len(r) for r in rings]).astype(np.uint32)
        idx = earcut.triangulate_float64(flat, ends).reshape(-1, 3)
        base = []
        for r, y, c in zip(rings, ys, cols):
            for (x, z) in r: base.append(s.vert(x, y, z, c))
        for a, b, c in idx:
            A, Bp, C = flat[a], flat[b], flat[c]
            cross = (Bp[0]-A[0])*(C[1]-A[1])-(Bp[1]-A[1])*(C[0]-A[0])
            if cross > 0: b, c = c, b      # clockwise seen from above = facing up in Unity
            s.tris[sm] += [base[a], base[b], base[c]]
    def quad(s, sm, pts, cols, uvs=None, n=None):
        i = [s.vert(*p, c, (uvs[k] if uvs else None)) for k, (p, c) in enumerate(zip(pts, cols))]
        a, b, c, d = [np.array(p) for p in pts]
        cr = np.cross(c-a, d-b)
        if n is not None and np.dot(cr, n) <= 0: s.tris[sm] += [i[0], i[2], i[1], i[0], i[3], i[2]]
        else: s.tris[sm] += [i[0], i[1], i[2], i[0], i[2], i[3]]
W = (1, 1, 1, 1)

import shapely, triangle as tr
MAPBOX = box(-EDGE, -EDGE, EDGE, EDGE)
def walk_block(p):
    curb = p.boundary.difference(MAPBOX.exterior.buffer(0.05))
    inner = p.buffer(-BEVEL, join_style=1, quad_segs=6)
    region = p.buffer(BEVEL, join_style=1, quad_segs=6).intersection(MAPBOX)
    for reg in ([region] if region.geom_type == 'Polygon' else [g for g in region.geoms if g.geom_type == 'Polygon']):
        verts, segs = [], []
        def add_ring(coords):
            c = list(coords)[:-1]; i0 = len(verts)
            verts.extend(c); segs.extend([(i0+k, i0+(k+1) % len(c)) for k in range(len(c))])
        add_ring(reg.exterior.coords)
        for h in reg.interiors: add_ring(h.coords)
        ins = inner.intersection(reg)
        ins = [ins] if ins.geom_type == 'Polygon' else [g for g in getattr(ins, 'geoms', []) if g.geom_type == 'Polygon']
        ins = [g for g in ins if g.area > 0.05]
        regions = []
        for g in ins:
            g = g.simplify(0.02)
            add_ring(g.exterior.coords)
            for h in g.interiors: add_ring(h.coords)
            q = g.representative_point(); regions.append([q.x, q.y, 1, 40.0])   # the flat top: big triangles
        band = reg.difference(unary_union(ins)) if ins else reg
        for g in ([band] if band.geom_type == 'Polygon' else [x for x in getattr(band, 'geoms', []) if x.geom_type == 'Polygon']):
            if g.area < 1e-3: continue
            q = g.representative_point(); regions.append([q.x, q.y, 2, 0.18])  # the ramp: small, well-shaped
        A = {'vertices': np.array(verts), 'segments': np.array(segs), 'regions': np.array(regions)}
        holes = [list(h.representative_point().coords)[0] for h in [Polygon(r) for r in reg.interiors]]
        if holes: A['holes'] = np.array(holes)
        T = tr.triangulate(A, 'pq30aA')
        V, F = T['vertices'], T['triangles']
        pts = shapely.points(V[:, 0], V[:, 1])
        d = shapely.distance(curb, pts) if not curb.is_empty else np.full(len(V), 9.0)
        sd = np.where(shapely.contains(p.buffer(1e-6), pts), -d, d)
        y = H * np.clip((BEVEL - sd) / (2 * BEVEL), 0, 1)
        base = [walk.vert(V[k, 0], float(y[k]), V[k, 1], W) for k in range(len(V))]
        for a, b, c in F:
            A2, B2, C2 = V[a], V[b], V[c]
            cross = (B2[0]-A2[0])*(C2[1]-A2[1])-(B2[1]-A2[1])*(C2[0]-A2[0])
            if cross > 0: b, c = c, b
            walk.tris['paint'] += [base[a], base[b], base[c]]
look, walk = M(), M()
def ring(p): return [tuple(c) for c in list(p.exterior.coords)[:-1]]
for p in polys:
    if not p.exterior.is_ccw: p = Polygon(list(p.exterior.coords)[::-1])
    R = ring(p)
    look.fill('paint', [R], [H], [W])
    n = len(R)
    for i in range(n):
        (x0, z0), (x1, z1) = R[i], R[(i+1) % n]
        if on_edge(x0, z0) and on_edge(x1, z1): continue
        d = np.array([x1-x0, z1-z0]); L = np.linalg.norm(d)
        if L < 1e-4: continue
        nrm = np.array([d[1], -d[0]])/L          # outward for a counter-clockwise ring
        su0 = uv(x0 + nrm[0]*0.06, z0 + nrm[1]*0.06); su1 = uv(x1 + nrm[0]*0.06, z1 + nrm[1]*0.06)
        top, bot = (0.78, 0.78, 0.8, 1), (0.5, 0.5, 0.54, 1)
        look.quad('paint', [(x0, H, z0), (x1, H, z1), (x1, 0, z1), (x0, 0, z0)], [top, top, bot, bot],
                  uvs=[su0, su1, su1, su0], n=np.array([nrm[0], 0, nrm[1]]))
    # contact shadow on the street (multiply: 0.55 at the curb fading to 1)
    outer = p.buffer(SHADOW, join_style=1, quad_segs=4).simplify(0.03)
    for g in ([outer] if outer.geom_type == 'Polygon' else outer.geoms):
        Ro = ring(g if g.exterior.is_ccw else Polygon(list(g.exterior.coords)[::-1]))
        look.fill('shadow', [Ro, R[::-1]], [0.03, 0.03], [W, (0.55, 0.55, 0.58, 1)])
    # walk: the top, plus a smooth ramp over the curb (street level 0.35 m out from it, full height 0.35 m in).
    # One quality triangulation per block (no slivers), heights from the distance to the curb line; edges that run
    # along the map border have no curb, so they don't pull the top down.
    walk_block(p)
def pack(m):
    return {"v": [round(c, 4) for p in m.v for c in p], "uv": [round(c, 5) for p in m.uv for c in p],
            "col": [round(c, 3) for p in m.col for c in p], "paint": m.tris['paint'], "flat": m.tris['flat'], "shadow": m.tris['shadow']}
areaXZ, areaStart, areaH = [], [], []
for p in polys:
    areaStart.append(len(areaXZ)//2)
    for x, z in ring(p): areaXZ += [round(x, 3), round(z, 3)]
    areaH.append(H)
json.dump({"height": H, "look": pack(look), "walk": pack(walk), "areaXZ": areaXZ, "areaStart": areaStart, "areaHeight": areaH},
          open(out, 'w'), separators=(',', ':'))
print('blocks', len(polys), 'look verts', len(look.v), 'tris', sum(len(t) for t in look.tris.values())//3, 'walk verts', len(walk.v), 'tris', len(walk.tris['paint'])//3)
