"""Kayla's sci-fi UI kit (Ultra-Knight, free for commercial use) -> tintable white sprites for We Who Remain.
Colour comes from Image.color in game, so each piece is turned into brightness (max channel), normalised."""
import sys, os
from PIL import Image
import numpy as np
K = sys.argv[1]; OUT = sys.argv[2]; os.makedirs(OUT, exist_ok=True)

def tintable(src, name, size=None, gamma=1.0, boost=1.0):
    im = Image.open(os.path.join(K, src)).convert('RGBA')
    if size: im = im.resize(size, Image.LANCZOS)
    a = np.array(im).astype(np.float32) / 255
    v = a[..., :3].max(-1)
    m = np.percentile(v[a[..., 3] > 0.5], 99.5) if (a[..., 3] > 0.5).any() else 1
    v = np.clip((v / max(m, 1e-3)) ** gamma * boost, 0, 1)
    out = np.dstack([v, v, v, a[..., 3]])
    Image.fromarray((out * 255).astype(np.uint8)).save(os.path.join(OUT, name + '.png'))
    return out

def copy(src, name, size=None):
    im = Image.open(os.path.join(K, src)).convert('RGBA')
    if size: im.thumbnail(size, Image.LANCZOS)
    im.save(os.path.join(OUT, name + '.png'))

tintable('buttons/buttons without icons/variation2/normal1.png', 'Slant', gamma=0.85)
r = tintable('buttons/buttons without icons/variation1/blue-normal.png', 'RoundAll', gamma=0.8)
# split the round button into its disc (tinted deep in game) and its bright ring + glow (tinted full)
H, W = r.shape[:2]; yy, xx = np.mgrid[0:H, 0:W]; rad = np.hypot(xx - W / 2 + 0.5, yy - H / 2 + 0.5)
ring_in = 77.5                      # the ring's inner edge in the 256 px art
disc = r.copy(); disc[..., 3] *= np.clip(ring_in + 0.5 - rad, 0, 1)
v = disc[..., 0]; vm = v[disc[..., 3] > 0.5].max(); disc[..., :3] = np.clip(v / vm, 0, 1)[..., None]
ring = r.copy(); ring[..., 3] *= np.clip(rad - ring_in + 0.5, 0, 1)
ring[..., :3] = 1.0; ring[..., 3] = np.clip(ring[..., 3] * (r[..., 0] / max(1e-3, r[..., 0].max())) ** 0.6, 0, 1)
Image.fromarray((disc * 255).astype(np.uint8)).save(os.path.join(OUT, 'Round.png'))
Image.fromarray((ring * 255).astype(np.uint8)).save(os.path.join(OUT, 'RoundRing.png'))
os.remove(os.path.join(OUT, 'RoundAll.png'))
tintable('HUD/character profile frame.png', 'ProfileFrame')
tintable('HUD/popup-message.png', 'Ribbon', size=(768, 173), gamma=0.9)
copy('HUD/popup-danger icon.png', 'Danger', (256, 256))
for ic in ['cart', 'list', 'home', 'setting', 'pause', 'play', 'trophy', 'profile', 'group', 'info', 'cancel', 'reload',
           'plus', 'minus', 'question', 'speaker', 'music', 'menu', 'save', 'game pad']:
    copy(f'buttons/icons/{ic}.png', 'Icon_' + ic.replace(' ', ''))
print(sorted(os.listdir(OUT)))

# ProfileMask: the inside of the profile frame (flood fill from the middle), to mask the portrait
import cv2
fa = np.array(Image.open(os.path.join(OUT, 'ProfileFrame.png')))[..., 3]
wall = (fa > 60).astype(np.uint8) * 255; h, w = wall.shape
cv2.floodFill(wall, np.zeros((h + 2, w + 2), np.uint8), (w // 2, h // 2 - 40), 128)
inside = cv2.erode((wall == 128).astype(np.uint8), np.ones((3, 3), np.uint8))
soft = cv2.GaussianBlur(inside.astype(np.float32), (0, 0), 0.8)
Image.fromarray(np.dstack([np.full((h, w), 255, np.uint8)] * 3 + [(soft * 255).astype(np.uint8)])).save(os.path.join(OUT, 'ProfileMask.png'))
