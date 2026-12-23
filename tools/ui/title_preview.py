"""Renders the title effect outside Unity with the game's own TitleCore.cginc (pip install moderngl).
usage: python3 title_preview.py <TitleCore.cginc> <FrontEnd art dir> <out.png|out.mp4> [t0 seconds] [WxH]"""
import sys, math, random, subprocess, numpy as np, moderngl
from PIL import Image
core, art, out = sys.argv[1:4]; T0 = float(sys.argv[4]) if len(sys.argv) > 4 else 0
SEC = float(sys.argv[5]) if len(sys.argv) > 5 else 0
W, H = [int(x) for x in (sys.argv[6] if len(sys.argv) > 6 else "1600x720").split("x")]
ctx = moderngl.create_standalone_context(backend="egl")
GL = """#version 330
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define lerp mix
#define frac fract
#define atan2 atan
#define saturate(x) clamp(x, 0.0, 1.0)
#define tex2Dlod(s, u) textureLod(s, (u).xy, (u).w)
uniform sampler2D _MainTex, _Mask, _Bg, _Noise; uniform float _Aspect, _Flash, _Surge, _Fade, T; uniform vec4 _Pan; uniform vec4 _DropA[8], _DropB[8];
in vec2 uv; out vec4 o;
"""
prog = ctx.program(vertex_shader="#version 330\nin vec2 v; out vec2 uv; void main(){uv=v*.5+.5; gl_Position=vec4(v,0,1);}",
                   fragment_shader=GL + open(core).read() + "\nvoid main(){ o = vec4(titleColor(uv, T), 1.0); }")
for i, (n, f, ch) in enumerate((("_MainTex", "title_full.jpg", "RGB"), ("_Mask", "title_mask.png", "RGBA"), ("_Bg", "title_side.jpg", "RGB"), ("_Noise", "title_noise.png", "RGB"))):
    im = Image.open(f"{art}/{f}").convert(ch).transpose(Image.FLIP_TOP_BOTTOM); t = ctx.texture(im.size, len(ch), im.tobytes(), alignment=1)
    t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); t.repeat_x = t.repeat_y = n == "_Noise"; t.use(i)
    prog[n].value = i
def put(n, v):
    if n in prog: prog[n].value = v
vao = ctx.simple_vertex_array(prog, ctx.buffer(np.array([-1, -1, 1, -1, -1, 1, 1, 1], "f4")), "v")
fbo = ctx.simple_framebuffer((W, H), 3); fbo.use()

class Drop:                                      # same life as TitleGlass.cs: hit, cling and tremble, let go, run in fits, dry up
    def __init__(s, r, asp):
        s.x = r.uniform(-.46, .46) * asp; s.y = r.uniform(-.12, .44); s.r = r.uniform(.011, .027); s.seed = r.random(); s.age = 0; s.v = 0; s.top = s.y
        s.cling = r.uniform(.5, 2.4); s.runs = s.r > .017; s.gone = 0; s.nextv = 0; s.stick = 0
    def step(s, dt, r):
        s.age += dt
        if s.age > s.cling and s.runs:
            s.stick -= dt
            if s.stick <= 0: s.stick = r.uniform(.15, .6); s.nextv = r.choice([.02, .10, .22, .34])
            s.v += (s.nextv - s.v) * min(1, dt * 5); s.y -= s.v * dt; s.r = max(.009, s.r - s.v * dt * .012)
        if s.y < -.6 or s.age > s.cling + (3.6 if s.runs else 1.6): s.gone += dt / 1.3
    def pack(s):
        k = s.age / .16; pop = min(1, k); size = s.r * (1.35 * math.sin(min(k, 1) * 1.9) if k < 1 else 1.0 + .28 * math.exp(-(s.age - .16) * 9) * math.cos((s.age - .16) * 38))
        a = max(0, 1 - s.gone); sq = 1.0 + min(.55, s.v * 2.2)
        return (s.x, s.y, size, a * pop), (max(0, s.top - s.y), s.seed, sq, max(0, 1 - s.age / .22))
def frame(t, drops, flash=0.0, surge=0.0):
    z = 1.0 + .035 * (.5 - .5 * math.cos(t * .25))
    put("_Pan", (math.sin(t * .17) * .0055, math.sin(t * .21) * .0046, z, 0)); put("T", t); put("_Aspect", W / H); put("_Flash", flash); put("_Surge", surge); put("_Fade", 1.0)
    P = [d.pack() for d in drops][:8]; P += [((0, 0, 0, 0), (0, 0, 1, 0))] * (8 - len(P))
    prog["_DropA"].value = [p[0] for p in P]; prog["_DropB"].value = [p[1] for p in P]
    vao.render(moderngl.TRIANGLE_STRIP); return np.frombuffer(fbo.read(components=3, alignment=1), np.uint8).reshape(H, W, 3)[::-1]
if __name__ == "__main__":
    r = random.Random(5); asp = W / H; drops = []; nxt = 0.6; FPS = 30
    if not SEC:
        a = Drop(random.Random(1), asp); a.x, a.y, a.r, a.age, a.top, a.v = -.13, .02, .026, 2.5, .24, .12
        b = Drop(random.Random(2), asp); b.x, b.y, b.r, b.age, b.top = .22, .12, .017, 1.0, .12
        Image.fromarray(frame(T0, [a, b])).save(out); sys.exit()
    p = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart", out], stdin=subprocess.PIPE)
    for i in range(int(SEC * FPS)):
        t = i / FPS
        if t > nxt: drops.append(Drop(r, asp)); nxt = t + (r.uniform(.12, .5) if r.random() < .3 else r.uniform(1.8, 4.5))
        for d in drops: d.step(1 / FPS, r)
        drops = [d for d in drops if d.gone < 1]
        s = t - 7.2; fl = .85 * max(0, 1 - s / .10) if 0 <= s < .12 else .55 * max(0, 1 - (s - .18) / .5) if .18 <= s < .7 else 0
        p.stdin.write(frame(T0 + t, drops, fl).tobytes())
    p.stdin.close(); p.wait()
