"""Crude autocorrelation pitch track (per 50 ms) to judge rising/falling melodies. Prints MIDI note names."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import alib
NAMES = "C C# D D# E F F# G G# A A# B".split()
for p in sys.argv[1:]:
    ch = alib.load(p); m = alib.mix_down(ch) if len(ch) > 1 else ch[0]
    x = [sum(m[i:i + 2]) / 2 for i in range(0, len(m) - 2, 2)]  # 22.05 kHz
    sr = alib.SR / 2; W = 1024; out = []
    for s in range(0, len(x) - W, int(0.05 * sr)):
        seg = x[s:s + W]; e = sum(v * v for v in seg)
        if e < 1e-3: out.append("."); continue
        best = (0, 0)
        for lag in range(int(sr / 1000), int(sr / 80)):
            c = sum(seg[i] * seg[i + lag] for i in range(0, W - lag, 2))
            if c > best[0]: best = (c, lag)
        if best[0] < 0.3 * e / 2: out.append("?"); continue
        f = sr / best[1]; n = int(round(69 + 12 * math.log2(f / 440)))
        out.append(NAMES[n % 12] + str(n // 12 - 1))
    print(os.path.basename(p), " ".join(out))
