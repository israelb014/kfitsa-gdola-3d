"""Print duration / sr / channels / peak / (optional) LUFS for files given as args."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import alib
do_lufs = "--lufs" in sys.argv
for p in [a for a in sys.argv[1:] if not a.startswith("--")]:
    try:
        sr, ch = alib._read_raw(p)
    except Exception as e:
        print("ERR", p, e); continue
    d = len(ch[0]) / sr
    pk = alib.db(alib.peak(ch))
    extra = ""
    if do_lufs:
        extra = " %.1f LUFS" % alib.lufs(ch, sr)
    print("%-40s %6.2fs %5d %d ch peak %6.1f dB%s" % (os.path.basename(p), d, sr, len(ch), pk, extra))
