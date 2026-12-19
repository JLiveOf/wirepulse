"""Offline calibration reference for Centurion (NumPy only, outside the app).
Dynamic beat path based on Ellis (2007), https://www.ee.columbia.edu/~dpwe/pubs/Ellis07-beattrack.pdf
"""
import numpy as np


def detect_beats(x: np.ndarray, sr: int, bpm_bounds: tuple[float, float] = (60., 180.),
                 alpha: float = 100.) -> tuple[float, np.ndarray]:
    empty = (0., np.empty(0))
    x = np.asarray(x, dtype=np.float32)
    if x.ndim == 2:
        x = x.mean(axis=1)
    if x.ndim != 1 or sr <= 0 or not 0 < bpm_bounds[0] < bpm_bounds[1] or alpha <= 0:
        raise ValueError("Expected mono or frames × channels, positive rate, tempo bounds and penalty")
    if len(x) < 2 * sr or not np.isfinite(x).all():
        return empty
    peak = np.max(np.abs(x))
    if peak < 1e-8:
        return empty
    size, hop = 2048, 512
    dt = hop / sr
    frames = np.lib.stride_tricks.sliding_window_view(
        np.pad(x / peak, size // 2), size)[::hop]
    window = np.hanning(size)
    onset = np.zeros(len(frames))
    # Bound temporary spectral memory even for a whole album.
    last = None
    for i in range(0, len(frames), 256):
        block = np.log1p(100 * np.abs(np.fft.rfft(frames[i:i+256] * window)))
        delta = np.diff(block, axis=0, prepend=block[:1] if last is None else last)
        onset[i:i+len(block)] = np.maximum(delta, 0).sum(axis=1)
        last = block[-1:]
    width = max(1, round(.5 / dt))
    onset = np.maximum(0, onset - np.convolve(onset, np.ones(width)/width, "same"))
    if onset.std() < 1e-8 or np.count_nonzero(onset > .1 * onset.max()) < 2:
        return empty
    onset /= onset.max()
    lo = max(2, round(60 / (bpm_bounds[1] * dt)))
    hi = min(len(onset)-2, round(60 / (bpm_bounds[0] * dt)))
    if hi <= lo:
        return empty
    lags = np.arange(lo, hi+1)
    corr = np.array([onset[k:] @ onset[:-k] for k in range(lo-1, hi+2)])
    prior = np.exp(-.5 * (np.log2(60 / (lags * dt * 120)) / .8)**2)
    k = np.argmax(corr[1:-1] * prior) + 1
    a, b, c = corr[k-1:k+2]
    if b <= 1e-8:
        return empty
    tau = float(lags[k-1])
    if a + c < 2*b:
        tau += np.clip(.5*(a-c)/(a-2*b+c), -.5, .5)
    sigma = tau/32
    radius = int(np.ceil(3*sigma))
    kernel = np.exp(-.5*(np.arange(-radius, radius+1)/sigma)**2)
    smooth = np.convolve(onset, kernel/kernel.sum(), "same")
    score = np.zeros(len(onset))
    prev = np.full(len(onset), -1, dtype=int)
    offsets = np.arange(max(1, round(.5*tau)), round(2*tau)+1)
    penalty = alpha * np.log(offsets/tau)**2
    for n, value in enumerate(smooth):
        score[n] = value
        length = min(len(offsets), n-offsets[0]+1)
        if length <= 0:
            continue
        choices = score[n-offsets[:length]] - penalty[:length]
        j = choices.argmax()
        if choices[j] > 0:
            score[n] += choices[j]
            prev[n] = n-offsets[j]
    start = max(0, len(score)-round(2*tau))
    n = start + score[start:].argmax()
    path = []
    while n >= 0:
        path.append(n)
        n = prev[n]
    if len(path) < 2:
        return empty
    times = np.asarray(path[::-1]) * dt
    # Centered Hann flux leads a sharp attack. Refine within that window,
    # interpolating missing attacks across short rests.
    transients = np.abs(np.diff(x, prepend=x[0]))
    threshold = .05 * transients.max()
    refined = np.full(len(times), np.nan)
    for i, t in enumerate(times):
        begin = max(0, round(t*sr)-hop)
        segment = transients[begin:round(t*sr)+size//2]
        if len(segment) and segment.max() > threshold:
            refined[i] = (begin + segment.argmax()) / sr
    valid = np.flatnonzero(np.isfinite(refined))
    if len(valid) >= 2:
        times = np.interp(np.arange(valid[0], valid[-1]+1), valid, refined[valid])
    # Fit the beat period across the path, avoiding integer-hop tempo bias.
    period = (times[-1]-times[0])/(len(times)-1)
    if abs(period/dt-tau) > .05*tau:
        period = tau*dt
    return float(np.clip(60/period, *bpm_bounds)), times
