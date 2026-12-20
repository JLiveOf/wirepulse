"""Unpack the original Gaia geometry and embedded textures for the native renderer."""
from pathlib import Path
import base64
import json
import struct
import sys

source = Path(__file__).resolve().parents[1] / 'desktop/Assets/Hibiki3D'
output = Path(sys.argv[1])
output.mkdir(parents=True, exist_ok=True)
for name, size in [('earth', 1), ('moon', .24)]:
    text = (source / (name+'.js')).read_text()
    radius, *buffers = json.loads(text[text.index('['):text.rindex(']')+1])
    xyz, uv, indices, texture = map(base64.b64decode, buffers)
    header = struct.pack('<IIf', len(xyz)//12, len(indices)//2, size/radius)
    (output / (name+'.mesh')).write_bytes(header + xyz + uv + indices)
    (output / (name+'.png')).write_bytes(texture)
