"""Quick descriptors for short sounds: trimmed duration, peak time, ZCR (brightness proxy, Hz),
ZCR in thirds (pitch/brightness trend), envelope (RMS dB in 8 slices)."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import alib
for p in sys.argv[1:]:
    try:
        ch = alib.load(p)
    except Exception as e:
        print("ERR", p, e); continue
    m = alib.mix_down(ch) if len(ch) > 1 else ch[0]
    pk = alib.peak([m])
    t = alib.trim(m, alib.db(pk) - 40, pad_ms=0, keep_tail=False)
    n = len(t)
    if n < 100:
        print("%-34s silent" % os.path.basename(p)); continue
    def zcr(s):
        z = sum(1 for i in range(1, len(s)) if (s[i - 1] < 0) != (s[i] < 0))
        return z * alib.SR / 2 / max(1, len(s))
    th = n // 3
    env = []
    for k in range(8):
        seg = t[k * n // 8:(k + 1) * n // 8]
        env.append(round(alib.db(math.sqrt(sum(x * x for x in seg) / max(1, len(seg))) / pk)))
    imax = max(range(n), key=lambda i: abs(t[i]))
    print("%-34s %5.2fs pk%5.1f pkT %.2f zcr %5d [%5d %5d %5d] env %s" % (
        os.path.basename(p)[:34], n / alib.SR, alib.db(pk), imax / alib.SR, zcr(t), zcr(t[:th]), zcr(t[th:2 * th]), zcr(t[2 * th:]), env))
