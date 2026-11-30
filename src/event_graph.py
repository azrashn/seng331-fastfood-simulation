"""Event graph of the fast-food model (issue #2).

Single source for both outputs so they never drift apart:
    docs/event-graph.drawio  (editable in diagrams.net)
    docs/event-graph.png     (embedded in the notebook)

Run from the repo root:  python src/event_graph.py
"""

from pathlib import Path
from xml.sax.saxutils import escape

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import Ellipse, FancyArrowPatch  # noqa: E402

DOCS = Path(__file__).resolve().parent.parent / "docs"

NODE_W, NODE_H = 150, 64

# name -> (center x, center y) in draw.io pixels (y grows downward)
NODES = {
    "Run": (100, 260),
    "Arr_W": (340, 130),
    "Arr_D": (340, 390),
    "StartOrder": (600, 260),
    "EndOrder": (860, 260),
    "StartFulfill(k)": (1130, 260),
    "EndFulfill(k)": (1400, 260),
}

# Each edge: source, target, delay, condition, label position,
# matplotlib arc curvature, draw.io waypoints.
# delay None = zero delay; cond None = unconditional.
EDGES = [
    dict(src="Run", dst="Arr_W", delay="t_aW", cond=None,
         label=(205, 175), rad=0.0, pts=[]),
    dict(src="Run", dst="Arr_D", delay="t_aD", cond=None,
         label=(205, 345), rad=0.0, pts=[]),
    dict(src="Arr_W", dst="Arr_W", delay="t_aW", cond=None,
         label=(340, 28), loop="up", pts=[(300, 55), (380, 55)]),
    dict(src="Arr_D", dst="Arr_D", delay="t_aD", cond=None,
         label=(340, 492), loop="down", pts=[(300, 465), (380, 465)]),
    dict(src="Arr_W", dst="StartOrder", delay=None, cond="B_order < c",
         label=(500, 168), rad=0.0, pts=[]),
    dict(src="Arr_D", dst="StartOrder", delay=None, cond="B_order < c",
         label=(500, 352), rad=0.0, pts=[]),
    dict(src="StartOrder", dst="EndOrder", delay="t_o",
         cond=None, note="k = sıradaki müşterinin kanalı",
         label=(730, 150), rad=-0.35, pts=[(730, 210)]),
    dict(src="EndOrder", dst="StartOrder", delay=None, cond="Q_order > 0",
         label=(730, 342), rad=-0.35, pts=[(730, 310)]),
    dict(src="EndOrder", dst="StartFulfill(k)", delay=None, cond="B_k < s_k",
         label=(995, 238), rad=0.0, pts=[]),
    dict(src="StartFulfill(k)", dst="EndFulfill(k)", delay="t_f", cond=None,
         label=(1265, 158), rad=-0.35, pts=[(1265, 210)]),
    dict(src="EndFulfill(k)", dst="StartFulfill(k)", delay=None, cond="Q_k > 0",
         label=(1265, 342), rad=-0.35, pts=[(1265, 310)]),
]

LEGEND = [
    "t_aW ~ Üstel(ort. 2.5 dk), t_aD ~ Üstel(ort. 3 dk)  (baz senaryo)",
    "t_o ~ Üçgen(1, 2, 3) dk,  t_f ~ max(0, Normal(5, 1.5)) dk",
    "c = sipariş alıcı sayısı (2, 3, 4);  s_k = kanal k'nin çalışan sayısı (2);  k ∈ {W, D}",
    "Kenar üstü: gecikme (yoksa 0).  Kesikli çizgi + ( ): koşullu kenar, yalnızca koşul doğruysa planlanır.",
]


def edge_label(e):
    lines = []
    if e["delay"]:
        lines.append(e["delay"])
    if e.get("note"):
        lines.append("{" + e["note"] + "}")
    if e["cond"]:
        lines.append("(" + e["cond"] + ")")
    return "\n".join(lines)


# ---------------------------------------------------------------- draw.io

def write_drawio(path):
    cells = ['<mxCell id="0"/>', '<mxCell id="1" parent="0"/>']
    ids = {}
    for i, (name, (x, y)) in enumerate(NODES.items()):
        ids[name] = f"n{i}"
        cells.append(
            f'<mxCell id="n{i}" value="{escape(name)}" '
            'style="ellipse;whiteSpace=wrap;html=1;fillColor=#ffffff;'
            'strokeColor=#000000;fontSize=14;" vertex="1" parent="1">'
            f'<mxGeometry x="{x - NODE_W / 2}" y="{y - NODE_H / 2}" '
            f'width="{NODE_W}" height="{NODE_H}" as="geometry"/></mxCell>'
        )
    for i, e in enumerate(EDGES):
        dashed = "dashed=1;" if e["cond"] else ""
        curved = "curved=1;" if e["pts"] else ""
        pts = "".join(f'<mxPoint x="{x}" y="{y}"/>' for x, y in e["pts"])
        label = escape(edge_label(e)).replace("\n", "&#xa;")
        cells.append(
            f'<mxCell id="e{i}" value="{label}" '
            f'style="endArrow=block;html=0;fontSize=12;{dashed}{curved}'
            'labelBackgroundColor=#ffffff;" edge="1" parent="1" '
            f'source="{ids[e["src"]]}" target="{ids[e["dst"]]}">'
            '<mxGeometry relative="1" as="geometry">'
            f'<Array as="points">{pts}</Array></mxGeometry></mxCell>'
        )
    legend = escape("\n".join(LEGEND)).replace("\n", "&#xa;")
    cells.append(
        f'<mxCell id="legend" value="{legend}" '
        'style="text;html=0;align=left;verticalAlign=top;fontSize=12;" '
        'vertex="1" parent="1">'
        '<mxGeometry x="40" y="540" width="900" height="80" as="geometry"/>'
        "</mxCell>"
    )
    xml = (
        '<mxfile host="python"><diagram id="event-graph" name="Event Graph">'
        '<mxGraphModel dx="1500" dy="650" grid="1" gridSize="10" '
        'pageWidth="1500" pageHeight="650"><root>'
        + "".join(cells)
        + "</root></mxGraphModel></diagram></mxfile>\n"
    )
    path.write_text(xml, encoding="utf-8")


# ---------------------------------------------------------------- PNG

def _boundary(name, toward):
    """Point on the node ellipse in the direction of `toward`."""
    cx, cy = NODES[name]
    dx, dy = toward[0] - cx, toward[1] - cy
    a, b = NODE_W / 2, NODE_H / 2
    t = 1 / ((dx / a) ** 2 + (dy / b) ** 2) ** 0.5
    return cx + dx * t, cy + dy * t


def write_png(path):
    fig, ax = plt.subplots(figsize=(15, 6.5), dpi=150)
    ax.set_xlim(0, 1500)
    ax.set_ylim(650, 0)
    ax.set_aspect("equal")
    ax.axis("off")

    for name, (x, y) in NODES.items():
        ax.add_patch(Ellipse((x, y), NODE_W, NODE_H, fill=False, lw=1.6))
        ax.text(x, y, name, ha="center", va="center", fontsize=12)

    for e in EDGES:
        style = dict(arrowstyle="-|>", mutation_scale=16, lw=1.4,
                     linestyle="--" if e["cond"] else "-", color="black")
        if "loop" in e:
            cx, cy = NODES[e["src"]]
            sign = -1 if e["loop"] == "up" else 1
            a = (cx - 35, cy + sign * NODE_H / 2 * 0.85)
            b = (cx + 35, cy + sign * NODE_H / 2 * 0.85)
            rad = -1.6 if e["loop"] == "up" else 1.6
            ax.add_patch(FancyArrowPatch(
                a, b, connectionstyle=f"arc3,rad={rad}", **style))
        else:
            a = _boundary(e["src"], NODES[e["dst"]])
            b = _boundary(e["dst"], NODES[e["src"]])
            if e["rad"]:
                # leave/enter from top for forward arcs, bottom for return arcs
                sx, sy = NODES[e["src"]]
                dx, dy = NODES[e["dst"]]
                off = -NODE_H / 2 if sx < dx else NODE_H / 2
                a = (sx + (25 if sx < dx else -25), sy + off)
                b = (dx - (25 if sx < dx else -25), dy + off)
            ax.add_patch(FancyArrowPatch(
                a, b, connectionstyle=f"arc3,rad={e['rad']}",
                shrinkA=0, shrinkB=0, **style))
        ax.text(*e["label"], edge_label(e), ha="center", va="center",
                fontsize=10.5, linespacing=1.3,
                bbox=dict(boxstyle="square,pad=0.15", fc="white", ec="none"))

    ax.text(40, 545, "\n".join(LEGEND), ha="left", va="top", fontsize=10.5,
            linespacing=1.5)
    fig.tight_layout(pad=0.3)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


if __name__ == "__main__":
    write_drawio(DOCS / "event-graph.drawio")
    write_png(DOCS / "event-graph.png")
    print("wrote", DOCS / "event-graph.drawio", "and", DOCS / "event-graph.png")
