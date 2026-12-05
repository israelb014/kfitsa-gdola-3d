"""Find musically repeating spans for building seamless loops (pure Python).

usage: python3 -I loopfind.py FILE [min_loop_s] [max_loop_s] [search_start_s] [search_end_s]

Computes chroma + band-energy features, then for every lag L looks for a window
(W seconds) where features at t and t+L match best. Prints the best candidates
as (loop_start_s, loop_len_s, similarity).  Use refine() to get sample-accurate points.
"""
import sys, os, math, cmath
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import alib

FS = 11025
N = 2048
HOP = 1024


def fft(x):
    n = len(x)
    j = 0
    a = list(x)
    for i in range(1, n):
        bit = n >> 1
        while j & bit:
            j ^= bit
            bit >>= 1
        j |= bit
        if i < j:
            a[i], a[j] = a[j], a[i]
    size = 2
    while size <= n:
        w = cmath.exp(-2j * math.pi / size)
        half = size // 2
        tw = [w ** k for k in range(half)]
        for s in range(0, n, size):
            for k in range(half):
                u = a[s + k]
                v = a[s + k + half] * tw[k]
                a[s + k] = u + v
                a[s + k + half] = u - v
        size *= 2
    return a


def features(mono44):
    x = [sum(mono44[i:i + 4]) * 0.25 for i in range(0, len(mono44) - 4, 4)]
    win = [0.5 - 0.5 * math.cos(2 * math.pi * i / N) for i in range(N)]
    # bin -> chroma / band maps
    chroma_of = []
    band_of = []
    for k in range(N // 2):
        f = k * FS / N
        if 80 < f < 4000:
            chroma_of.append(int(round(12 * math.log2(f / 261.63))) % 12)
        else:
            chroma_of.append(-1)
        band_of.append(min(23, int(24 * math.log(f / 50) / math.log(5000 / 50))) if 50 < f < 5000 else -1)
    feats = []
    for s in range(0, len(x) - N, HOP):
        spec = fft([x[s + i] * win[i] for i in range(N)])
        ch = [1e-9] * 12
        bd = [1e-9] * 24
        for k in range(1, N // 2):
            m = abs(spec[k]) ** 2
            if chroma_of[k] >= 0:
                ch[chroma_of[k]] += m
            if band_of[k] >= 0:
                bd[band_of[k]] += m
        tot = sum(ch)
        ch = [c / tot for c in ch]
        bd = [math.log10(b) for b in bd]
        mb = sum(bd) / 24
        bd = [(b - mb) * 0.15 for b in bd]
        v = ch + bd
        nrm = math.sqrt(sum(q * q for q in v)) or 1
        feats.append([q / nrm for q in v])
    return feats


def best_loops(feats, min_s, max_s, a_s, b_s, W_s=6.0, top=8):
    fps = FS / HOP
    W = int(W_s * fps)
    a, b = int(a_s * fps), min(len(feats), int(b_s * fps))
    res = []
    for L in range(int(min_s * fps), int(max_s * fps) + 1):
        best = (-1, 0)
        sims = []
        for t in range(a, b - L):
            u, v = feats[t], feats[t + L]
            sims.append(sum(p * q for p, q in zip(u, v)))
        if len(sims) < W:
            continue
        acc = sum(sims[:W])
        for i in range(len(sims) - W):
            if acc > best[0]:
                best = (acc, i)
            acc += sims[i + W] - sims[i]
        res.append((best[0] / W, (a + best[1]) / fps, L / fps))
    res.sort(reverse=True)
    out = []
    for sim, t, L in res:
        if all(abs(L - o[2]) > 1.0 for o in out):
            out.append((sim, t, L))
        if len(out) >= top:
            break
    return out


def refine(mono, t0, L, search=1200, win=4096):
    """Sample-accurate refinement of loop length by waveform correlation."""
    best = (-1e9, L)
    ref = mono[t0:t0 + win]
    eref = math.sqrt(sum(r * r for r in ref)) or 1
    for d in range(-search, search + 1, 4):
        seg = mono[t0 + L + d:t0 + L + d + win]
        c = sum(p * q for p, q in zip(ref, seg)) / (eref * (math.sqrt(sum(q * q for q in seg)) or 1))
        if c > best[0]:
            best = (c, L + d)
    c0, L1 = best
    for d in range(-4, 5):
        seg = mono[t0 + L1 + d:t0 + L1 + d + win]
        c = sum(p * q for p, q in zip(ref, seg)) / (eref * (math.sqrt(sum(q * q for q in seg)) or 1))
        if c > best[0]:
            best = (c, L1 + d)
    return best


if __name__ == "__main__":
    p = sys.argv[1]
    mn = float(sys.argv[2]) if len(sys.argv) > 2 else 30
    mx = float(sys.argv[3]) if len(sys.argv) > 3 else 140
    ch = alib.load(p)
    mono = alib.mix_down(ch) if len(ch) > 1 else ch[0]
    dur = len(mono) / alib.SR
    a = float(sys.argv[4]) if len(sys.argv) > 4 else 0
    b = float(sys.argv[5]) if len(sys.argv) > 5 else dur
    feats = features(mono)
    print(os.path.basename(p), "dur %.2f frames %d" % (dur, len(feats)))
    for sim, t, L in best_loops(feats, mn, mx, a, b):
        t0 = int(t * alib.SR) + alib.SR  # refine 1 s into the matched window
        c, Ls = refine(mono, t0, int(L * alib.SR))
        print("sim %.4f  start %.2fs  len %.3fs  -> refined len %d samples (%.4fs) corr %.3f" % (
            sim, t, L, Ls, Ls / alib.SR, c))
