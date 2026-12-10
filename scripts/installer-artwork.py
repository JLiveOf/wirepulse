"""Regenerate the installer artwork with resvg-py 0.5.0 (build-time only)."""
import math
from pathlib import Path

from resvg_py import svg_to_bytes


ROOT = Path(__file__).resolve().parents[1]
# Match the segment distribution and orbital geometry of macos/make-icon.ts.
SEGMENTS = [3, 4, 3, 6, 8, 6, 4, 5, 8, 11, 9, 7, 5, 8, 6, 4]
COLORS = ("#8cff26", "#f1e63b", "#ff3c5e")


def artwork(path, width, height, finder=False):
    radius = height * 0.59
    x, y = width * .88, height * .78
    lines = []
    for i in range(1, 10):
        rx = radius * math.sin(i * math.pi / 10)
        lines.append(f'<ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{radius}"/>')
    for j in range(-3, 4):
        offset = j * radius / 3.5
        rx = math.sqrt(radius ** 2 - offset ** 2)
        lines.append(f'<ellipse cx="{x}" cy="{y + offset}" rx="{rx}" ry="{radius * .105}"/>')
    grid = "".join(lines)
    spectrum = []
    for row, segments in enumerate(SEGMENTS):
        for i in range(segments):
            color = COLORS[0 if i < 4 else 1 if i < 7 else 2]
            left = width * (.035 + i * .013)
            top = height * (.08 + row * .053)
            spectrum.append(f'<rect x="{left}" y="{top}" width="{width * .009}" height="{height * .029}" fill="{color}"/>')
    arrow = (f'<path d="M {width*.45} {height*.48} h {width*.095} m {-width*.024} {-height*.041} '
             f'l {width*.024} {height*.041} l {-width*.024} {height*.041}" fill="none" stroke="#f4f7ff" '
             'stroke-width="5" stroke-linecap="round" stroke-linejoin="round"/>') if finder else ""
    svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}">
      <defs>
        <linearGradient id="navy" x2="95%" y2="100%"><stop stop-color="#1b395c"/><stop offset="1" stop-color="#080c1a"/></linearGradient>
        <radialGradient id="haze"><stop stop-color="#ff1643" stop-opacity=".23"/><stop offset="1" stop-color="#ff1643" stop-opacity="0"/></radialGradient>
        <filter id="glow"><feGaussianBlur stdDeviation="{height * .007}"/></filter>
      </defs>
      <rect width="100%" height="100%" fill="url(#navy)"/>
      <circle cx="{x}" cy="{y}" r="{radius*1.35}" fill="url(#haze)"/>
      <g transform="rotate(-7 {x} {y})" fill="none" stroke="#ff315b" opacity="{'.96' if finder else '.60'}">
        <g filter="url(#glow)" stroke-width="{height*.018}">{grid}</g>
        <g stroke-width="{height*.005}">{grid}</g>
      </g>
      <g opacity="{'.96' if finder else '.64'}">{"".join(spectrum)}</g>
      {arrow}
    </svg>'''
    path.write_bytes(svg_to_bytes(svg_string=svg))


if __name__ == "__main__":
    artwork(ROOT / "desktop/packaging/windows/WizardBackground.png", 1491, 1080)
    artwork(ROOT / "macos/packaging/FinderBackground.png", 760, 460, finder=True)
