"""Bound the digital level of every bundled UI sound.

This verifies PCM levels, not acoustic SPL: 75 dB SPL depends on the user's
speaker gain and requires a calibrated sound-level meter at the listening spot.
"""
import array
import math
import sys
import wave
from pathlib import Path

PEAK_LIMIT = -12.0
RMS_LIMIT = -25.0
ASSETS = Path(__file__).resolve().parents[1] / "desktop" / "Assets"


def db(value):
    return 20 * math.log10(max(value, 1e-12))


def inspect(path, apply=False):
    with wave.open(str(path), "rb") as source:
        params = source.getparams()
        if params.sampwidth != 2 or params.comptype != "NONE":
            raise ValueError(f"Unsupported UI PCM format: {path}")
        samples = array.array("h", source.readframes(params.nframes))
    if sys.byteorder != "little":
        samples.byteswap()
    peak = max(abs(value) for value in samples) / 32768
    rms = math.sqrt(sum(value * value for value in samples) / len(samples)) / 32768
    gain = min(1.0, 10 ** ((PEAK_LIMIT - db(peak)) / 20),
               10 ** ((RMS_LIMIT - db(rms)) / 20))
    if apply and gain < 1:
        samples = array.array("h", (max(-32768, min(32767, round(value * gain))) for value in samples))
        if sys.byteorder != "little":
            samples.byteswap()
        with wave.open(str(path), "wb") as target:
            target.setparams(params)
            target.writeframes(samples.tobytes())
        return inspect(path)
    print(f"{path.name}: peak {db(peak):.1f} dBFS, RMS {db(rms):.1f} dBFS")
    if gain < 0.999:
        raise ValueError(f"{path.name} exceeds UI audio headroom")


if __name__ == "__main__":
    for path in sorted(ASSETS.glob("*.wav")):
        inspect(path, apply="--apply" in sys.argv)
