"""Decode every produced .ogg, report sr/channels/duration/peak/LUFS and loop-wrap step."""
import sys, os, glob, subprocess
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import alib
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
bad = 0
for sub in ("Sfx", "Music"):
    for p in sorted(glob.glob(os.path.join(ROOT, "Assets", "Resources", "Audio", sub, "*.ogg"))):
        try:
            sr, ch = alib._read_raw(p)
        except Exception as e:
            print("FAIL", p, e); bad += 1; continue
        g = subprocess.run(["gst-discoverer-1.0", p], capture_output=True, text=True).stdout
        gok = "Duration" in g and "vorbis" in g.lower()
        n = len(ch[0]); pk = alib.db(alib.peak(ch))
        lu = alib.lufs(ch, sr) if n > 0.4 * sr else float("nan")
        wrap = max(abs(c[0] - c[-1]) for c in ch)
        print("%-28s %s %5d Hz %d ch %7.2f s  peak %5.1f dBFS  %6.1f LUFS  wrap-step %.3f  gst:%s" % (
            sub + "/" + os.path.basename(p), "ok", sr, len(ch), n / sr, pk, lu, wrap, "ok" if gok else "??"))
        if not gok: bad += 1
print("failures:", bad)
