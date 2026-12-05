"""Rough structural analysis of a music file: RMS profile (1 s), head/tail detail, tempo estimate."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import alib
p = sys.argv[1]
ch = alib.load(p)
m = alib.mix_down(ch) if len(ch) > 1 else ch[0]
sr = alib.SR
hop = sr // 100
env = []
for i in range(0, len(m) - hop, hop):
    s = 0.0
    for x in m[i:i + hop]:
        s += x * x
    env.append(math.sqrt(s / hop))
dbs = [alib.db(e) for e in env]
print(os.path.basename(p), "dur %.2f" % (len(m) / sr))
# 1-second profile
prof = []
for k in range(0, len(dbs), 100):
    seg = env[k:k + 100]
    prof.append("%d" % round(alib.db(math.sqrt(sum(e * e for e in seg) / len(seg)))))
print("1s RMS dB:", " ".join(prof))
print("head 10ms dB:", " ".join("%d" % round(d) for d in dbs[:60]))
print("tail 10ms dB:", " ".join("%d" % round(d) for d in dbs[-60:]))
# tempo: autocorrelation of onset (positive diff of log energy)
on = [max(0.0, dbs[i] - dbs[i - 1]) for i in range(1, len(dbs))]
mu = sum(on) / len(on)
on = [o - mu for o in on]
best = []
for lag in range(25, 151):  # 40..240 BPM at 100 Hz frames
    c = sum(on[i] * on[i + lag] for i in range(len(on) - lag))
    best.append((c, lag))
best.sort(reverse=True)
print("tempo candidates (BPM):", ", ".join("%.1f" % (6000.0 / l) for c, l in best[:6]))
