"""Per-second waveform correlation between t and t+L (to choose loop start), and onset peaks near a time.
usage: loopcheck.py FILE L_samples [t_from t_to] [--onsets T]"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import alib
p, L = sys.argv[1], int(sys.argv[2])
ch = alib.load(p); m = alib.mix_down(ch) if len(ch) > 1 else ch[0]; SR = alib.SR
if "--onsets" in sys.argv:
    T = float(sys.argv[sys.argv.index("--onsets") + 1])
    hop = 441
    a = int((T - 2) * SR)
    e = []
    for i in range(a, a + 4 * SR, hop):
        e.append(sum(x * x for x in m[i:i + hop]))
    on = [(max(0, math.log10(e[i] + 1e-9) - math.log10(e[i - 1] + 1e-9)), (a + i * hop) / SR) for i in range(1, len(e))]
    on.sort(reverse=True)
    print("onsets near %.2f:" % T, ", ".join("%.3f(%.2f)" % (t, v) for v, t in on[:10]))
    sys.exit()
t0 = float(sys.argv[3]) if len(sys.argv) > 3 else 0; t1 = float(sys.argv[4]) if len(sys.argv) > 4 else (len(m) - L) / SR
out = []
t = t0
while t < t1 and int(t * SR) + L + SR < len(m):
    i = int(t * SR); a = m[i:i + SR]; b = m[i + L:i + L + SR]
    ea = math.sqrt(sum(x * x for x in a)) or 1; eb = math.sqrt(sum(x * x for x in b)) or 1
    out.append("%d:%.2f" % (t, sum(x * y for x, y in zip(a, b)) / (ea * eb)))
    t += 1
print(" ".join(out))
