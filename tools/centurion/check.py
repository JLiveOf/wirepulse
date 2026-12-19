from reference import detect_beats
import numpy as np

sr = 22050
for bpm in (95, 120, 150):
    for rest in (False, True):
        x = np.zeros(24 * sr, dtype=np.float32)
        beats = np.arange(.5, 23.8, 60 / bpm)
        hits = np.delete(beats, np.s_[12:16]) if rest else beats
        x[np.rint(hits*sr).astype(int)] = 1
        measured, times = detect_beats(x, sr)
        errors = np.min(np.abs(times[:, None]-beats), axis=0)
        print(bpm, rest, round(measured, 2), "max error ms", round(errors.max()*1000, 2))
        assert abs(bpm-measured)<1 and errors.max()<.025
for x in (np.zeros(sr*3), np.ones(sr), np.zeros(0)):
    measured, times = detect_beats(x, sr)
    assert measured == 0 and not len(times)
