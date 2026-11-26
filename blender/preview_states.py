"""Renders the props in the states Unity puts them in, which the build's own preview sheets cannot show.

    blender -b --python blender/preview_states.py -- OUT_DIR

Unity shows and hides a part by scaling its bone, so at rest every part of a
prop is on show at once: all nine heads in the tester's muzzle, the shield
whole, burning and burnt. This poses the saved `.blend` sources the way Unity
would and writes one sheet per prop:

* `tester-heads.png`: each head alone, from the front quarter, the side and the wearer's eye.
* `tester-wearer.png`: the tester as its wearer sees it, pips lit and half spent, and firing.
* `shots-each.png`: each thing the tester launches, alone.
* `shield-stages.png`: whole, the three scorch stages, burnt to ash, and a hit.
* `range-states.png`: at rest, both targets knocked over, and both popping.
* `pouch-views.png`: the pouch from four sides.

Nothing here is exported; the sources are only read.
"""

import contextlib
import math
import pathlib
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))

import bpy
import numpy
from mathutils import Euler, Vector

import build_props
import wirenook_props as kit

BLENDS = pathlib.Path(__file__).resolve().parent
TILE = 520


def pose(rig, spec, hidden=(), turned=None, moved=None):
    """Puts every bone at rest, then hides, turns and moves the parts named."""
    for bone in rig.pose.bones:
        bone.rotation_mode = "XYZ"
        bone.scale = (1.0, 1.0, 1.0)
        bone.rotation_euler = (0.0, 0.0, 0.0)
        bone.location = (0.0, 0.0, 0.0)
    for part in hidden:
        rig.pose.bones[spec.bone(part)].scale = (0.0, 0.0, 0.0)
    for part, angles in (turned or {}).items():
        rig.pose.bones[spec.bone(part)].rotation_euler = Euler(angles)
    for part, offset in (moved or {}).items():
        rig.pose.bones[spec.bone(part)].location = offset
    bpy.context.view_layer.update()


def part_points(obj, spec, parts):
    """Rest positions of the vertices of the given parts (None: the root)."""
    groups = {obj.vertex_groups[spec.bone(part)].index for part in parts}
    return [obj.matrix_world @ vertex.co for vertex in obj.data.vertices
            if any(group.group in groups for group in vertex.groups)]


def grid(rows, destination):
    """Joins rows of equally sized tiles into one image, first row on top."""
    def load(path):
        image = bpy.data.images.load(str(path))
        width, height = image.size
        pixels = numpy.array(image.pixels[:], dtype=numpy.float32).reshape(height, width, 4)
        bpy.data.images.remove(image)
        return pixels

    # Blender's pixel rows run bottom to top, so the last row goes in first.
    sheet = numpy.concatenate([numpy.concatenate([load(path) for path in row], axis=1) for row in reversed(rows)], axis=0)
    image = bpy.data.images.new("Sheet", sheet.shape[1], sheet.shape[0], alpha=True)
    image.pixels.foreach_set(sheet.ravel())
    image.filepath_raw = str(destination)
    image.file_format = "PNG"
    image.save()
    bpy.data.images.remove(image)
    for row in rows:
        for path in row:
            path.unlink()
    print(f"props: preview {destination}")


class Sheet:
    """One prop loaded from its source, photographed in a series of poses."""

    def __init__(self, spec, out_dir, background=kit.SKY):
        self.spec = spec
        self.out_dir = out_dir
        self.background = background
        self.rows = []
        kit.load_prop(spec, BLENDS / f"{spec.stem}.blend")
        self.rig, self.obj = kit.find_prop(spec)

    def shot(self, frame_on, stand, hidden=(), turned=None, moved=None, lit=True, margin=1.12):
        pose(self.rig, self.spec, hidden, turned, moved)
        path = self.out_dir / f"{self.spec.stem}-state-{sum(len(row) for row in self.rows)}-{len(self.rows)}.png"
        with kit._preview_scene((self.rig, self.obj), self.background) as scene:
            with (contextlib.nullcontext() if lit else kit._lights_out()):
                kit._render(scene, frame_on, Vector(stand), path, TILE, TILE, margin=margin)
        self.rows[-1].append(path)

    def row(self):
        self.rows.append([])

    def save(self, name):
        grid(self.rows, self.out_dir / name)


QUARTER = (0.8, -1.0, 0.55)
SIDE = (1.0, 0.0, 0.0)
FRONT = (0.0, -1.0, 0.0)
# Where the wearer's eye is from a prop held out in the right hand: behind it, above, and to its left.
WEARER = (0.45, 1.0, 0.75)


def tester(out_dir):
    spec = build_props.TESTER
    heads = [f"Head{name}" for name in build_props.TESTER_HEADS]
    pips = [f"Pip{number}" for number in range(1, build_props.TESTER_PIPS + 1)]
    sheet = Sheet(spec, out_dir)
    body = part_points(sheet.obj, spec, [None])
    for stand, zoom in ((QUARTER, True), (SIDE, True), (WEARER, False)):
        sheet.row()
        for head in heads:
            others = [other for other in heads if other != head]
            target = part_points(sheet.obj, spec, [head]) + [build_props.bore(-0.06)] if zoom else body + part_points(sheet.obj, spec, [head])
            sheet.shot(target, stand, hidden=others + ["Flash"])
    sheet.save("tester-heads.png")

    sheet = Sheet(spec, out_dir)
    everything = body + part_points(sheet.obj, spec, ["HeadPoke"])
    sheet.row()
    sheet.shot(everything, WEARER, hidden=heads[1:] + ["Flash"])
    sheet.shot(everything, WEARER, hidden=heads[1:] + ["Flash"] + pips[3:], turned={"Dial": (math.radians(80.0), 0.0, 0.0)})
    sheet.shot(everything, (0.25, 1.0, 0.35), hidden=heads[:5] + heads[6:] + ["Flash"] + pips)
    sheet.shot(everything + part_points(sheet.obj, spec, ["Flash"]), QUARTER, hidden=heads[:4] + heads[5:])
    sheet.save("tester-wearer.png")


def shots(out_dir):
    spec = build_props.SHOT
    parts = list(spec.parts)
    sheet = Sheet(spec, out_dir)
    for stand in (QUARTER, SIDE, FRONT):
        sheet.row()
        for part in parts:
            sheet.shot(part_points(sheet.obj, spec, [part]), stand, hidden=[other for other in parts if other != part])
    sheet.save("shots-each.png")


def shield(out_dir):
    spec = build_props.SHIELD
    sheet = Sheet(spec, out_dir)
    whole = part_points(sheet.obj, spec, [None, "Disc", "Flame"])
    stages = (
        ["Scorch1", "Scorch2", "Scorch3", "Flame", "Ash", "Clonk"],
        ["Scorch2", "Scorch3", "Ash", "Clonk"],
        ["Scorch3", "Ash", "Clonk"],
        ["Ash", "Clonk"],
        ["Disc", "Scorch1", "Scorch2", "Scorch3", "Flame", "Clonk"],
        ["Scorch1", "Scorch2", "Scorch3", "Flame", "Ash"],
    )
    for stand in ((0.5, -0.7, 1.0), (0.9, -0.5, 0.25)):
        sheet.row()
        for hidden in stages:
            sheet.shot(whole, stand, hidden=hidden)
    sheet.row()
    for hidden in stages:
        sheet.shot(whole, (0.4, -0.6, -1.0), hidden=hidden)
    sheet.save("shield-stages.png")


def target_range(out_dir):
    spec = build_props.RANGE
    sheet = Sheet(spec, out_dir)
    solid = part_points(sheet.obj, spec, [None, "Still", "Mover"])
    pops = ["StillPop", "MoverPop"]
    back = math.radians(-85.0)
    sheet.row()
    sheet.shot(solid, (0.45, -1.0, 0.35), hidden=pops)
    sheet.shot(solid, FRONT, hidden=pops)
    sheet.shot(solid, (-0.5, 1.0, 0.4), hidden=pops)
    sheet.row()
    sheet.shot(solid, (0.45, -1.0, 0.35), hidden=pops, turned={"Still": (back, 0.0, 0.0), "Mover": (back, 0.0, 0.0)},
               moved={"Mover": (-0.5, 0.0, 0.0)})
    sheet.shot(solid, SIDE, hidden=pops, turned={"Still": (back / 2.0, 0.0, 0.0), "Mover": (back, 0.0, 0.0)})
    sheet.shot(solid + part_points(sheet.obj, spec, pops), (0.45, -1.0, 0.35), moved={"Mover": (0.4, 0.0, 0.0)})
    sheet.save("range-states.png")


def pouch(out_dir):
    spec = build_props.POUCH
    sheet = Sheet(spec, out_dir)
    solid = part_points(sheet.obj, spec, [None])
    sheet.row()
    # From outside the hip, from in front, from the wearer's own eye looking down, and from behind.
    for stand in ((-1.0, -0.6, 0.4), FRONT, (-0.25, 0.3, 1.0), (-0.7, 1.0, 0.3)):
        sheet.shot(solid, stand)
    sheet.save("pouch-views.png")


SHEETS = {"tester": tester, "shots": shots, "shield": shield, "range": target_range, "pouch": pouch}

if __name__ == "__main__":
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not arguments:
        raise SystemExit("usage: blender -b --python blender/preview_states.py -- OUT_DIR [STEM ...]")
    out = pathlib.Path(arguments[0]).resolve()
    out.mkdir(parents=True, exist_ok=True)
    for stem in arguments[1:] or SHEETS:
        SHEETS[stem](out)
