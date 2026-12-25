"""WE WHO REMAIN app icon (Kayla, Dec 21): white background, big dark-blue "STRIKE" in jagged lightning-bolt
lettering with a neon-green border, inside a 3D rounded frame that runs dark blue into dark purple.

Letters are drawn here as polygons (original lettering, no font): zigzag strokes, every terminal cut to a point,
and the I is a full lightning bolt that breaks above and below the word.

Outputs (1024 px): icon.png (full square), icon_adaptive_bg.png (white), icon_adaptive_fg.png (frame + word,
sized to Android's adaptive safe zone), and icon_play_512.png for the Play Console listing.
"""
import math, sys
import numpy as np
import cairocffi as cairo
from PIL import Image, ImageFilter
from shapely.geometry import Polygon, box
from shapely.ops import unary_union
from shapely import affinity

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
SS = 2                      # supersampling
N = 1024 * SS

# ── Lettering (units: cap height 100, y up, baseline 0) ─────────────────────────
def P(*pts): return Polygon(pts)

def letter_S():
    return P((10,100),(64,100),(82,94),(66,77),(27,77),(25,70),(60,57),(66,49),(66,10),(56,0),
             (-14,5),(0,23),(39,23),(41,30),(6,43),(0,51),(0,90))

def letter_T():
    return P((-12,90),(2,100),(70,100),(84,90),(70,77),(48,77),(48,12),(36,-8),(24,12),(24,77),(2,77))

def letter_R():
    stem = P((0,0),(0,92),(8,100),(24,100),(24,0))
    bowl = P((0,100),(54,100),(68,87),(68,60),(56,46),(0,46))
    counter = P((24,79),(42,79),(44,77),(44,66),(42,64),(24,64))
    leg = P((26,46),(52,46),(72,12),(84,-6),(56,0))
    return unary_union([stem, bowl, leg]).difference(counter)

def letter_I():          # the lightning bolt
    return P((20,114),(48,114),(34,64),(52,64),(4,-20),(14,40),(-2,40))

def letter_K():
    stem = P((0,0),(0,92),(8,100),(24,100),(24,0))
    arm = P((18,44),(62,86),(84,108),(48,100),(18,70))
    leg = P((26,50),(46,58),(72,14),(84,-6),(54,0),(30,38))
    return unary_union([stem, arm, leg])

def letter_E():
    stem = P((0,0),(0,92),(8,100),(24,100),(24,0))
    top = P((0,100),(64,100),(78,92),(64,78),(0,78))
    mid = P((0,61),(50,61),(62,50),(50,39),(0,39))
    bot = P((0,22),(66,22),(80,10),(66,0),(0,0))
    return unary_union([stem, top, mid, bot])

def word():
    glyphs = [letter_S(), letter_T(), letter_R(), letter_I(), letter_K(), letter_E()]
    gap = 9
    x = 0.0; parts = []
    for g in glyphs:
        minx, _, maxx, _ = g.bounds
        parts.append(affinity.translate(g, x - minx, 0))
        x += (maxx - minx) + gap
    w = unary_union(parts)
    w = affinity.scale(w, xfact=1.0, yfact=1.5, origin=(0, 0))   # tall, condensed letters: bigger on a phone
    return affinity.skew(w, xs=12, origin=(0, 0))     # forward lean: motion

# ── Frame: rounded-square tube, lit like a 3D pipe ───────────────────────────────
def frame_layer(size, inset, tube, radius):
    """RGBA float arrays for a rounded-square tube. inset = distance from canvas edge to the tube's outer edge."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5
    c = size / 2.0
    half_c = c - inset - tube / 2.0                   # centre line half-size
    rc = radius - tube / 2.0
    px, py = np.abs(xx - c), np.abs(yy - c)
    qx, qy = px - (half_c - rc), py - (half_c - rc)
    outside = np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2)
    sdf = outside + np.minimum(np.maximum(qx, qy), 0) - rc          # signed distance to the centre line
    # outward direction (gradient of the sdf)
    gx = np.where(qx > 0, np.maximum(qx, 0), 0.0); gy = np.where(qy > 0, np.maximum(qy, 0), 0.0)
    flat = (qx <= 0) & (qy <= 0)
    gx = np.where(flat, (qx > qy).astype(np.float32), gx); gy = np.where(flat, (qy >= qx).astype(np.float32), gy)
    gl = np.sqrt(gx * gx + gy * gy) + 1e-6
    gx, gy = gx / gl * np.sign(xx - c), gy / gl * np.sign(yy - c)

    u = np.clip(sdf / (tube / 2.0), -1.0, 1.0)                     # -1 inner edge .. +1 outer edge
    z = np.sqrt(np.clip(1.0 - u * u, 0.0, 1.0))
    nx, ny, nz = gx * u, gy * u, z                                  # tube surface normal (y down)
    L = np.array([-0.55, -0.62, 0.56]); L /= np.linalg.norm(L)
    lam = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1)
    H = L + np.array([0, 0, 1.0]); H /= np.linalg.norm(H)
    spec = np.clip(nx * H[0] + ny * H[1] + nz * H[2], 0, 1) ** 38
    rim = (1 - z) ** 3                                               # faint edge light

    # dark blue on one half, blending into dark purple on the other (diagonal, top-left -> bottom-right)
    t = ((xx - c) + (yy - c)) / (2 * c)                              # -1 .. 1
    t = np.clip((t + 0.28) / 0.56, 0, 1); t = t * t * (3 - 2 * t)
    blue = np.array([0.055, 0.12, 0.47]); purple = np.array([0.26, 0.06, 0.42])
    base = blue[None, None, :] * (1 - t[..., None]) + purple[None, None, :] * t[..., None]
    shade = 0.28 + 0.95 * lam
    col = base * shade[..., None] + spec[..., None] * np.array([0.85, 0.9, 1.0]) * 0.9 + rim[..., None] * base * 0.6
    col = np.clip(col, 0, 1)
    cover = np.clip((tube / 2.0 - np.abs(sdf)) + 0.5, 0, 1)        # 1-px antialiased edge (at SS scale)
    return col, cover, sdf

def render(size, inset, tube, radius, word_width_frac, white_bg=True, frame=True, word_scale=1.0):
    img = np.ones((size, size, 3), np.float32) if white_bg else np.zeros((size, size, 3), np.float32)
    alpha = np.ones((size, size), np.float32) if white_bg else np.zeros((size, size), np.float32)
    c = size / 2.0

    if frame:
        col, cover, sdf = frame_layer(size, inset, tube, radius)
        # soft contact shadow on the white just inside the frame (sells the depth)
        inner = -sdf - tube / 2.0
        ao = np.exp(-np.clip(inner, 0, None) / (size * 0.018)) * (inner > 0) * 0.16
        img = img * (1 - ao[..., None]) + np.array([0.10, 0.08, 0.25]) * ao[..., None]
        outer_sh = sdf - tube / 2.0
        sh = np.exp(-np.clip(outer_sh, 0, None) / (size * 0.008)) * (outer_sh > 0) * 0.22
        img = img * (1 - sh[..., None]) + np.array([0.08, 0.06, 0.2]) * sh[..., None]
        alpha = np.maximum(alpha, sh * (0 if white_bg else 1))
        img = img * (1 - cover[..., None]) + col * cover[..., None]
        alpha = np.maximum(alpha, cover)

    # ── word ─────────────────────────────────────────────────────────────────────
    w = word()
    minx, miny, maxx, maxy = w.bounds
    target_w = size * word_width_frac * word_scale
    s = target_w / (maxx - minx)
    cap_mid = 50.0 * 1.5
    ox = c - (minx + maxx) / 2 * s
    oy = c + cap_mid * s                                   # put the cap-height middle on the centre (y flips)

    def path(ctx, geom, grow=0.0, round_join=False):
        # Green layers keep sharp mitred points (bolt tips); the navy keyline and shadow use round joins so they
        # never poke out past the green at the sharpest tips
        g = (geom.buffer(grow / s, join_style=1 if round_join else 2, mitre_limit=6.0, quad_segs=12) if grow else geom)
        polys = [g] if g.geom_type == "Polygon" else list(g.geoms)
        for p in polys:
            for ring in [p.exterior] + list(p.interiors):
                pts = list(ring.coords)
                ctx.move_to(ox + pts[0][0] * s, oy - pts[0][1] * s)
                for x, y in pts[1:]: ctx.line_to(ox + x * s, oy - y * s)
                ctx.close_path()

    def layer(draw):
        surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, size, size)
        ctx = cairo.Context(surf); ctx.set_fill_rule(cairo.FILL_RULE_EVEN_ODD)
        draw(ctx)
        a = np.frombuffer(surf.get_data(), np.uint8).reshape(size, size, 4).astype(np.float32) / 255.0
        return a[..., [2, 1, 0]], a[..., 3]                # premultiplied BGRA -> RGB, A

    def over(rgb, a):
        nonlocal img, alpha
        img = rgb + img * (1 - a[..., None]); alpha = a + alpha * (1 - a)

    green = (0.22, 1.0, 0.08)
    # 1. drop shadow under the word
    sh_rgb, sh_a = layer(lambda ctx: (path(ctx, w, 12.5 * size / 1024, True), ctx.set_source_rgba(0.04, 0.03, 0.15, 1), ctx.fill()))
    shadow = Image.fromarray((sh_a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(size * 0.012))
    sa = np.asarray(shadow).astype(np.float32) / 255.0
    sa = np.roll(np.roll(sa, int(size * 0.010), 0), int(size * 0.006), 1) * 0.45
    over(np.zeros_like(img) + np.array([0.05, 0.04, 0.18]) * sa[..., None], sa)
    # 2. neon green glow
    gl_rgb, gl_a = layer(lambda ctx: (path(ctx, w, 9.0 * size / 1024), ctx.set_source_rgba(*green, 1), ctx.fill()))
    glow = Image.fromarray((gl_a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(size * 0.016))
    ga = np.asarray(glow).astype(np.float32) / 255.0 * 0.55
    over(np.array(green)[None, None, :] * ga[..., None], ga)
    # 3. dark navy keyline outside the green (keeps neon green readable on white)
    over(*layer(lambda ctx: (path(ctx, w, 12.5 * size / 1024, True), ctx.set_source_rgba(0.02, 0.05, 0.22, 1), ctx.fill())))
    # 4. neon green border
    over(*layer(lambda ctx: (path(ctx, w, 9.0 * size / 1024), ctx.set_source_rgba(*green, 1), ctx.fill())))
    # 5. thin bright core line on the green (the "neon tube" hot centre)
    def core(ctx):
        path(ctx, w, 5.5 * size / 1024); ctx.set_source_rgba(0.78, 1.0, 0.62, 1); ctx.fill()
    over(*layer(core))
    # 6. dark green inner edge between border and fill
    over(*layer(lambda ctx: (path(ctx, w, 2.2 * size / 1024), ctx.set_source_rgba(0.02, 0.30, 0.05, 1), ctx.fill())))
    # 7. dark blue fill, lit from the top for depth
    def fill(ctx):
        path(ctx, w)
        top_y, bot_y = oy - 170 * s, oy + 30 * s
        g = cairo.LinearGradient(0, top_y, 0, bot_y)
        g.add_color_stop_rgb(0.00, 0.20, 0.36, 0.92)
        g.add_color_stop_rgb(0.42, 0.08, 0.17, 0.62)
        g.add_color_stop_rgb(1.00, 0.03, 0.07, 0.33)
        ctx.set_source(g); ctx.fill()
    over(*layer(fill))
    # 8. glassy highlight on the upper part of every letter
    def gloss(ctx):
        ctx.save()
        path(ctx, w.buffer(-3.2, join_style=2))
        ctx.clip()
        ctx.rectangle(0, oy - 180 * s, size, 88 * s)
        g = cairo.LinearGradient(0, oy - 180 * s, 0, oy - 92 * s)
        g.add_color_stop_rgba(0, 1, 1, 1, 0.42); g.add_color_stop_rgba(1, 1, 1, 1, 0.0)
        ctx.set_source(g); ctx.fill(); ctx.restore()
    over(*layer(gloss))

    rgba = np.concatenate([np.clip(img, 0, 1), alpha[..., None]], axis=2) if not white_bg else np.clip(img, 0, 1)
    return rgba

def save(arr, path, out_size):
    if arr.shape[2] == 4:
        a = arr[..., 3:4]
        rgb = np.where(a > 1e-4, arr[..., :3] / np.maximum(a, 1e-4), 0)
        im = Image.fromarray((np.concatenate([np.clip(rgb, 0, 1), a], 2) * 255 + 0.5).astype(np.uint8), "RGBA")
    else:
        im = Image.fromarray((arr * 255 + 0.5).astype(np.uint8), "RGB")
    im.resize((out_size, out_size), Image.LANCZOS).save(path)

if __name__ == "__main__":
    # Full square icon: frame hugs the edge
    full = render(N, inset=N * 0.028, tube=N * 0.076, radius=N * 0.22, word_width_frac=0.73)
    save(full, f"{OUT}/icon.png", 1024)
    save(full, f"{OUT}/icon_play_512.png", 512)
    # Adaptive: white background layer; the frame + word shrunk into the 72 dp visible area (circle-safe)
    # Android masks adaptive icons to the centre 72/108 (66.7%): a circle on Pixels, a squircle on Samsung.
    # The rounded frame's corners must fit inside that circle: farthest point = 0.616 x frame size, so <= 0.54.
    k = 0.54
    fg = render(N, inset=N * (1 - k) / 2 + N * 0.028 * k, tube=N * 0.076 * k, radius=N * 0.22 * k,
                word_width_frac=0.73 * k, white_bg=False)
    save(fg, f"{OUT}/icon_adaptive_fg.png", 1024)
    Image.new("RGB", (1024, 1024), (255, 255, 255)).save(f"{OUT}/icon_adaptive_bg.png")
    # Round icon (Android 7.1 launchers): the adaptive look, white disc, scaled up to fill the circle
    fgi = Image.open(f"{OUT}/icon_adaptive_fg.png")
    disc = Image.new("RGBA", (1024, 1024), (255, 255, 255, 255)); disc.alpha_composite(fgi)
    r = 1024 * 0.667 / 2
    disc = disc.crop((int(512 - r), int(512 - r), int(512 + r), int(512 + r))).resize((1024, 1024), Image.LANCZOS)
    from PIL import ImageDraw
    m = Image.new("L", (4096, 4096), 0); ImageDraw.Draw(m).ellipse((0, 0, 4095, 4095), fill=255)
    disc.putalpha(m.resize((1024, 1024), Image.LANCZOS)); disc.save(f"{OUT}/icon_round.png")
    print("ok")
