"""Kayla's spell-impact and sci-fi laser packs -> WE WHO REMAIN clips (mono 44.1 kHz Ogg, trimmed, faded, level-matched)."""
import subprocess, sys, os
import numpy as np
from fractions import Fraction
from scipy.signal import resample_poly
SR = 44100
A, C, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(OUT, exist_ok=True)

def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.float32).astype(np.float64)
    return x / max(1.0, np.abs(x).max())            # the packs ship float WAVs that go over full scale

def spell(kind, n): return load(f"{A}/{kind} Spell Impacts/{kind} Spell Impact {n}.wav")
def laser(kind, n): return load(f"{C}/Laser {kind} {n}.wav")

def env(x):
    w = int(0.02 * SR)
    return np.sqrt(np.convolve(x ** 2, np.ones(w) / w, "same"))

def trim_lead(x, db=-40):
    e = env(x); i = int(np.argmax(e > e.max() * 10 ** (db / 20)))
    return x[max(0, i - int(0.004 * SR)):]

def from_peak(x, pre):
    """Start right before the loudest moment (the hit), dropping a long wind-up."""
    i = int(np.argmax(env(x)))
    return x[max(0, i - int(pre * SR)):]

def cut(x, secs, fout):
    x = x[:int(secs * SR)].copy()
    n = min(int(fout * SR), len(x) // 2)
    x[-n:] *= np.linspace(1, 0, n) ** 1.6
    k = int(0.003 * SR); x[:k] *= np.linspace(0, 1, k)
    return x

def pitch(x, semis):
    if semis == 0: return x
    r = Fraction(2 ** (semis / 12)).limit_denominator(200)
    return resample_poly(x, r.denominator, r.numerator)

def write(name, x, target_db):
    w = int(0.05 * SR)
    rms = np.sqrt(np.convolve(x ** 2, np.ones(w) / w, mode="valid")).max()
    x = (x * (10 ** (target_db / 20) / max(rms, 1e-6))).astype(np.float32)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-",
                    "-af", "alimiter=limit=0.89:attack=1:release=40:level=disabled",
                    "-c:a", "libvorbis", "-q:a", "5", os.path.join(OUT, name + ".ogg")], input=x.tobytes(), check=True)
    print(f"{name:26s} {len(x)/SR:4.2f}s")

# Minion bolts: crisp pistol pews for ranged minions, a heavier rifle blast for siege
for i, n in enumerate([1, 3, 4]):
    write("minion_shot" + ("" if i == 0 else f"_v{i+1}"), cut(trim_lead(laser("Pistol", n)), 0.45, 0.14), -14)
write("siege_shot",    cut(trim_lead(laser("Rifle", 2)), 0.95, 0.35), -13)
write("siege_shot_v2", cut(trim_lead(laser("Rifle", 1)), 0.95, 0.35), -13)

# Prism, the light hero: pistol basic attacks, rifle Light Lance, a long beam for Find Her, glassy Scatter Light
write("prism_attack",    cut(trim_lead(laser("Pistol", 2)), 0.5, 0.15), -12)
write("prism_attack_v2", cut(trim_lead(laser("Pistol", 5)), 0.5, 0.15), -12)
for i, n in enumerate([3, 4, 5]):
    write("prism_q_lance" + ("" if i == 0 else f"_v{i+1}"), cut(trim_lead(laser("Rifle", n)), 1.1, 0.4), -11)
write("prism_r_search",  cut(trim_lead(laser("Beam", 2)), 2.4, 0.9), -12)
write("prism_e_scatter", cut(trim_lead(spell("Ice", 5)), 1.0, 0.35), -12)

# Crystal and time
write("widow_e_crystallize",    cut(trim_lead(spell("Ice", 1)), 1.5, 0.5), -12)
write("widow_e_crystallize_v2", cut(trim_lead(spell("Ice", 3)), 1.5, 0.5), -12)
write("naught_r_freeze",        cut(pitch(trim_lead(spell("Ice", 2)), -2), 1.9, 0.7), -11)
write("naught_e_fragment",      cut(trim_lead(spell("Lightning", 3)), 1.5, 0.55), -12)

# Chef Kuro's Restaurant Rules: the stove flares up
write("kuro_e_restaurant_rules", cut(trim_lead(spell("Fire", 4)), 1.1, 0.4), -12)

# Catching fire (burn status)
write("status_burn", cut(from_peak(spell("Fire", 5), 0.1), 0.9, 0.35), -13)

# STRIKE Surge lightning strikes: from the crack, rumbling out
for i, n in enumerate([1, 2, 4, 5]):
    write("surge_strike" + ("" if i == 0 else f"_v{i+1}"), cut(from_peak(spell("Lightning", n), 0.05), 1.6, 0.65), -12)

# Wading into The Channel
for i, n in enumerate([1, 4, 5]):
    write("channel_splash" + ("" if i == 0 else f"_v{i+1}"), cut(from_peak(spell("Water", n), 0.12), 0.9, 0.35), -14)
