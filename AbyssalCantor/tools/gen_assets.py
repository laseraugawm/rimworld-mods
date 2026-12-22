"""Procedural art for Nerida Vael - Abyssal Cantor (numpy + PIL, no AI model, no downloads).

Run:  python tools/gen_assets.py [fx|vfx|ui|terrain|gear|cutin|preview|all]

Writes into ../Textures:
  Fx/<Name>/f00.png ...   flipbook frames (SlashArc, Ripple, Vortex, Rift, Wave, Burst, Bubbles)
  VFX/AC_*.png            single-frame flecks
  UI/AC_*.png             six skill icons, UI/CutIn/CI_000.png ...   cut-in flipbook (960x540)
  Terrain/AC_*.png        two floor tiles
  Weapons/, Apparel/, Hair/   equipment art
"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
TEX = os.path.join(ROOT, "Textures")
rng = np.random.default_rng(20261222)

TEAL = np.array([0.15, 0.92, 0.80]); FOAM = np.array([0.88, 1.0, 0.98])
VIOLET = np.array([0.48, 0.36, 1.0]); NAVY = np.array([0.02, 0.10, 0.20]); SKY = np.array([0.35, 0.75, 1.0])


def out(rel, im):
    p = os.path.join(TEX, rel)
    os.makedirs(os.path.dirname(p), exist_ok=True)
    im.save(p, optimize=True)


def grid(n):
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    x = (x + 0.5) / n * 2 - 1; y = (y + 0.5) / n * 2 - 1
    return x, y


def to_rgba(rgb, alpha=None):
    """rgb: HxWx3 float (additive light on black). alpha defaults to the brightest channel."""
    rgb = np.clip(rgb, 0, 1)
    a = rgb.max(axis=2) if alpha is None else np.clip(alpha, 0, 1)
    with np.errstate(divide="ignore", invalid="ignore"):
        col = np.where(a[..., None] > 1e-4, rgb / np.maximum(a[..., None], 1e-4), 0)
    col = np.clip(col, 0, 1)
    arr = np.dstack([col, a]) * 255
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def glow(intensity, color, gamma=1.0):
    i = np.clip(intensity, 0, 1) ** gamma
    # hot core goes to foam white, falls off to the colour
    core = np.clip((i - 0.6) / 0.4, 0, 1)[..., None]
    return i[..., None] * (color[None, None, :] * (1 - core) + FOAM[None, None, :] * core)


def blur(a, r):
    im = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(r)), dtype=np.float32) / 255


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def noise(n, scale, seed):
    r = np.random.default_rng(seed)
    base = r.random((scale, scale)).astype(np.float32)
    im = Image.fromarray((base * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC)
    return np.asarray(im, dtype=np.float32) / 255


# ------------------------------------------------------------------ flipbooks
def fx_slash(n=256, frames=8):
    x, y = grid(n)
    th = np.arctan2(-y, x)
    for f in range(frames):
        t = (f + 1) / frames
        sweep = -1.1 + 2.9 * smooth(0, 0.7, np.array(t))          # leading edge angle
        # crescent: outer circle minus offset inner circle
        r1 = np.hypot(x, y)
        r2 = np.hypot(x + 0.36, y + 0.06)
        body = smooth(0.92, 0.88, r1) * smooth(0.74, 0.82, r2)
        head = sweep; tail = sweep - 1.5 - 0.6 * t
        mask = smooth(tail, tail + 0.7, th) * smooth(head + 0.04, head - 0.12, th)
        fade = 1.0 if t < 0.55 else max(0.0, 1 - (t - 0.55) / 0.45)
        edge = body * mask
        i = blur(edge, 3) * 0.9 + edge
        rgb = glow(i * fade * 1.1, TEAL, 0.8)
        out(f"Fx/SlashArc/f{f:02d}.png", to_rgba(rgb))


def fx_ripple(n=256, frames=12):
    x, y = grid(n)
    r = np.hypot(x, y)
    for f in range(frames):
        t = (f + 1) / frames
        R = 0.12 + 0.82 * (1 - (1 - t) ** 2)
        w = 0.05 * (1 - 0.6 * t) + 0.012
        ring = np.exp(-((r - R) / w) ** 2)
        ring2 = 0.55 * np.exp(-((r - R * 0.72) / (w * 1.4)) ** 2) * smooth(0.1, 0.4, np.array(t))
        ring3 = 0.30 * np.exp(-((r - R * 0.48) / (w * 1.8)) ** 2) * smooth(0.25, 0.6, np.array(t))
        wob = 1 + 0.12 * np.sin(np.arctan2(y, x) * 7 + t * 9)
        i = (ring * wob + ring2 + ring3) * (1 - t ** 2.2) * smooth(1.0, 0.9, r)
        out(f"Fx/Ripple/f{f:02d}.png", to_rgba(glow(i + blur(i, 4) * 0.4, TEAL, 0.9)))


def fx_vortex(n=256, frames=12):
    x, y = grid(n)
    r = np.hypot(x, y) + 1e-4
    th = np.arctan2(y, x)
    for f in range(frames):
        ph = 2 * math.pi * f / frames
        arms = np.cos(3 * (th + 5.0 * r) - ph)
        arms2 = np.cos(5 * (th - 3.0 * r) + ph * 1.0)
        band = 0.5 + 0.5 * arms
        i = (band ** 2.2 * 0.9 + (0.5 + 0.5 * arms2) ** 3 * 0.35) * smooth(1.0, 0.55, r) * smooth(0.06, 0.22, r)
        eye = np.exp(-(r / 0.14) ** 2)
        rim = np.exp(-((r - 0.9) / 0.05) ** 2) * 0.5
        col = glow((i + rim) * 0.62, SKY, 1.0) * 0.8 + glow(i * 0.3, TEAL, 1.0) * 0.3
        col += eye[..., None] * VIOLET[None, None, :] * 0.5
        out(f"Fx/Vortex/f{f:02d}.png", to_rgba(col))


def fx_rift(n=256, frames=10):
    x, y = grid(n)
    seedn = noise(n, 14, 5)
    for f in range(frames):
        t = (f + 0.5) / frames
        open_ = math.sin(math.pi * min(1, t * 1.15)) ** 0.8          # opens then closes
        hl = 0.88 * (0.5 + 0.5 * math.sin(math.pi * t))              # half length
        wob = (seedn - 0.5) * 0.12
        # a slightly bent vertical slit
        cx = 0.10 * np.sin(y * 3.2) + wob * 0.5
        d = np.abs(x - cx)
        along = smooth(hl, hl - 0.25, np.abs(y))
        w = 0.015 + 0.17 * open_ * (1 - (np.abs(y) / max(hl, 0.2)) ** 2).clip(0, 1) ** 0.7
        inner = smooth(w, w * 0.55, d) * along
        rim = np.exp(-((d - w) / 0.025) ** 2) * along
        halo = np.exp(-(d / (0.18 + 0.12 * open_)) ** 2) * along * 0.35
        fade = 1 - smooth(0.75, 1.0, np.array(t))
        col = glow(rim * 1.1 + halo, TEAL, 0.9)
        col += (inner[..., None] * (NAVY * 0.6 + VIOLET * 0.35)[None, None, :]) * 1.1
        col += glow(rim * rim, FOAM, 1.0) * 0.35
        out(f"Fx/Rift/f{f:02d}.png", to_rgba(col * fade))


def fx_wave(n=256, frames=12):
    x, y = grid(n)
    for f in range(frames):
        t = (f + 1) / frames
        front = -0.8 + 1.85 * t                       # wave front moves +x
        # crest has a lobed (scalloped) front within a wedge
        lobes = 0.06 * np.sin(y * 16 + t * 9) + 0.03 * np.sin(y * 31 - t * 13)
        edge = front + lobes - 0.28 * y * y
        d = x - edge
        wedge = smooth(0.95, 0.55, np.abs(y))
        crest = np.exp(-(d / 0.045) ** 2) * wedge
        body = smooth(0.0, -0.55, d) * wedge * smooth(-1.0, -0.15, d) * 0.45
        foam = (noise(n, 70, 11 + f) > 0.55) * np.exp(-((d + 0.06) / 0.10) ** 2) * wedge * 0.8
        fade = smooth(1.0, 0.7, np.array(t)) * smooth(0.0, 0.12, np.array(t))
        i = (crest * 1.1 + body + foam) * fade
        col = glow(i, SKY, 0.85) * 0.85 + glow(crest * fade, FOAM, 1.0) * 0.5
        out(f"Fx/Wave/f{f:02d}.png", to_rgba(col))


def fx_burst(n=256, frames=10):
    x, y = grid(n)
    r = np.hypot(x, y) + 1e-4
    th = np.arctan2(y, x)
    for f in range(frames):
        t = (f + 1) / frames
        core = np.exp(-(r / (0.18 + 0.5 * t)) ** 2) * (1 - t) ** 1.4
        rays = (0.5 + 0.5 * np.cos(th * 12 + 1.3)) ** 6 * smooth(0.95, 0.2 + 0.7 * t, r) * smooth(0.04, 0.2, r)
        ring = np.exp(-((r - 0.25 - 0.7 * t) / 0.045) ** 2)
        fade = (1 - t ** 1.8)
        i = (core * 1.2 + rays * 0.9 + ring * 0.9) * fade
        col = glow(i, VIOLET, 0.85) * 0.7 + glow(i, TEAL, 1.0) * 0.5
        out(f"Fx/Burst/f{f:02d}.png", to_rgba(col))


def fx_bubbles(n=256, frames=8):
    r0 = np.random.default_rng(3)
    bub = [(r0.uniform(-0.7, 0.7), r0.uniform(0.2, 0.8), r0.uniform(0.05, 0.14), r0.uniform(0.4, 1.0)) for _ in range(11)]
    x, y = grid(n)
    for f in range(frames):
        t = f / (frames - 1)
        i = np.zeros((n, n), np.float32)
        for bx, by, br, sp in bub:
            cy = by - t * sp * 1.1
            cx = bx + 0.05 * math.sin(t * 6 + by * 9)
            d = np.hypot(x - cx, y - cy)
            ring = np.exp(-((d - br) / 0.014) ** 2)
            hi = np.exp(-(np.hypot(x - cx + br * 0.35, y - cy + br * 0.35) / (br * 0.25)) ** 2) * 0.8
            i += (ring * 0.8 + hi) * (1 - smooth(0.7, 1.0, np.array(t)))
        out(f"Fx/Bubbles/f{f:02d}.png", to_rgba(glow(i, FOAM * 0.9 + TEAL * 0.1, 0.9)))


# ------------------------------------------------------------------ single flecks (VFX/)
def vfx_singles():
    n = 256
    x, y = grid(n); r = np.hypot(x, y); th = np.arctan2(y, x)
    # slash crescents
    for name, off, thick in (("AC_SlashArc", 0.36, 0.82), ("AC_SlashArcThin", 0.22, 0.90)):
        body = smooth(0.92, 0.88, r) * smooth(thick - 0.1, thick, np.hypot(x + off, y + 0.04))
        i = body * smooth(-2.2, -1.2, th) * smooth(2.4, 1.6, th)
        out(f"VFX/{name}.png", to_rgba(glow(i + blur(i, 3) * 0.8, TEAL, 0.8)))
    ring = np.exp(-((r - 0.82) / 0.05) ** 2) + 0.4 * np.exp(-((r - 0.6) / 0.06) ** 2)
    out("VFX/AC_RippleRing.png", to_rgba(glow(ring, TEAL, 0.9)))
    star = np.exp(-(r / 0.22) ** 2) + (0.5 + 0.5 * np.cos(th * 10)) ** 5 * smooth(1.0, 0.1, r) * 0.9
    out("VFX/AC_TideFlare.png", to_rgba(glow(star, FOAM * 0.6 + TEAL * 0.4, 0.8)))
    spiky = np.exp(-((r - 0.55 - 0.15 * np.cos(th * 9)) / 0.06) ** 2) + np.exp(-(r / 0.25) ** 2) * 0.6
    out("VFX/AC_FoamBurst.png", to_rgba(glow(spiky, VIOLET, 0.9)))
    disc = smooth(0.62, 0.58, r)
    halo = np.exp(-((r - 0.66) / 0.08) ** 2)
    rgba = np.zeros((n, n, 4), np.float32)
    rgba[..., :3] = (NAVY * 0.6 * disc[..., None] + TEAL * halo[..., None] * 0.9) / np.maximum(disc + halo, 1e-3)[..., None]
    rgba[..., 3] = np.clip(disc + halo, 0, 1)
    out("VFX/AC_MoonDisc.png", Image.fromarray((rgba * 255).astype(np.uint8), "RGBA"))
    # arc: a jagged horizontal line
    xs = np.linspace(-1, 1, n)
    line = np.zeros((n, n), np.float32)
    jag = np.cumsum(np.random.default_rng(8).normal(0, 0.022, n)); jag -= np.linspace(jag[0], jag[-1], n)
    yy = ((jag + 1) / 2 * n).astype(int).clip(0, n - 1)
    for k in range(n):
        line[yy[k], k] = 1
    line = blur(line, 2.2) * 9
    out("VFX/AC_TideArc.png", to_rgba(glow(line * smooth(1, 0.7, np.abs(x)), SKY, 0.8)))
    hit = np.exp(-(r / 0.16) ** 2) + (0.5 + 0.5 * np.cos(th * 8)) ** 8 * smooth(0.95, 0.05, r)
    out("VFX/AC_SplashHit.png", to_rgba(glow(hit, FOAM, 0.8)))
    gl = np.exp(-(r / 0.12) ** 2) + np.exp(-(np.abs(x) / 0.025) ** 2 - (np.abs(y) / 0.7) ** 2) + np.exp(-(np.abs(y) / 0.025) ** 2 - (np.abs(x) / 0.7) ** 2)
    out("VFX/AC_PearlGlint.png", to_rgba(glow(gl, FOAM, 0.8)))
    wisp = blur(np.exp(-((x * 1.0) ** 2 / 0.12 + (y * 0.8) ** 2 / 0.35)) * (0.6 + 0.4 * noise(n, 9, 4)), 9)
    a = np.clip(wisp * 1.3, 0, 1)
    rgba = np.dstack([np.broadcast_to(SKY * 0.5, (n, n, 3)), a])
    out("VFX/AC_TideWisp.png", Image.fromarray((rgba * 255).astype(np.uint8), "RGBA"))
    # ward sigil: ring + wave rune
    sig = np.exp(-((r - 0.78) / 0.03) ** 2) + np.exp(-((r - 0.62) / 0.02) ** 2) * 0.8
    for k in range(6):
        a0 = k * math.pi / 3
        px, py = 0.7 * math.cos(a0), 0.7 * math.sin(a0)
        sig += np.exp(-(np.hypot(x - px, y - py) / 0.06) ** 2) * 0.9
    wave = np.exp(-((y - 0.12 * np.sin(x * 9)) / 0.03) ** 2) * smooth(0.55, 0.45, np.abs(x))
    sig += wave + np.exp(-((y + 0.2 - 0.12 * np.sin(x * 9 + 1)) / 0.025) ** 2) * smooth(0.45, 0.35, np.abs(x)) * 0.7
    out("VFX/AC_VeilSigil.png", to_rgba(glow(sig, SKY, 0.9)))
    rim = np.exp(-((r - 0.93) / 0.02) ** 2) + 0.25 * np.exp(-((r - 0.93) / 0.07) ** 2)
    out("VFX/AC_DomeRim.png", to_rgba(glow(rim, TEAL, 0.9)))
    b = np.exp(-((r - 0.62) / 0.06) ** 2) + np.exp(-(np.hypot(x + 0.22, y + 0.22) / 0.12) ** 2) * 0.8
    out("VFX/AC_Bubble.png", to_rgba(glow(b, FOAM * 0.9 + TEAL * 0.1, 0.9)))


# ------------------------------------------------------------------ icons + tiles
def badge(draw_glyph, name, size=128):
    S = size * 3
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for i in range(S // 2, 0, -3):      # radial navy gradient
        t = i / (S / 2)
        c = (int(4 + 14 * (1 - t)), int(20 + 50 * (1 - t)), int(44 + 70 * (1 - t)), 255)
        d.ellipse([S / 2 - i, S / 2 - i, S / 2 + i, S / 2 + i], fill=c)
    d.ellipse([S * 0.035, S * 0.035, S * 0.965, S * 0.965], outline=(40, 235, 205, 255), width=int(S * 0.028))
    d.ellipse([S * 0.085, S * 0.085, S * 0.915, S * 0.915], outline=(120, 230, 255, 110), width=int(S * 0.008))
    g = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw_glyph(ImageDraw.Draw(g), S)
    gl = g.filter(ImageFilter.GaussianBlur(S * 0.02))
    im = Image.alpha_composite(im, gl); im = Image.alpha_composite(im, g)
    mask = Image.new("L", (S, S), 0); ImageDraw.Draw(mask).ellipse([0, 0, S - 1, S - 1], fill=255)
    im.putalpha(ImageChops.multiply(im.getchannel("A"), mask))
    out(f"UI/{name}.png", im.resize((size, size), Image.LANCZOS))


W = (225, 255, 250, 255); T = (45, 235, 210, 255); V = (150, 125, 255, 255)


def g_undertow(d, S):
    for k, (y, a) in enumerate(((0.38, 200), (0.5, 255), (0.62, 200))):
        d.line([S * 0.2, S * y, S * (0.78 - 0.04 * k), S * y], fill=T[:3] + (a,), width=int(S * 0.035))
    d.polygon([(S * 0.86, S * 0.5), (S * 0.66, S * 0.34), (S * 0.7, S * 0.5), (S * 0.66, S * 0.66)], fill=W)
    for bx, by, br in ((0.26, 0.28, 0.035), (0.4, 0.72, 0.03), (0.55, 0.26, 0.025)):
        d.ellipse([S * (bx - br), S * (by - br), S * (bx + br), S * (by + br)], outline=W, width=int(S * 0.01))


def g_lance(d, S):
    for k in range(3):
        o = (k - 1) * 0.1
        d.line([S * (0.24 + o), S * 0.8, S * (0.7 + o), S * 0.24], fill=(T if k != 1 else W), width=int(S * (0.04 if k != 1 else 0.055)))
    d.polygon([(S * 0.74, S * 0.2), (S * 0.62, S * 0.26), (S * 0.7, S * 0.34)], fill=W)


def g_veil(d, S):
    for k, r in enumerate((0.34, 0.26, 0.18)):
        d.arc([S * (0.5 - r), S * (0.62 - r), S * (0.5 + r), S * (0.62 + r)], 180, 360, fill=(T if k % 2 == 0 else W), width=int(S * 0.035))
    d.line([S * 0.2, S * 0.62, S * 0.8, S * 0.62], fill=T, width=int(S * 0.03))
    d.ellipse([S * 0.45, S * 0.26, S * 0.55, S * 0.36], fill=W)


def g_rift(d, S):
    pts = [(S * 0.5, S * 0.14), (S * 0.43, S * 0.34), (S * 0.56, S * 0.46), (S * 0.44, S * 0.62), (S * 0.5, S * 0.86)]
    d.line(pts, fill=W, width=int(S * 0.045)); d.line(pts, fill=T, width=int(S * 0.02))
    d.polygon([pts[0], (S * 0.66, S * 0.5), pts[4], (S * 0.34, S * 0.5)], fill=(60, 40, 150, 120))
    for sx, sy in ((0.72, 0.3), (0.26, 0.7), (0.74, 0.7), (0.24, 0.32)):
        d.ellipse([S * (sx - 0.02), S * (sy - 0.02), S * (sx + 0.02), S * (sy + 0.02)], fill=W)


def g_maelstrom(d, S):
    pts = []
    for k in range(0, 260):
        a = k / 260 * 4.3 * math.pi; rr = 0.04 + 0.33 * k / 260
        pts.append((S * (0.5 + rr * math.cos(a)), S * (0.5 + rr * math.sin(a))))
    d.line(pts, fill=T, width=int(S * 0.045))
    pts2 = [(S * (0.5 + (0.04 + 0.33 * k / 260) * math.cos(k / 260 * 4.3 * math.pi + math.pi)), S * (0.5 + (0.04 + 0.33 * k / 260) * math.sin(k / 260 * 4.3 * math.pi + math.pi))) for k in range(260)]
    d.line(pts2, fill=W, width=int(S * 0.025))
    d.ellipse([S * 0.46, S * 0.46, S * 0.54, S * 0.54], fill=V)


def g_descent(d, S):
    d.ellipse([S * 0.34, S * 0.14, S * 0.66, S * 0.46], fill=W)
    d.ellipse([S * 0.42, S * 0.12, S * 0.74, S * 0.44], fill=(8, 26, 50, 255))
    for k, y in enumerate((0.58, 0.68, 0.78)):
        pts = [(S * (0.18 + 0.64 * u / 60), S * (y + 0.035 * math.sin(u / 60 * 6 * math.pi + k))) for u in range(61)]
        d.line(pts, fill=(T if k != 1 else W), width=int(S * 0.035))
    d.polygon([(S * 0.5, S * 0.52), (S * 0.44, S * 0.46), (S * 0.56, S * 0.46)], fill=V)


def ui_icons():
    for n, g in (("AC_UndertowStep", g_undertow), ("AC_TidalLance", g_lance), ("AC_PressureVeil", g_veil),
                 ("AC_RiftChain", g_rift), ("AC_Maelstrom", g_maelstrom), ("AC_AbyssalDescent", g_descent)):
        badge(g, n)


def tiles():
    n = 256
    x, y = grid(n)
    base = 0.5 * noise(n, 24, 21) + 0.5 * noise(n, 64, 22)
    for name, pearl in (("AC_AbyssTile", False), ("AC_PearlTile", True)):
        r_ = np.zeros((n, n, 3), np.float32)
        r_ += (np.array([8, 30, 52]) / 255)[None, None, :] * (0.7 + 0.5 * base[..., None])
        # slab grid
        gx = np.minimum((x * 2 + 2) % 1.0, 1 - (x * 2 + 2) % 1.0)
        gy = np.minimum((y * 2 + 2) % 1.0, 1 - (y * 2 + 2) % 1.0)
        edge = np.minimum(gx, gy)
        r_ *= (0.55 + 0.45 * smooth(0.0, 0.05, edge))[..., None]
        if pearl:
            wv = np.sin((x * 2 + 2) * 2 * math.pi * 2 + 1.4 * np.sin((y * 2 + 2) * 2 * math.pi))
            line = np.exp(-(wv / 0.18) ** 2) * smooth(0.0, 0.08, edge) * 0.9
            r_ += line[..., None] * np.array([0.62, 0.78, 0.86])[None, None, :] * 0.55
        else:
            vein = np.abs(noise(n, 18, 31) - 0.5)
            vein = np.exp(-(vein / 0.02) ** 2) * smooth(0.0, 0.06, edge)
            r_ += vein[..., None] * np.array([0.1, 0.8, 0.7])[None, None, :] * 0.55
        rim = np.exp(-(edge / 0.012) ** 2)
        r_ += rim[..., None] * np.array([0.1, 0.5, 0.5])[None, None, :] * 0.12
        arr = (np.clip(r_, 0, 1) * 255).astype(np.uint8)
        # make the tile seamless: wrap-blend not needed because edges are grid lines
        out(f"Terrain/{name}.png", Image.fromarray(arr, "RGB").convert("RGBA"))


# ------------------------------------------------------------------ gear
def outline(im, px=3, col=(6, 16, 28, 255)):
    a = im.getchannel("A")
    big = a.filter(ImageFilter.MaxFilter(px * 2 + 1))
    base = Image.new("RGBA", im.size, col); base.putalpha(big)
    return Image.alpha_composite(base, im)


def ss(size, draw, scale=2):
    im = Image.new("RGBA", (size * scale, size * scale), (0, 0, 0, 0))
    draw(ImageDraw.Draw(im), size * scale)
    return im.resize((size, size), Image.LANCZOS)


def shade(d, poly, c1, c2, S):
    d.polygon(poly, fill=c1)


def gear():
    # ---- halberd (256, diagonal from lower-left to upper-right)
    def halberd(d, S):
        a = (S * 0.14, S * 0.88); b = (S * 0.72, S * 0.30)
        d.line([a, b], fill=(40, 62, 84, 255), width=int(S * 0.04))
        d.line([a, b], fill=(26, 40, 58, 255), width=int(S * 0.012))
        for k in range(5):  # wrapped grip
            t = 0.12 + k * 0.05
            px, py = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
            d.ellipse([px - S * 0.026, py - S * 0.026, px + S * 0.026, py + S * 0.026], fill=(30, 190, 170, 255))
        # blade: wave-shaped pearl crescent at the tip
        blade = [(S * 0.70, S * 0.32), (S * 0.80, S * 0.08), (S * 0.90, S * 0.05), (S * 0.96, S * 0.16), (S * 0.90, S * 0.30), (S * 0.80, S * 0.42), (S * 0.70, S * 0.40)]
        d.polygon(blade, fill=(214, 240, 242, 255))
        d.polygon([(S * 0.72, S * 0.34), (S * 0.80, S * 0.14), (S * 0.88, S * 0.14), (S * 0.84, S * 0.30)], fill=(150, 215, 225, 255))
        d.line([(S * 0.74, S * 0.36), (S * 0.92, S * 0.08)], fill=(255, 255, 255, 255), width=int(S * 0.012))
        # rear hook
        d.polygon([(S * 0.62, S * 0.40), (S * 0.50, S * 0.36), (S * 0.46, S * 0.44), (S * 0.56, S * 0.46)], fill=(120, 200, 215, 255))
        d.ellipse([S * 0.64, S * 0.34, S * 0.72, S * 0.42], fill=(45, 235, 210, 255))   # tide gem
        d.polygon([(S * 0.12, S * 0.92), (S * 0.08, S * 0.84), (S * 0.18, S * 0.86)], fill=(150, 215, 225, 255))
    out("Weapons/TideHalberd.png", outline(ss(256, halberd), 3))

    # ---- cloak 512 : south (front), east (side), north (back)
    NAVYc = (12, 38, 66, 255); NAVYd = (7, 24, 44, 255); LINE = (45, 235, 210, 255)

    def cloak_back(d, S):
        pts = [(S * 0.36, S * 0.20), (S * 0.64, S * 0.20), (S * 0.80, S * 0.88), (S * 0.20, S * 0.88)]
        d.polygon(pts, fill=NAVYc)
        d.polygon([(S * 0.36, S * 0.20), (S * 0.5, S * 0.20), (S * 0.5, S * 0.88), (S * 0.2, S * 0.88)], fill=NAVYd)
        d.line([(S * 0.5, S * 0.22), (S * 0.5, S * 0.86)], fill=LINE, width=int(S * 0.008))
        d.line([(S * 0.215, S * 0.86), (S * 0.785, S * 0.86)], fill=LINE, width=int(S * 0.014))
        for k in range(7):
            u = 0.28 + k * 0.07
            d.ellipse([S * (u - 0.008), S * (0.7 + 0.05 * math.sin(k * 1.7)), S * (u + 0.008), S * (0.7 + 0.05 * math.sin(k * 1.7) + 0.016)], fill=LINE)
        d.polygon([(S * 0.34, S * 0.19), (S * 0.66, S * 0.19), (S * 0.62, S * 0.27), (S * 0.38, S * 0.27)], fill=(20, 62, 96, 255))
    out("Apparel/AbyssCloak_north.png", outline(ss(512, cloak_back), 4))

    def cloak_front(d, S):   # worn over the shoulders: collar + two front panels
        d.polygon([(S * 0.26, S * 0.26), (S * 0.74, S * 0.26), (S * 0.80, S * 0.62), (S * 0.66, S * 0.86), (S * 0.5, S * 0.8), (S * 0.34, S * 0.86), (S * 0.20, S * 0.62)], fill=NAVYc)
        d.polygon([(S * 0.5, S * 0.28), (S * 0.66, S * 0.86), (S * 0.5, S * 0.8)], fill=NAVYd)
        d.line([(S * 0.5, S * 0.3), (S * 0.5, S * 0.8)], fill=LINE, width=int(S * 0.012))
        d.polygon([(S * 0.3, S * 0.24), (S * 0.7, S * 0.24), (S * 0.62, S * 0.34), (S * 0.38, S * 0.34)], fill=(24, 74, 110, 255))
        d.line([(S * 0.3, S * 0.25), (S * 0.7, S * 0.25)], fill=LINE, width=int(S * 0.012))
        d.ellipse([S * 0.47, S * 0.40, S * 0.53, S * 0.46], fill=(214, 240, 242, 255))
    out("Apparel/AbyssCloak_south.png", outline(ss(512, cloak_front), 4))

    def cloak_side(d, S):
        d.polygon([(S * 0.44, S * 0.24), (S * 0.62, S * 0.24), (S * 0.74, S * 0.88), (S * 0.30, S * 0.88)], fill=NAVYc)
        d.polygon([(S * 0.44, S * 0.24), (S * 0.5, S * 0.24), (S * 0.5, S * 0.88), (S * 0.30, S * 0.88)], fill=NAVYd)
        d.line([(S * 0.3, S * 0.86), (S * 0.74, S * 0.86)], fill=LINE, width=int(S * 0.014))
        d.polygon([(S * 0.42, S * 0.22), (S * 0.64, S * 0.22), (S * 0.6, S * 0.31), (S * 0.45, S * 0.31)], fill=(24, 74, 110, 255))
    out("Apparel/AbyssCloak_east.png", outline(ss(512, cloak_side), 4))

    # ---- crown 256
    def crown_front(d, S):
        d.arc([S * 0.18, S * 0.22, S * 0.82, S * 0.84], 195, 345, fill=(214, 240, 242, 255), width=int(S * 0.05))
        d.arc([S * 0.18, S * 0.22, S * 0.82, S * 0.84], 195, 345, fill=(45, 235, 210, 255), width=int(S * 0.016))
        for k, (px, ph) in enumerate(((0.30, 0.10), (0.40, 0.17), (0.5, 0.22), (0.6, 0.17), (0.7, 0.10))):
            d.polygon([(S * (px - 0.03), S * 0.32 - S * 0.02 * k % 3), (S * px, S * (0.32 - ph)), (S * (px + 0.03), S * 0.32)], fill=(236, 150, 150, 255) if k % 2 == 0 else (214, 240, 242, 255))
        d.ellipse([S * 0.47, S * 0.26, S * 0.53, S * 0.32], fill=(45, 235, 210, 255))
    out("Apparel/CantorCrown_south.png", outline(ss(256, crown_front), 3))
    out("Apparel/CantorCrown_north.png", outline(ss(256, crown_front), 3))

    def crown_side(d, S):
        d.arc([S * 0.30, S * 0.20, S * 0.80, S * 0.86], 215, 340, fill=(214, 240, 242, 255), width=int(S * 0.05))
        d.arc([S * 0.30, S * 0.20, S * 0.80, S * 0.86], 215, 340, fill=(45, 235, 210, 255), width=int(S * 0.016))
        for k, (px, ph) in enumerate(((0.44, 0.12), (0.54, 0.18), (0.64, 0.12))):
            d.polygon([(S * (px - 0.03), S * 0.30), (S * px, S * (0.30 - ph)), (S * (px + 0.03), S * 0.30)], fill=(236, 150, 150, 255) if k != 1 else (214, 240, 242, 255))
    out("Apparel/CantorCrown_east.png", outline(ss(256, crown_side), 3))

    # ---- hair 256 : pale seafoam long hair with teal tips
    def hair_tint(d, S, view):
        light = (225, 245, 244, 255); tip = (70, 205, 195, 255)
        if view == "south":
            d.pieslice([S * 0.12, S * 0.14, S * 0.88, S * 0.86], 190, 350, fill=light)
            d.polygon([(S * 0.14, S * 0.5), (S * 0.08, S * 0.74), (S * 0.18, S * 0.72), (S * 0.22, S * 0.5)], fill=tip)
            d.polygon([(S * 0.86, S * 0.5), (S * 0.92, S * 0.74), (S * 0.82, S * 0.72), (S * 0.78, S * 0.5)], fill=tip)
        elif view == "north":
            d.pieslice([S * 0.12, S * 0.14, S * 0.88, S * 0.86], 180, 360, fill=light)
            d.polygon([(S * 0.14, S * 0.5), (S * 0.2, S * 0.86), (S * 0.5, S * 0.74), (S * 0.8, S * 0.86), (S * 0.86, S * 0.5)], fill=light)
            d.polygon([(S * 0.2, S * 0.86), (S * 0.26, S * 0.78), (S * 0.34, S * 0.88)], fill=tip)
            d.polygon([(S * 0.8, S * 0.86), (S * 0.74, S * 0.78), (S * 0.66, S * 0.88)], fill=tip)
        else:
            d.pieslice([S * 0.2, S * 0.14, S * 0.84, S * 0.8], 150, 360, fill=light)
            d.polygon([(S * 0.22, S * 0.45), (S * 0.12, S * 0.88), (S * 0.34, S * 0.8), (S * 0.5, S * 0.55)], fill=light)
            d.polygon([(S * 0.12, S * 0.88), (S * 0.18, S * 0.7), (S * 0.26, S * 0.84)], fill=tip)
    for v in ("south", "east", "north"):
        out(f"Hair/CantorHair_{v}.png", outline(ss(256, lambda d, S, v=v: hair_tint(d, S, v)), 3))


# ------------------------------------------------------------------ cut-in (960x540 x 36)
def font(sz, bold=True):
    for p in ("C:/Windows/Fonts/arialbd.ttf" if bold else "C:/Windows/Fonts/arial.ttf",):
        if os.path.exists(p): return ImageFont.truetype(p, sz)
    return ImageFont.load_default()


def kfont(sz):
    p = "C:/Windows/Fonts/malgunbd.ttf"
    return ImageFont.truetype(p, sz) if os.path.exists(p) else font(sz)


def silhouette(S=(480, 540)):
    """Nerida, three-quarter view, holding the halberd. Drawn as flat dark shapes with teal rim light."""
    W, H = S; sc = 3
    im = Image.new("RGBA", (W * sc, H * sc), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    P = lambda x, y: (x * W * sc, y * H * sc)
    dark = (6, 20, 36, 255)
    # cloak (billowing)
    d.polygon([P(0.30, 0.30), P(0.62, 0.30), P(0.86, 0.72), P(0.74, 0.98), P(0.40, 0.92), P(0.10, 0.98), P(0.18, 0.62)], fill=(10, 34, 62, 255))
    d.polygon([P(0.46, 0.34), P(0.64, 0.34), P(0.80, 0.80), P(0.62, 0.95), P(0.5, 0.7)], fill=(5, 18, 34, 255))
    # body
    d.polygon([P(0.38, 0.34), P(0.56, 0.34), P(0.58, 0.62), P(0.50, 0.86), P(0.36, 0.86), P(0.34, 0.62)], fill=dark)
    # head + long hair
    d.ellipse([*P(0.38, 0.10), *P(0.56, 0.30)], fill=(238, 214, 200, 255))
    d.pieslice([*P(0.32, 0.05), *P(0.62, 0.36)], 150, 380, fill=(226, 246, 244, 255))
    d.polygon([P(0.34, 0.2), P(0.26, 0.55), P(0.36, 0.6), P(0.42, 0.3)], fill=(226, 246, 244, 255))
    d.polygon([P(0.26, 0.55), P(0.30, 0.46), P(0.34, 0.6)], fill=(70, 205, 195, 255))
    d.polygon([P(0.56, 0.18), P(0.66, 0.5), P(0.56, 0.44)], fill=(226, 246, 244, 255))
    # eye + crown
    d.line([P(0.45, 0.2), P(0.49, 0.2)], fill=(20, 150, 150, 255), width=2 * sc)
    d.arc([*P(0.36, 0.04), *P(0.60, 0.22)], 200, 340, fill=(214, 240, 242, 255), width=3 * sc)
    # halberd (diagonal across, blade at top-right)
    a, b = P(0.12, 1.0), P(0.80, 0.02)
    d.line([a, b], fill=(34, 56, 78, 255), width=7 * sc)
    d.polygon([P(0.78, 0.07), P(0.86, 0.0), P(0.98, 0.04), P(0.97, 0.18), P(0.86, 0.26), P(0.78, 0.22)], fill=(214, 240, 242, 255))
    # arm gripping
    d.polygon([P(0.52, 0.36), P(0.66, 0.44), P(0.64, 0.5), P(0.50, 0.46)], fill=dark)
    # rim light
    rim = im.filter(ImageFilter.GaussianBlur(4 * sc))
    arr = np.asarray(im.getchannel("A"), dtype=np.float32) / 255
    edge = np.clip(np.asarray(rim.getchannel("A"), dtype=np.float32) / 255, 0, 1)
    r = np.clip(arr - edge, 0, 1)
    glowl = np.zeros((H * sc, W * sc, 4), np.float32)
    glowl[..., :3] = TEAL; glowl[..., 3] = np.clip(r * 3.5, 0, 1)
    rimim = Image.fromarray((glowl * 255).astype(np.uint8), "RGBA")
    im = Image.alpha_composite(im, rimim)
    return im.resize((W, H), Image.LANCZOS)


def cutin(frames=36, W=960, H=540):
    sil = silhouette()
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    xn = xx / W * 2 - 1; yn = yy / H * 2 - 1
    big = font(84); small = font(26); kor = kfont(34)
    # ocean noise layers reused every frame
    n1 = noise(256, 12, 91); n2 = noise(256, 30, 92)
    for f in range(frames):
        t = f / (frames - 1)
        # --- background: deep sea gradient with rising light shafts
        base = np.zeros((H, W, 3), np.float32)
        gy = (yy / H)
        base[..., 0] = 0.01 + 0.03 * (1 - gy)
        base[..., 1] = 0.06 + 0.16 * (1 - gy) ** 1.4
        base[..., 2] = 0.12 + 0.26 * (1 - gy) ** 1.2
        # light shafts
        ang = xn * 0.6 + yn * 0.9
        shafts = (0.5 + 0.5 * np.sin(ang * 14 + t * 4)) ** 3 * (0.5 + 0.5 * np.sin(ang * 5 - t * 2))
        base += shafts[..., None] * np.array([0.02, 0.10, 0.12]) * (1.0 - 0.5 * gy)[..., None]
        # sweeping moon behind
        mx, my = 0.36 + 0.02 * math.sin(t * 3), -0.1
        rr = np.hypot((xn - mx) * (W / H) * 0.5, (yn - my)) * 0.9
        moon = smooth(0.34, 0.31, rr)
        base += moon[..., None] * np.array([0.55, 0.75, 0.80]) * 0.6
        base += (np.exp(-((rr - 0.35) / 0.08) ** 2) * 0.35)[..., None] * TEAL[None, None, :]
        # waves rising: stacked sine bands moving across, cresting as t grows
        for k in range(5):
            lvl = 0.98 - (0.55 + 0.1 * k) * smooth(0.05, 0.85, np.array(t)) * (1 - 0.1 * k) - 0.05 * k
            wv = lvl + 0.02 * np.sin(xn * (5 + 2 * k) + t * (6 + k) + k) + 0.012 * np.sin(xn * 17 - t * 11)
            band = smooth(wv, wv + 0.012, yn * 0.5 + 0.5)
            shade = 0.9 - 0.1 * k
            base = base * (1 - band[..., None] * 0.5) + band[..., None] * (np.array([0.02, 0.18, 0.30]) * shade)[None, None, :] * 0.5
            crest = np.exp(-(((yn * 0.5 + 0.5) - wv) / 0.006) ** 2) * 0.55
            base += crest[..., None] * FOAM[None, None, :] * 0.5
        # diagonal speed streaks
        sx = (xx * 0.8 + yy * 0.45 + t * 900) % 240
        streak = (sx < 3).astype(np.float32) * (noise(256, 9, 7)[(yy.astype(int) % 256), (xx.astype(int) % 256)] > 0.7)
        base += streak[..., None] * TEAL[None, None, :] * 0.25 * smooth(0.0, 0.3, np.array(t))
        img = Image.fromarray((np.clip(base, 0, 1) * 255).astype(np.uint8), "RGB").convert("RGBA")

        # --- title text
        lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); ld = ImageDraw.Draw(lay)
        tt = smooth(0.12, 0.40, np.array(t)).item()
        if tt > 0:
            txt = "ABYSSAL DESCENT"; sub = "심연 강하   ·   NERIDA VAEL"
            tx = 40 - int((1 - tt) * 160)
            bb = ld.textbbox((0, 0), txt, font=big)
            ld.text((tx + 4, 300 + 4), txt, font=big, fill=(2, 10, 20, int(200 * tt)))
            ld.text((tx, 300), txt, font=big, fill=(236, 255, 252, int(255 * tt)))
            ld.rectangle([tx, 300 + bb[3] + 16, tx + int((bb[2] - bb[0]) * tt), 300 + bb[3] + 20], fill=(45, 235, 210, int(255 * tt)))
            ld.text((tx + 4, 300 + bb[3] + 34), sub, font=kor, fill=(160, 235, 230, int(255 * tt)))
        img.alpha_composite(lay)

        # --- character slides in from the right with overshoot, then drifts
        e = 1 - (1 - min(1, t / 0.28)) ** 3
        cx = int(W * 0.50 - 90 + (1 - e) * 360 + t * 30)
        cy = 6 + int(4 * math.sin(t * 5))
        # trailing after-image
        if t < 0.35:
            ghost = sil.copy(); ghost.putalpha(ghost.getchannel("A").point(lambda v: int(v * 0.3 * (1 - t / 0.35))))
            img.alpha_composite(ghost, (cx - 60, cy))
        img.alpha_composite(sil, (cx, cy))

        # --- impact flash at 0.62, vignette, grain
        fl = math.exp(-((t - 0.62) / 0.025) ** 2)
        if fl > 0.02:
            white = Image.new("RGBA", (W, H), (210, 255, 250, int(150 * fl)))
            img.alpha_composite(white)
        vig = np.clip((np.hypot(xn, yn * 0.8) - 0.55) * 0.9, 0, 0.75)
        v = Image.new("RGBA", (W, H), (0, 6, 14, 0)); v.putalpha(Image.fromarray((vig * 255).astype(np.uint8)))
        img.alpha_composite(v)
        out(f"UI/CutIn/CI_{f:03d}.png", img.convert("RGB"))


def preview():
    W, H = 640, 360
    bg = Image.open(os.path.join(TEX, "UI/CutIn/CI_026.png")).convert("RGB").resize((W, H), Image.LANCZOS)
    d = ImageDraw.Draw(bg, "RGBA")
    d.rectangle([0, H - 64, W, H], fill=(2, 10, 20, 190))
    d.text((18, H - 56), "Nerida Vael — Abyssal Cantor", font=font(30), fill=(236, 255, 252, 255))
    d.text((18, H - 22), "RimWorld 1.7 · original character mod", font=font(14, False), fill=(130, 225, 220, 255))
    os.makedirs(os.path.join(ROOT, "About"), exist_ok=True)
    bg.save(os.path.join(ROOT, "About", "Preview.png"))


STEPS = {"fx": [fx_slash, fx_ripple, fx_vortex, fx_rift, fx_wave, fx_burst, fx_bubbles], "vfx": [vfx_singles],
         "ui": [ui_icons], "terrain": [tiles], "gear": [gear], "cutin": [cutin], "preview": [preview]}

if __name__ == "__main__":
    want = sys.argv[1:] or ["all"]
    for k, fns in STEPS.items():
        if "all" in want or k in want:
            for fn in fns:
                print("..", fn.__name__); fn()
    n = sum(len(fs) for _, _, fs in os.walk(TEX))
    print("textures:", n)
