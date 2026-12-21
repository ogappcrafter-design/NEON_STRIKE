"""Turn Kayla's green-screen / black-background effect clips into NeonFX sprite sheets.

Each effect -> Resources/FX/<Name>/sheet.png (premultiplied RGBA grid, read left-to-right, top-to-bottom)
             + def.json (same format NeonFX.Def reads).

Modes (how the background comes out):
  opaque  cartoon shapes: keyed alpha, colours kept solid (smoke puffs, cartoon bolts, cartoon laser)
  add     pure light: alpha 0, colour = light only (energy bursts, lens flare, electric arcs)
  light   both: bright parts add light, dark parts cover what's behind (the portal's black hole)
usage: python3 -I tools/fx_from_clips.py Assets/NeonStrike/Resources/FX [NAME ...]   (clip paths in CLIPS)
"""
import json, os, subprocess, sys
import numpy as np
import cv2

UP = "/mnt/user-data/uploads/"
CLIPS = {
    "puff":   UP + "507b6b71-vecteezy_abstract-black-shapes-animate-on-green-screen-background_71098759.mp4",
    "portal": UP + "65a099ab-vecteezy_blue-energy-portal-black-hole-vortex-on-green-screen-loop_82468986.mp4",
    "nova":   UP + "907b023d-vecteezy_green-screen-special-effects-footage_76469370.mov",
    "laser":  UP + "907be59b-vecteezy_fire-laser-shot-cartoon-animation-cartoon-animation-with-a_41715473.mp4",
    "flare":  UP + "93f0c50e-vecteezy_green-screen-lens-flare-effects-overlay-with-realistic-light_73992633.mp4",
    "bolt":   UP + "a46ef635-vecteezy_lightning-cartoon-animation-cartoon-animation-with-a-green_41715470.mov",
    "arc":    UP + "vecteezy_dynamic-action-fx-electric-forcefield-energy-background-loop_2083458.mp4",
}

# name: clip, start s, duration s, sample fps, crop (x, y, w, h), cell (w, h), cols, play fps, loop, mode, size m, anchor, kind, notes
FX = {
    "SmokePuff":   dict(clip="puff",   t=1.27, d=1.0, fps=20, crop=(700, 0, 1780, 1440), cell=(380, 308), cols=5,
                        play=20, loop=False, mode="opaque", size=2.4, anchor="bottom", kind="flip", flat=0.24,
                        notes="cartoon smoke puff: deaths, vanishing, dashes"),
    "Portal":      dict(clip="portal", t=0.1, d=1.95, fps=20, crop=(414, 0, 1080, 1080), cell=(256, 256), cols=8,
                        play=20, loop=False, mode="light", size=3.0, anchor="center", kind="flip",
                        notes="flash that tears open into a black-hole portal: recall, respawn, teleports"),
    "NovaBurst":   dict(clip="nova",   t=0.45, d=4.8, fps=12.5, crop=(840, 0, 2160, 2160), cell=(256, 256), cols=8,
                        play=24, loop=False, mode="add", size=5.0, anchor="center", kind="flip", vignette=True,
                        notes="energy orb that bursts into streaking sparks: ultimates"),
    "FireLaser":   dict(clip="laser",  t=0.56, d=1.0, fps=24, crop=(180, 250, 1460, 640), cell=(480, 210), cols=4,
                        play=24, loop=False, mode="opaque", size=1.6, anchor="center", kind="beam",
                        notes="cartoon fire laser with a splash where it lands: played as a beam (caster -> target)"),
    "Flare":       dict(clip="flare",  t=1.68, d=0.04, fps=25, crop=(0, 540, 1080, 1080), cell=(512, 512), cols=1,
                        play=0, loop=False, mode="add", size=3.2, anchor="center", kind="burst", vignette=True, single=True,
                        notes="lens-flare star: ultimate casts, level up, big flashes"),
    "CartoonBolt": dict(clip="bolt",   t=0.0, d=1.083, fps=24, crop=(640, 0, 820, 860), cell=(320, 336), cols=6,
                        play=24, loop=True, mode="opaque", size=3.2, anchor="bottom", kind="flip",
                        notes="cartoon lightning striking down (loops as a storm)"),
    "ElectricArc": dict(clip="arc",    t=0.0, d=2.0, fps=12, crop=(0, 300, 3840, 1800), cell=(512, 240), cols=4,
                        play=12, loop=True, mode="add", size=1.4, anchor="center", kind="beam", black=True,
                        notes="red/blue electric arcs: tethers and the surging river, played as a beam"),
}


def frames(cfg):
    x, y, w, h = cfg["crop"]
    cw, ch = cfg["cell"]
    vf = f"fps={cfg['fps']},crop={w}:{h}:{x}:{y},scale={cw}:{ch}:flags=area"
    cmd = ["ffmpeg", "-v", "error", "-ss", str(cfg["t"]), "-t", str(cfg["d"]), "-i", CLIPS[cfg["clip"]],
           "-vf", vf, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"]
    raw = subprocess.run(cmd, capture_output=True, check=True).stdout
    fr = np.frombuffer(raw, np.uint8).reshape(-1, ch, cw, 3)
    if cfg.get("single"):
        fr = fr[:1]
    return fr


def bg_green(fr):
    """Background greenness from the frame borders across the clip."""
    b = np.concatenate([fr[:, :4].reshape(-1, 3), fr[:, -4:].reshape(-1, 3), fr[:, :, :4].reshape(-1, 3), fr[:, :, -4:].reshape(-1, 3)])
    b = b.astype(np.float32)
    g = b[:, 1] - np.maximum(b[:, 0], b[:, 2])
    return float(np.percentile(g, 75))


def key(f, gb, mode):
    f = f.astype(np.float32) / 255.0
    r, g, b = f[..., 0], f[..., 1], f[..., 2]
    green = g - np.maximum(r, b)
    gbn = gb / 255.0
    lo, hi = 0.10 * gbn, 0.80 * gbn
    a = 1.0 - np.clip((green - lo) / max(hi - lo, 1e-3), 0, 1)
    a[a < 0.04] = 0
    c = f.copy()
    c[..., 1] = np.minimum(g, np.maximum(r, b) + (0.0 if mode != "opaque" else 0.06))   # despill
    if mode == "opaque":
        return c * a[..., None], a
    if mode == "add":
        return c * a[..., None], np.zeros_like(a)
    # light: dark parts cover, bright parts add
    lum = c.max(axis=2)
    cover = a * np.clip(1.0 - lum * 1.6, 0, 1) ** 1.2
    return c * a[..., None], cover


def black_key(f):
    """Black background: everything is light; lift the noise floor off."""
    c = f.astype(np.float32) / 255.0
    c = np.clip((c - 0.035) / 0.965, 0, 1)
    return c, np.zeros(c.shape[:2], np.float32)


def vignette(h, w, inner=0.62):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2)
    return np.clip((1.0 - d) / (1.0 - inner), 0, 1) ** 1.5


def make(out_root, name):
    cfg = FX[name]
    fr = frames(cfg)
    n = len(fr)
    cw, ch = cfg["cell"]
    cols = cfg["cols"]
    rows = (n + cols - 1) // cols
    sheet = np.zeros((rows * ch, cols * cw, 4), np.float32)
    gb = None if cfg.get("black") else bg_green(fr)
    vig = vignette(ch, cw) if cfg.get("vignette") else None
    for i, f in enumerate(fr):
        rgb, a = black_key(f) if cfg.get("black") else key(f, gb, cfg["mode"])
        if cfg.get("flat") is not None:
            rgb = np.ones_like(rgb) * cfg["flat"] * a[..., None]          # even grey, so a tint colours the smoke
        if vig is not None:
            rgb = rgb * vig[..., None]; a = a * vig
        r, c = divmod(i, cols)
        sheet[r * ch:(r + 1) * ch, c * cw:(c + 1) * cw, :3] = rgb
        sheet[r * ch:(r + 1) * ch, c * cw:(c + 1) * cw, 3] = a
    d = os.path.join(out_root, name)
    os.makedirs(d, exist_ok=True)
    img = (np.clip(sheet, 0, 1) * 255 + 0.5).astype(np.uint8)
    cv2.imwrite(os.path.join(d, "sheet.png"), cv2.cvtColor(img, cv2.COLOR_RGBA2BGRA))
    kind = cfg["kind"]
    df = {
        "name": name, "kind": "burst" if kind == "burst" else "flip", "beam": kind == "beam",
        "blend": "add" if cfg["mode"] == "add" else "alpha",
        "cols": cols if kind != "burst" else 1, "rows": rows if kind != "burst" else 1, "frames": n if kind != "burst" else 1,
        "fps": cfg["play"], "loop": cfg["loop"], "size": cfg["size"], "aspect": round(cw / ch, 3),
        "anchor": cfg["anchor"], "notes": cfg["notes"],
    }
    with open(os.path.join(d, "def.json"), "w") as fh:
        json.dump(df, fh, indent=1)
    print(f"{name}: {n} frames, sheet {img.shape[1]}x{img.shape[0]}, bg greenness {gb}")


if __name__ == "__main__":
    out = sys.argv[1]
    for nm in sys.argv[2:] or FX:
        make(out, nm)
