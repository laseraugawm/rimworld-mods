"""Synthesizes the 16 water-themed sound effects (numpy only) into Sounds/AC/*.wav (44.1 kHz, 16-bit mono)."""
import os, wave
import numpy as np

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT = os.path.join(ROOT, "Sounds", "AC")
rng = np.random.default_rng(7)
T = lambda d: np.linspace(0, d, int(SR * d), endpoint=False)


def noise(d): return rng.standard_normal(int(SR * d)).astype(np.float32)


def band(x, lo, hi):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    m = ((f >= lo) & (f <= hi)).astype(np.float32)
    m = np.convolve(m, np.hanning(41) / np.hanning(41).sum(), mode="same")
    return np.fft.irfft(X * m, len(x)).astype(np.float32)


def sweep_band(d, lo0, hi0, lo1, hi1, steps=24):
    n = int(SR * d); out = np.zeros(n, np.float32); seg = n // steps
    x = noise(d)
    for k in range(steps):
        u = k / max(1, steps - 1)
        lo = lo0 + (lo1 - lo0) * u; hi = hi0 + (hi1 - hi0) * u
        a, b = k * seg, n if k == steps - 1 else (k + 1) * seg
        chunk = band(x[max(0, a - 400):b + 400], lo, hi)[(a - max(0, a - 400)):][: b - a]
        out[a:b] = chunk[: b - a]
    return out


def env(d, a, r, curve=2.0):
    t = T(d); e = np.minimum(t / max(a, 1e-4), 1) * np.clip(1 - np.maximum(t - a, 0) / max(d - a, 1e-4), 0, 1) ** curve
    return e.astype(np.float32)


def tone(f, d, vib=0):
    t = T(d); ph = 2 * np.pi * np.cumsum(np.full_like(t, 1) * (f if np.isscalar(f) else f)) / SR if np.isscalar(f) else 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph + vib * np.sin(2 * np.pi * 5 * t)).astype(np.float32)


def glide(f0, f1, d):
    t = T(d); f = f0 + (f1 - f0) * (t / d) ** 1.5
    return tone(f, d)


def reverb(x, tail=1.2, amt=0.35):
    n = int(SR * tail); ir = rng.standard_normal(n).astype(np.float32) * np.exp(-np.linspace(0, 6, n))
    ir = band(ir, 200, 6000)
    wet = np.convolve(x, ir[:int(SR * tail)], mode="full")[: len(x) + n]
    wet /= max(np.abs(wet).max(), 1e-6)
    L = len(x) + n
    wet = np.pad(wet, (0, max(0, L - len(wet))))[:L]
    y = np.concatenate([x, np.zeros(n, np.float32)]) * (1 - amt) + wet * amt * np.abs(x).max()
    return y.astype(np.float32)


def bubbles(d, n, lo=400, hi=1800):
    y = np.zeros(int(SR * d), np.float32)
    for _ in range(n):
        s = rng.uniform(0, d - 0.12); f0 = rng.uniform(lo, hi); dur = rng.uniform(0.03, 0.09)
        t = T(dur); f = f0 * (1 + 2.5 * t / dur)
        b = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / (dur * 0.35))
        i = int(s * SR); y[i:i + len(b)] += b.astype(np.float32) * rng.uniform(0.3, 0.8)
    return y


def splash(d, lo=800, hi=9000, punch=1.0):
    x = band(noise(d), lo, hi) * env(d, 0.004, d, 2.6)
    return x / max(np.abs(x).max(), 1e-6) * punch


def save(name, x, peak=0.85):
    x = x / max(np.abs(x).max(), 1e-6) * peak
    fade = int(SR * 0.01); x[-fade:] *= np.linspace(1, 0, fade)
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes())


def mix(*parts):
    n = max(len(p) for p, _ in parts)
    y = np.zeros(n, np.float32)
    for p, g in parts: y[: len(p)] += p * g
    return y


def main():
    save("Draw", mix((sweep_band(0.4, 600, 2200, 3000, 9000) * env(0.4, 0.2, 0.2, 1.2), 1.0), (glide(300, 900, 0.4) * env(0.4, 0.2, 0.2) * 0.2, 1)))
    save("Sheath", mix((sweep_band(0.35, 3500, 9000, 500, 1800) * env(0.35, 0.05, 0.3, 1.5), 1.0), (bubbles(0.35, 3) * 0.25, 1)))
    save("SlashLight", mix((sweep_band(0.28, 1500, 5000, 600, 2500) * env(0.28, 0.02, 0.26, 2), 1.0), (splash(0.28, 1500, 9000) * 0.5, 1), (bubbles(0.28, 4, 800, 2400) * 0.2, 1)))
    save("SlashHeavy", mix((sweep_band(0.6, 800, 3500, 150, 900) * env(0.6, 0.03, 0.57, 2.2), 1.0), (glide(110, 45, 0.6) * env(0.6, 0.01, 0.59, 2.5) * 0.9, 1), (splash(0.6, 300, 8000) * 0.7, 1)))
    save("Step", mix((sweep_band(0.5, 300, 1500, 2500, 7000) * env(0.5, 0.18, 0.32, 1.5), 1.0), (bubbles(0.5, 9, 500, 2200) * 0.35, 1)))
    save("Mark", reverb(mix((bubbles(0.4, 5, 900, 2400) * 0.8, 1), (tone(1320, 0.4) * env(0.4, 0.003, 0.4, 3) * 0.3, 1), (tone(1980, 0.4) * env(0.4, 0.003, 0.4, 3.5) * 0.15, 1)), 0.5, 0.25))
    pad = sum(tone(f, 1.3, 2) * env(1.3, 0.25, 1.05, 1.5) for f in (261.6, 329.6, 392.0, 523.3)) * 0.18
    save("Ward", reverb(mix((pad, 1), (bubbles(1.3, 8, 1000, 3000) * 0.2, 1), (sweep_band(1.3, 3000, 9000, 6000, 12000) * env(1.3, 0.4, 0.9, 2) * 0.1, 1)), 1.0, 0.35))
    zap = glide(1800, 160, 0.7) * env(0.7, 0.005, 0.69, 3)
    save("Chain", reverb(mix((zap * 0.5, 1), (splash(0.7, 1000, 10000) * 0.5, 1), (bubbles(0.7, 6, 600, 2000) * 0.3, 1)), 0.6, 0.25))
    save("Flare", reverb(mix((glide(95, 28, 1.0) * env(1.0, 0.004, 0.996, 2.2) * 1.0, 1), (splash(1.0, 200, 7000) * 0.9, 1), (bubbles(1.0, 14, 300, 1500) * 0.3, 1)), 1.0, 0.3))
    save("UltCharge", mix((sweep_band(2.5, 80, 300, 400, 2500) * env(2.5, 2.2, 0.3, 1.0), 1.0), (glide(60, 220, 2.5) * env(2.5, 2.3, 0.2, 1) * 0.6, 1), (glide(520, 780, 2.5) * env(2.5, 2.4, 0.1, 1) * 0.12, 1), (bubbles(2.5, 30, 300, 1400) * 0.25, 1)))
    save("UltBurst", reverb(mix((splash(2.0, 120, 9000) * 1.0, 1), (glide(80, 24, 2.0) * env(2.0, 0.006, 1.99, 1.8) * 1.0, 1), (sweep_band(2.0, 200, 2500, 80, 700) * env(2.0, 0.04, 1.96, 1.4) * 0.8, 1)), 1.6, 0.35))
    ch = sum(tone(f, 2.5, 2) * env(2.5, 0.05, 2.45, 1.4) for f in (130.8, 196.0, 261.6, 392.0, 523.3)) * 0.16
    save("UltFinish", reverb(mix((ch, 1), (bubbles(2.5, 14, 700, 2600) * 0.3, 1), (sweep_band(2.5, 4000, 11000, 6000, 12000) * env(2.5, 0.6, 1.9, 2) * 0.08, 1)), 2.0, 0.45))
    save("CutIn", reverb(mix((sweep_band(2.4, 300, 2000, 80, 600) * env(2.4, 0.5, 1.9, 1.3) * 0.9, 1), (glide(70, 36, 2.4) * env(2.4, 0.02, 2.38, 2) * 1.0, 1), (sweep_band(2.4, 4000, 11000, 8000, 12000) * env(2.4, 0.9, 1.5, 2) * 0.12, 1), (bubbles(2.4, 20, 400, 2200) * 0.25, 1)), 1.4, 0.3))
    save("Hit", mix((splash(0.22, 700, 8000) * 1.0, 1), (glide(240, 90, 0.22) * env(0.22, 0.003, 0.217, 2.5) * 0.7, 1)))
    swell = env(2.4, 1.0, 1.4, 1.2)
    save("Wave", reverb(mix((sweep_band(2.4, 150, 1500, 500, 6000) * swell * 1.0, 1), (splash(2.4, 300, 9000) * env(2.4, 1.0, 1.4, 1.6) * 0.7, 1), (glide(90, 40, 2.4) * swell * 0.7, 1), (bubbles(2.4, 24, 400, 1800) * 0.3, 1)), 1.4, 0.3))
    t = T(1.7); whirl = 0.5 + 0.5 * np.sin(2 * np.pi * (2 + 7 * t / 1.7) * t)
    save("Pull", reverb(mix((sweep_band(1.7, 120, 900, 300, 2200) * (0.4 + 0.6 * whirl) * env(1.7, 0.4, 1.3, 1.0), 1.0), (glide(130, 320, 1.7) * env(1.7, 1.0, 0.7, 1) * 0.35, 1), (bubbles(1.7, 18, 300, 1500) * 0.3, 1)), 0.8, 0.25))


if __name__ == "__main__":
    main()
    print(len(os.listdir(OUT)), "wavs in", OUT)
