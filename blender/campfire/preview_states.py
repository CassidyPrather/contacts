"""Renders the props in the states Unity puts them in, which the build's own preview sheets cannot show.

    blender -b --python blender/campfire/preview_states.py -- OUT_DIR [STEM ...]

Unity shows and hides a part by scaling its bone, so at rest every part of a
prop is on show at once: a campfire burning, sparking and smoking together,
five marshmallows in one place. This poses the saved `.blend` sources the way
Unity would and writes one sheet per prop:

* `campfire-states.png`: unlit, catching, lit, dying and just doused, from four sides and above; then lit at night.
* `campfire-growing.png`: the flame's bone scaled from nothing to full size.
* `match-states.png`: the match unlit and lit.
* `skewer-states.png`: each marshmallow alone and the burnt one alight, close up and as the wearer sees the whole stick.

Nothing here is exported; the sources are only read.
"""

import contextlib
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


def pose(rig, spec, hidden=(), turned=None, moved=None, scaled=None):
    """Puts every bone at rest, then hides, turns, moves and scales the parts named."""
    for bone in rig.pose.bones:
        bone.rotation_mode = "XYZ"
        bone.scale = (1.0, 1.0, 1.0)
        bone.rotation_euler = (0.0, 0.0, 0.0)
        bone.location = (0.0, 0.0, 0.0)
    for part in hidden:
        rig.pose.bones[spec.bone(part)].scale = (0.0, 0.0, 0.0)
    for part, size in (scaled or {}).items():
        rig.pose.bones[spec.bone(part)].scale = (size, size, size)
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

    def shot(self, frame_on, stand, hidden=(), turned=None, moved=None, scaled=None, lit=True, margin=1.12,
             background=None):
        pose(self.rig, self.spec, hidden, turned, moved, scaled)
        path = self.out_dir / f"{self.spec.stem}-state-{sum(len(row) for row in self.rows)}-{len(self.rows)}.png"
        with kit._preview_scene((self.rig, self.obj), background or self.background) as scene:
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
BEHIND = (-0.7, 1.0, 0.45)
ABOVE = (0.0, -0.25, 1.0)
# Where the wearer's eye is from a prop held out in the right hand: behind it, above, and to its left.
WEARER = (0.45, 1.0, 0.75)


def campfire(out_dir):
    spec = build_props.CAMPFIRE
    sheet = Sheet(spec, out_dir)
    everything = part_points(sheet.obj, spec, [None, "Flame", "Embers", "Spark", "Smoke"])
    states = (
        ["Flame", "Embers", "Spark", "Smoke"],   # unlit
        ["Flame", "Smoke"],                      # catching: the spark, and the first embers
        ["Spark", "Smoke"],                      # lit
        ["Flame", "Spark", "Smoke"],             # dying: embers only
        ["Flame", "Embers", "Spark"],            # just doused: smoke, no flame
    )
    for stand in (QUARTER, FRONT, SIDE, BEHIND, ABOVE):
        sheet.row()
        for hidden in states:
            sheet.shot(everything, stand, hidden=hidden)
    sheet.row()
    for hidden in states:
        sheet.shot(everything, QUARTER, hidden=hidden, background=kit.NIGHT)
    sheet.save("campfire-states.png")

    sheet = Sheet(spec, out_dir)
    lit = part_points(sheet.obj, spec, [None, "Flame"])
    sheet.row()
    for size in (0.0, 0.25, 0.5, 0.75, 1.0):
        sheet.shot(lit, (0.6, -1.0, 0.3), hidden=["Spark", "Smoke"], scaled={"Flame": size})
    sheet.save("campfire-growing.png")


def match(out_dir):
    spec = build_props.MATCH
    sheet = Sheet(spec, out_dir)
    everything = part_points(sheet.obj, spec, [None, "Flame"])
    for hidden in (["Flame"], []):
        sheet.row()
        for stand in (QUARTER, SIDE, FRONT, WEARER, (0.3, -0.4, 1.0)):
            sheet.shot(everything, stand, hidden=hidden)
    sheet.save("match-states.png")


def skewer(out_dir):
    spec = build_props.SKEWER
    stages = list(build_props.SKEWER_STAGES)
    sheet = Sheet(spec, out_dir)
    whole = part_points(sheet.obj, spec, [None, "Flame"])
    tip = part_points(sheet.obj, spec, ["White", "Flame"]) + [build_props.at(0.0, build_props.SKEWER_MALLOW - 0.07, 0.0)]
    shown = [[other for other in stages if other != stage] + ["Flame"] for stage in stages]
    shown.append(stages[:-1])
    for stand, frame_on in ((QUARTER, tip), (SIDE, tip), ((-0.6, -1.0, 0.5), tip), ((0.3, 0.2, 1.0), tip), (WEARER, whole),
                            (SIDE, whole)):
        sheet.row()
        for hidden in shown:
            sheet.shot(frame_on, stand, hidden=hidden)
    sheet.save("skewer-states.png")


SHEETS = {"campfire": campfire, "match": match, "skewer": skewer}

if __name__ == "__main__":
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not arguments:
        raise SystemExit("usage: blender -b --python blender/campfire/preview_states.py -- OUT_DIR [STEM ...]")
    out = pathlib.Path(arguments[0]).resolve()
    out.mkdir(parents=True, exist_ok=True)
    for stem in arguments[1:] or SHEETS:
        SHEETS[stem](out)
