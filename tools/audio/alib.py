"""Tiny pure-Python audio toolkit (no numpy): libsndfile via ctypes for I/O,
gst-launch (system GStreamer) only for resampling non-44.1 kHz sources.

Audio is represented as a list of channels, each an array('f') of floats.
"""
import array
import ctypes
import ctypes.util
import math
import os
import random
import subprocess
import tempfile

SR = 44100

# ---------------------------------------------------------------- libsndfile
_sf = ctypes.CDLL(ctypes.util.find_library("sndfile") or "libsndfile.so.1")


class SF_INFO(ctypes.Structure):
    _fields_ = [("frames", ctypes.c_int64), ("samplerate", ctypes.c_int),
                ("channels", ctypes.c_int), ("format", ctypes.c_int),
                ("sections", ctypes.c_int), ("seekable", ctypes.c_int)]


_sf.sf_open.restype = ctypes.c_void_p
_sf.sf_open.argtypes = [ctypes.c_char_p, ctypes.c_int, ctypes.POINTER(SF_INFO)]
_sf.sf_readf_float.restype = ctypes.c_int64
_sf.sf_readf_float.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_int64]
_sf.sf_writef_float.restype = ctypes.c_int64
_sf.sf_writef_float.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_int64]
_sf.sf_close.argtypes = [ctypes.c_void_p]
_sf.sf_command.argtypes = [ctypes.c_void_p, ctypes.c_int, ctypes.c_void_p, ctypes.c_int]
_sf.sf_strerror.restype = ctypes.c_char_p
_sf.sf_strerror.argtypes = [ctypes.c_void_p]

SFM_READ, SFM_WRITE = 0x10, 0x20
SF_FORMAT_WAV, SF_FORMAT_OGG = 0x010000, 0x200000
SF_FORMAT_FLOAT, SF_FORMAT_VORBIS, SF_FORMAT_PCM_16 = 0x0006, 0x0060, 0x0002
SFC_SET_VBR_ENCODING_QUALITY = 0x1300
SFC_SET_CLIPPING = 0x10C0


def _read_raw(path):
    info = SF_INFO()
    h = _sf.sf_open(path.encode(), SFM_READ, ctypes.byref(info))
    if not h:
        raise IOError("sf_open failed for %s: %s" % (path, _sf.sf_strerror(None)))
    n, ch = info.frames, info.channels
    buf = (ctypes.c_float * (n * ch))()
    got = _sf.sf_readf_float(h, buf, n)
    _sf.sf_close(h)
    inter = array.array("f", bytes(buf)[: got * ch * 4])
    chans = [inter[c::ch] for c in range(ch)]
    return info.samplerate, chans


def _resample_with_gst(path, sr):
    fd, tmp = tempfile.mkstemp(suffix=".wav")
    os.close(fd)
    try:
        subprocess.run(
            ["gst-launch-1.0", "-q", "filesrc", "location=" + path, "!", "decodebin", "!",
             "audioconvert", "!", "audioresample", "quality=10", "!",
             "audio/x-raw,format=F32LE,rate=%d" % sr, "!", "wavenc", "!",
             "filesink", "location=" + tmp], check=True)
        return _read_raw(tmp)
    finally:
        os.unlink(tmp)


def load(path, sr=SR, mono=False):
    """Decode a file -> list of float channel arrays at `sr`."""
    try:
        fsr, chans = _read_raw(path)
    except IOError:
        fsr, chans = None, None
    if fsr != sr:
        fsr, chans = _resample_with_gst(path, sr)
    if mono and len(chans) > 1:
        chans = [mix_down(chans)]
    return chans


def save(path, chans, sr=SR, quality=0.5):
    """Write OGG Vorbis (quality 0.5 == oggenc -q5) or WAV by extension."""
    ch = len(chans)
    n = len(chans[0])
    info = SF_INFO(0, sr, ch, 0, 0, 0)
    if path.endswith(".ogg"):
        info.format = SF_FORMAT_OGG | SF_FORMAT_VORBIS
    else:
        info.format = SF_FORMAT_WAV | SF_FORMAT_FLOAT
    h = _sf.sf_open(path.encode(), SFM_WRITE, ctypes.byref(info))
    if not h:
        raise IOError("sf_open(write) failed for %s: %s" % (path, _sf.sf_strerror(None)))
    if path.endswith(".ogg"):
        q = ctypes.c_double(quality)
        _sf.sf_command(h, SFC_SET_VBR_ENCODING_QUALITY, ctypes.byref(q), ctypes.sizeof(q))
    inter = array.array("f", bytes(4 * n * ch))
    for c in range(ch):
        inter[c::ch] = chans[c]
    # write in modest chunks: libvorbis allocates per-call buffers on the stack
    CH = 4096
    for s in range(0, n, CH):
        m = min(CH, n - s)
        part = inter[s * ch:(s + m) * ch]
        buf = (ctypes.c_float * (m * ch)).from_buffer(part)
        _sf.sf_writef_float(h, buf, m)
    _sf.sf_close(h)


# ---------------------------------------------------------------- basics
def zeros(n):
    return array.array("f", bytes(4 * int(n)))


def secs(x):
    return int(round(x * SR))


def mix_down(chans):
    n = len(chans[0])
    k = 1.0 / len(chans)
    out = zeros(n)
    for c in chans:
        for i in range(n):
            out[i] += c[i] * k
    return out


def peak(chans):
    return max(max(abs(min(c)), abs(max(c))) for c in chans)


def db(x):
    return 20 * math.log10(max(x, 1e-12))


def gain(sig, g):
    return array.array("f", [s * g for s in sig])


def normalize(chans, target_db=-3.0):
    p = peak(chans)
    if p <= 0:
        return chans
    g = 10 ** (target_db / 20) / p
    return [gain(c, g) for c in chans]


def trim(sig, thresh_db=-50.0, pad_ms=5, keep_tail=True):
    """Trim leading/trailing silence below threshold (relative to full scale)."""
    th = 10 ** (thresh_db / 20)
    n = len(sig)
    a = 0
    while a < n and abs(sig[a]) < th:
        a += 1
    b = n - 1
    while b > a and abs(sig[b]) < th:
        b -= 1
    pad = secs(pad_ms / 1000.0)
    a = max(0, a - pad)
    b = min(n, b + 1 + (pad * 4 if keep_tail else pad))
    return sig[a:b]


def fade(sig, fin_ms=3.0, fout_ms=15.0):
    sig = array.array("f", sig)
    n = len(sig)
    fi = min(n, secs(fin_ms / 1000.0))
    fo = min(n, secs(fout_ms / 1000.0))
    for i in range(fi):
        sig[i] *= i / fi
    for i in range(fo):
        sig[n - 1 - i] *= i / fo
    return sig


def mix(*parts):
    """mix((sig, offset_seconds, gain), ...) into one signal."""
    n = max(secs(off) + len(s) for s, off, g in parts)
    out = zeros(n)
    for s, off, g in parts:
        o = secs(off)
        for i in range(len(s)):
            out[o + i] += s[i] * g
    return out


def concat(*sigs):
    out = array.array("f")
    for s in sigs:
        out.extend(s)
    return out


def resample_speed(sig, ratio):
    """Varispeed: ratio>1 = higher pitch & shorter (linear interpolation)."""
    n = len(sig)
    m = int(n / ratio)
    out = zeros(m)
    for i in range(m):
        x = i * ratio
        j = int(x)
        f = x - j
        a = sig[j] if j < n else 0.0
        b = sig[j + 1] if j + 1 < n else 0.0
        out[i] = a + (b - a) * f
    return out


def semis(st):
    return 2 ** (st / 12.0)


def reverse(sig):
    return array.array("f", reversed(sig))


def lowpass(sig, cutoff):
    """One-pole low-pass."""
    a = math.exp(-2 * math.pi * cutoff / SR)
    out = zeros(len(sig))
    y = 0.0
    for i, x in enumerate(sig):
        y = (1 - a) * x + a * y
        out[i] = y
    return out


def highpass(sig, cutoff):
    lp = lowpass(sig, cutoff)
    return array.array("f", [x - l for x, l in zip(sig, lp)])


def biquad(sig, b0, b1, b2, a1, a2):
    out = zeros(len(sig))
    x1 = x2 = y1 = y2 = 0.0
    for i, x in enumerate(sig):
        y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, x, y1, y
        out[i] = y
    return out


def bandpass(sig, f0, q=1.0):
    w = 2 * math.pi * f0 / SR
    al = math.sin(w) / (2 * q)
    a0 = 1 + al
    return biquad(sig, al / a0, 0.0, -al / a0, -2 * math.cos(w) / a0, (1 - al) / a0)


def soft_clip(sig, drive=1.0):
    return array.array("f", [math.tanh(s * drive) for s in sig])


# ---------------------------------------------------------------- synthesis
def env_adsr(n, a, d, s_lvl, r):
    """Envelope of n samples; a,d,r in seconds (release at end)."""
    A, D, R = secs(a), secs(d), secs(r)
    out = zeros(n)
    for i in range(n):
        if i < A:
            v = i / max(1, A)
        elif i < A + D:
            v = 1 - (1 - s_lvl) * (i - A) / max(1, D)
        else:
            v = s_lvl
        if i > n - R:
            v *= max(0.0, (n - i) / max(1, R))
        out[i] = v
    return out


def env_exp(n, tau, attack=0.002):
    A = secs(attack)
    out = zeros(n)
    k = 1.0 / max(1, secs(tau))
    for i in range(n):
        v = math.exp(-(i - A) * k) if i >= A else i / max(1, A)
        out[i] = v
    return out


def osc(freq_fn, dur, shape="sine", phase=0.0):
    """freq_fn(t) -> Hz (or a constant). Returns signal of dur seconds."""
    n = secs(dur)
    out = zeros(n)
    ph = phase
    const = not callable(freq_fn)
    for i in range(n):
        f = freq_fn if const else freq_fn(i / SR)
        ph += f / SR
        ph -= int(ph)
        if shape == "sine":
            v = math.sin(2 * math.pi * ph)
        elif shape == "tri":
            v = 4 * abs(ph - 0.5) - 1
        elif shape == "square":
            v = 1.0 if ph < 0.5 else -1.0
        elif shape == "saw":
            v = 2 * ph - 1
        else:
            raise ValueError(shape)
        out[i] = v
    return out


def noise(dur, seed=1):
    rnd = random.Random(seed)
    return array.array("f", [rnd.uniform(-1, 1) for _ in range(secs(dur))])


def mul(a, b):
    return array.array("f", [x * y for x, y in zip(a, b)])


# ---------------------------------------------------------------- loudness (BS.1770 / EBU R128)
def _kweight(sig, sr=SR):
    # pre-filter (high shelf) and RLB high-pass, coefficients via bilinear design
    f0, G, Q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    K = math.tan(math.pi * f0 / sr)
    Vh = 10 ** (G / 20)
    Vb = Vh ** 0.4996667741545416
    a0 = 1 + K / Q + K * K
    b0 = (Vh + Vb * K / Q + K * K) / a0
    b1 = 2 * (K * K - Vh) / a0
    b2 = (Vh - Vb * K / Q + K * K) / a0
    a1 = 2 * (K * K - 1) / a0
    a2 = (1 - K / Q + K * K) / a0
    s1 = biquad(sig, b0, b1, b2, a1, a2)
    f0, Q = 38.13547087602444, 0.5003270373238773
    K = math.tan(math.pi * f0 / sr)
    a0 = 1 + K / Q + K * K
    return biquad(s1, 1.0, -2.0, 1.0, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0)


def lufs(chans, sr=SR):
    """Integrated loudness (gated) in LUFS."""
    kw = [_kweight(c, sr) for c in chans]
    blk = int(0.4 * sr)
    hop = int(0.1 * sr)
    n = len(kw[0])
    # cumulative energy per channel for speed
    zs = []
    for k in kw:
        acc = 0.0
        cum = array.array("d", [0.0])
        for x in k:
            acc += x * x
            cum.append(acc)
        zs.append(cum)
    energies = []
    i = 0
    while i + blk <= n:
        e = sum((cum[i + blk] - cum[i]) / blk for cum in zs)
        energies.append(e)
        i += hop
    if not energies:
        e = sum(cum[n] / max(1, n) for cum in zs)
        return -0.691 + 10 * math.log10(max(e, 1e-12))
    L = lambda e: -0.691 + 10 * math.log10(max(e, 1e-12))
    g1 = [e for e in energies if L(e) > -70]
    if not g1:
        return -70.0
    rel = L(sum(g1) / len(g1)) - 10
    g2 = [e for e in g1 if L(e) > rel]
    return L(sum(g2) / len(g2))


def true_peak_approx(chans):
    """4x linear-interp oversampled peak (cheap approximation)."""
    p = 0.0
    for c in chans:
        prev = 0.0
        for x in c:
            for k in (0.25, 0.5, 0.75):
                v = abs(prev + (x - prev) * k)
                if v > p:
                    p = v
            if abs(x) > p:
                p = abs(x)
            prev = x
    return p
