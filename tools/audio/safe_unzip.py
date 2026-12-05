"""Safely extract a zip (no absolute paths / '..' / symlinks) into a destination folder."""
import sys, zipfile, os
src, dst = sys.argv[1], sys.argv[2]
os.makedirs(dst, exist_ok=True)
root = os.path.realpath(dst)
with zipfile.ZipFile(src) as z:
    for m in z.infolist():
        target = os.path.realpath(os.path.join(dst, m.filename))
        if not target.startswith(root + os.sep) or (m.external_attr >> 16) & 0o170000 == 0o120000:
            print("SKIP", m.filename); continue
        z.extract(m, dst)
print("ok", src)
