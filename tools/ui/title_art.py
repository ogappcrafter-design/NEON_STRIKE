"""Prepares Kayla's title art (Dec 23) for the animated title screen.
usage: python3 title_art.py <art.jpg> <Resources/FrontEnd dir>
title_full.jpg  the art without the painted version line        title_mask.png  R purple STRIKE, G green STRIKE, B wet street, A neon in the lettering
title_side.jpg     dark blurred surround for wide screens          logo.png        the lettering cut out, for the menus"""
import sys, cv2, numpy as np
src, out = sys.argv[1], sys.argv[2]
im = cv2.imread(src); H, W = im.shape[:2]                      # 756 x 1344
gauss = lambda a, s: cv2.GaussianBlur(a, (0, 0), s)

# 1) the version line: patch it with the cobbles just above, blended, then fix the few letter ghosts
y0, y1, x0, x1 = 1300, 1336, 188, 568
band = im[y0:y1, x0:x1]; g = cv2.cvtColor(band, cv2.COLOR_BGR2GRAY).astype(np.float32)
txt = ((g - gauss(g, 9)) > 13).astype(np.uint8) * 255
txt = cv2.dilate(txt, np.ones((5, 5), np.uint8))
full = np.zeros((H, W), np.uint8); full[y0:y1, x0:x1] = txt
clean = cv2.inpaint(im, full, 4, cv2.INPAINT_TELEA)
rng = np.random.default_rng(3); grain = gauss(rng.normal(0, 1, (H, W)).astype(np.float32), 0.8) * 9
soft = gauss((full > 0).astype(np.float32), 1.2)[..., None]
clean = np.clip(clean + grain[..., None] * soft, 0, 255).astype(np.uint8)
cv2.imwrite(f"{out}/title_full.jpg", clean, [cv2.IMWRITE_JPEG_QUALITY, 95])

# 2) masks
hsv = cv2.cvtColor(clean, cv2.COLOR_BGR2HSV); h, s, v = [hsv[..., i].astype(np.float32) for i in range(3)]
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
street = (yy > 905).astype(np.float32)
keep = np.ones((H, W), np.float32)
for a, b, c, d in ((36, 770, 232, 1002), (222, 1165, 534, 1262), (600, 690, 720, 1000), (425, 740, 520, 930), (250, 720, 340, 968)):   # skater, button, people
    keep[b:d, a:c] = 0
def cans(m):
    for c, r in (((158, 1100), (46, 30)), ((625, 1142), (50, 30))): cv2.ellipse(m, c, r, 0, 0, 360, 0, -1)
    return m
sm = lambda a, lo, hi: np.clip((a - lo) / (hi - lo), 0, 1)
purple = ((h > 118) & (h < 164)) * sm(s, 42, 95) * sm(v, 42, 110) * street * keep
green = ((h > 30) & (h < 78)) * sm(s, 60, 120) * sm(v, 40, 105) * street * keep
tidy = lambda m: gauss(cans((m * 255).astype(np.uint8)).astype(np.float32), 1.3)
purple, green = tidy(purple), tidy(green)
# wet street: the road, more where it is already shiny; nothing on the people, the button or the walls
road = np.zeros((H, W), np.uint8)
cv2.fillPoly(road, [np.array([(345, 830), (430, 830), (560, 905), (756, 1065), (756, 1344), (0, 1344), (0, 1085), (215, 925)], np.int32)], 255)
wet = gauss(road.astype(np.float32), 14) * (0.35 + 0.65 * sm(gauss(v, 3), 25, 90)) * gauss(keep, 5)
# neon inside the lettering
let = np.zeros((H, W), np.float32); let[95:405, 80:680] = 1
seam = ((h > 120) & (h < 165)) * sm(s, 70, 130) * sm(v, 165, 235) * let
seam = gauss((seam * 255).astype(np.float32), 0.9)
cv2.imwrite(f"{out}/title_mask.png", np.clip(np.dstack([wet, green, purple, seam]), 0, 255).astype(np.uint8))

# 3) the surround on wide screens: the alley walls carry on past the edge of the art (mirrored at the seam), falling out of
#    focus and into the dark. Covers a screen up to 2.4 times as wide as it is tall
people = np.zeros((H, W), np.uint8)
for a0, b0, c0, d0 in ((22, 745, 238, 1012), (590, 672, 730, 1005)): people[b0:d0, a0:c0] = 255
small = cv2.resize(clean, (W // 4, H // 4), interpolation=cv2.INTER_AREA)
empty = cv2.resize(cv2.inpaint(small, cv2.resize(people, (W // 4, H // 4), interpolation=cv2.INTER_NEAREST), 6, cv2.INPAINT_TELEA), (W, H), interpolation=cv2.INTER_CUBIC)
pm = gauss((people > 0).astype(np.float32), 10)[..., None]; plain = clean * (1 - pm) + empty * pm
BH = 1024; BW = int(BH * 2.4); k = BH / H; base = cv2.resize(plain.astype(np.float32), (int(round(W * k)), BH), interpolation=cv2.INTER_AREA); bw = base.shape[1]
xs = np.arange(BW) - (BW - bw) / 2; per = np.mod(xs, 2 * bw); ix = np.where(per < bw, per, 2 * bw - 1 - per).astype(int)
wide = base[:, ix]; d = np.maximum(np.maximum(-xs, xs - bw), 0) / BH                                  # distance past the art, in screen heights
stack = [(0.0, wide)] + [(s_, gauss(wide, s_)) for s_ in (3, 8, 18, 34)]; want = np.clip(d * 210, 0, 34); bg = np.zeros_like(wide)
for (s0, A), (s1, B) in zip(stack, stack[1:]):
    f = np.clip((want - s0) / (s1 - s0), 0, 1)[None, :, None]; sel = ((want >= s0) & (want <= s1))[None, :, None]; bg = np.where(sel, A * (1 - f) + B * f, bg)
bg *= (0.92 - 0.50 * np.clip(d / 0.62, 0, 1) ** 0.8)[None, :, None]
cv2.imwrite(f"{out}/title_side.jpg", np.clip(bg, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 92])

# 4) the lettering cut out for the menus
X0, Y0, X1, Y1 = 78, 98, 678, 408; crop = clean[Y0:Y1, X0:X1]
ch, cs, cv = [cv2.cvtColor(crop, cv2.COLOR_BGR2HSV)[..., i].astype(np.float32) for i in range(3)]
m = np.full(crop.shape[:2], cv2.GC_PR_BGD, np.uint8)
warm = ((ch > 120) | (ch < 16)) & (cs > 38) & (cv > 62)
m[cv2.morphologyEx(warm.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)) > 0] = cv2.GC_PR_FGD
m[cv2.erode(warm.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0] = cv2.GC_FGD
m[:8] = m[-4:] = cv2.GC_BGD; m[:, :5] = m[:, -5:] = cv2.GC_BGD
m[:120, :70] = cv2.GC_BGD; m[:118, 522:] = cv2.GC_BGD
cv2.grabCut(crop, m, None, np.zeros((1, 65)), np.zeros((1, 65)), 6, cv2.GC_INIT_WITH_MASK)
fg = ((m == 1) | (m == 3)).astype(np.uint8)
n, lab, st, _ = cv2.connectedComponentsWithStats(fg); fg = np.isin(lab, [i for i in range(1, n) if st[i, 4] > 500]).astype(np.uint8)
inv = 1 - fg; n, lab, st, _ = cv2.connectedComponentsWithStats(inv)      # fill pinholes, keep the letters' real openings
for i in range(1, n):
    if st[i, 4] < 60: fg[lab == i] = 1
S = 2; crop2 = cv2.resize(crop, None, fx=S, fy=S, interpolation=cv2.INTER_LANCZOS4)
a = gauss(cv2.resize(fg.astype(np.float32), None, fx=S, fy=S, interpolation=cv2.INTER_CUBIC), 1.4); a = np.clip((a - 0.35) / 0.4, 0, 1)
lift = np.clip(crop2.astype(np.float32) / 255, 0, 1) ** 0.72                                       # the menus are near-black: lift it so it reads small
gray = lift.mean(-1, keepdims=True); lift = np.clip(gray + (lift - gray) * 1.35, 0, 1) * 255
halo = np.clip(gauss(a, 11) * 0.95, 0, 1) * 0.60; al = np.maximum(a, halo)
glow = np.array([215, 60, 140], np.float32)                                                        # bruised purple (BGR)
rgb = lift * a[..., None] + glow * (al - a).clip(0)[..., None]
cv2.imwrite(f"{out}/logo.png", np.dstack([np.clip(rgb / np.maximum(al, 1e-3)[..., None], 0, 255), al * 255]).astype(np.uint8))
print("purple", (purple > 60).mean(), "green", (green > 60).mean(), "seam", (seam > 60).mean())
