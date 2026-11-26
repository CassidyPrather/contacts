"""Builds the contacts props: the contact tester, what it launches, the burning shield, the range and the pouch.

    blender -b --python blender/build_props.py [-- --only STEM] [-- --previews DIR]

Each prop is modelled from the code below, saved as `blender/<stem>.blend`,
checked against the wirenook prop contract and exported to the package's
`Models/<stem>.fbx`. See README.md beside this file.

Sides: a prop's forward is Blender -Y and its up is +Z, which puts the
wearer's LEFT on Blender +X. Unity mirrors X on import, so Blender +X is
Unity -X.
"""

import math
import pathlib
import random
import sys

sys.dont_write_bytecode = True

REPO = pathlib.Path(__file__).resolve().parents[1]
MODELS = REPO / "Packages" / "net.wirenook.contacts" / "Models"
LIBRARY = REPO.parent / "wirenook-assets" / "tools" / "blender"
if not (LIBRARY / "wirenook_props.py").is_file():
    raise SystemExit(f"The shared prop kit is missing: {LIBRARY / 'wirenook_props.py'}\n"
                     "Clone wirenook-assets beside this repository and run again.")
sys.path.insert(0, str(LIBRARY))

from mathutils import Matrix, Vector

from wirenook_props import (FORWARD, GLOW, SOLID, UP, PropSpec, chamfered_rect, frame, main_build, rabbit_badge,
                            ring_points)

X = Vector((1.0, 0.0, 0.0))
BACK = -FORWARD
DOWN = -UP
LEFT = X
RIGHT = -X

# How far a flat detail floats off the surface it is drawn on.
HAIR = 0.0008


# --------------------------------------------------------------------------
# Shapes shared by the props
# --------------------------------------------------------------------------


def at(x=0.0, forward=0.0, up=0.0):
    """A point `x` to the wearer's left, `forward` ahead and `up` above the hold point."""
    return X * x + FORWARD * forward + UP * up


def rect(centre, u, v, half_u, half_v):
    centre = Vector(centre)
    return [centre + u * (half_u * a) + v * (half_v * b) for a, b in ((1, 1), (-1, 1), (-1, -1), (1, -1))]


def slab(part, centre, u, v, w, half_u, half_v, half_w, swatch, start=True, end=True):
    """A box with its faces along u, v and w; `start` and `end` close the -w and +w faces."""
    centre = Vector(centre)
    part.loft([rect(centre + w * (half_w * side), u, v, half_u, half_v) for side in (-1, 1)], swatch,
              cap_start=swatch if start else None, cap_end=swatch if end else None)


def two_sided(part, points, front, back, facing):
    """A sheet with no thickness, drawn once for each side."""
    part.polygon(points, front, facing)
    part.polygon(points, back, -Vector(facing))


def tube(radius, sides, phase=0.5):
    """A round cross-section for `Part.sweep`."""
    return [(radius * math.cos(2.0 * math.pi * (k + phase) / sides), radius * math.sin(2.0 * math.pi * (k + phase) / sides))
            for k in range(sides)]


def star_points(centre, u, v, outer, inner, points, phase=0.0):
    """The rim of a star; `outer` may be a list, for spikes of uneven length."""
    centre = Vector(centre)
    rim = []
    for k in range(2 * points):
        angle = math.pi * (k + phase) / points
        if k % 2:
            radius = inner
        else:
            radius = outer[(k // 2) % len(outer)] if isinstance(outer, (list, tuple)) else outer
        rim.append(centre + (u * math.cos(angle) + v * math.sin(angle)) * radius)
    return rim


def burst(part, centre, u, v, layers, gap=0.002):
    """A flat comic starburst in the plane of u and v, drawn on both faces.

    `layers` are (outer, inner, points, swatch) from the largest to the
    smallest; each sits a little further out from the middle plane than the
    last, on either side, so the small ones show on top from both sides.
    """
    normal = u.cross(v).normalized()
    for index, (outer, inner, points, swatch) in enumerate(layers):
        for way in (1.0, -1.0):
            middle = Vector(centre) + normal * (way * gap * index)
            part.fan(middle, star_points(middle, u, v, outer, inner, points, phase=0.5 * index), swatch, normal * way)


def flame(part, base, axis, height, radius, swatches, segments=5, sway=None, phase=0.0):
    """A tongue of fire standing on `base`: it bellies out one way and its tip curls over the other, by `sway`."""
    u, v, w = frame(axis)
    base, sway = Vector(base), Vector(sway) if sway is not None else Vector()
    stations = [(0.0, 0.55, 0.0), (0.26, 1.0, -0.35), (0.64, 0.52, 0.2), (1.0, 0.03, 1.0)]
    rings = [ring_points(base + w * (height * distance) + sway * drift, u, v, radius * scale, radius * scale, segments, phase)
             for distance, scale, drift in stations]
    part.loft(rings, list(swatches), cap_end=swatches[-1], smooth=True)


def crystal(part, base, axis, length, radius, swatches, sides=5, phase=0.0):
    """A faceted shard growing from `base`; one swatch per band, two or three bands."""
    u, v, w = frame(axis)
    stations = ([(0.0, 0.6), (0.32, 1.0), (0.74, 0.86), (1.0, 0.05)] if len(swatches) == 3
                else [(0.0, 0.7), (0.62, 1.0), (1.0, 0.06)])
    rings = [ring_points(Vector(base) + w * (length * distance), u, v, radius * scale, radius * scale, sides, phase)
             for distance, scale in stations]
    part.loft(rings, list(swatches), cap_end=swatches[-1])


def dart_fins(part, tail, axis, length, reach, shaft, swatch, count=3, turn=0.0):
    """Flat fins round a shaft that ends at `tail`, running `length` up the shaft along `axis`."""
    u, v, w = frame(axis)
    for k in range(count):
        angle = turn + 2.0 * math.pi * k / count
        out = u * math.cos(angle) + v * math.sin(angle)
        fin = [tail + out * shaft, tail + w * length + out * shaft, tail + w * (length * 0.62) + out * reach,
               tail - w * (length * 0.08) + out * reach]
        two_sided(part, fin, swatch, swatch, w.cross(out))


# --------------------------------------------------------------------------
# Tester
# --------------------------------------------------------------------------

TESTER_HEADS = ("Fire", "Ice", "Water", "Wind", "Bonk", "Poke", "Snack", "Brush", "Dye")
TESTER_PIPS = 6

TESTER = PropSpec("Tester", "tester", triangle_budget=1800,
                  parts={"Flash": None, **{f"Head{name}": None for name in TESTER_HEADS},
                         **{f"Pip{number}": None for number in range(1, TESTER_PIPS + 1)}, "Dial": None},
                  materials=(SOLID, GLOW))

# The barrel's axis above the hold point, and the plane of the muzzle's mouth ahead of it.
TESTER_AXIS = 0.085
TESTER_MOUTH = 0.210
# How far behind the mouth the floor of the muzzle's cup is: where a head plugs in.
TESTER_CUP = 0.045


def bore(t=0.0, x=0.0, up=0.0):
    """A point `t` ahead of the centre of the tester's muzzle."""
    return at(x, TESTER_MOUTH + t, TESTER_AXIS + up)


def head_fire(head):
    """A burner nozzle with its flame lit."""
    head.lathe(bore(), FORWARD, [(-TESTER_CUP, 0.016), (0.004, 0.016), (0.012, 0.026), (0.036, 0.026)],
               ["silver", "grey-mid", "grey-dark"], segments=8, cap_end="soot")
    flame(head, bore(0.030), FORWARD, 0.100, 0.031, ["glow-warm", "glow-orange", "glow-red"], segments=6,
          sway=UP * 0.026)
    flame(head, bore(0.032, x=-0.012, up=-0.012), FORWARD, 0.052, 0.017, ["glow-warm", "glow-orange", "glow-orange"],
          sway=at(-0.012, 0.0, -0.010), phase=0.5)


def head_ice(head):
    """A clump of ice crystals on a snowy plug."""
    head.lathe(bore(), FORWARD, [(-TESTER_CUP, 0.022), (-0.004, 0.030), (0.010, 0.020)], ["white", "ice"],
               segments=6, sharp="none", cap_end="ice")
    crystal(head, bore(-0.020), FORWARD, 0.135, 0.023, ["cyan", "ice", "white"])
    shards = ((100.0, 0.092, 0.016, ("sky", "ice")), (215.0, 0.080, 0.015, ("cyan", "white")),
              (335.0, 0.070, 0.014, ("signal-blue", "cyan")))
    for degrees, length, radius, swatches in shards:
        out = X * math.cos(math.radians(degrees)) + UP * math.sin(math.radians(degrees))
        crystal(head, bore(-0.012) + out * 0.010, FORWARD + out * 0.62, length, radius, swatches, phase=0.5)


def head_water(head):
    """A tap with a fat drop hanging from its spout."""
    spout = [bore(-TESTER_CUP), bore(0.044), bore(0.070, up=-0.010), bore(0.080, up=-0.034), bore(0.080, up=-0.046)]
    head.sweep(spout, X, tube(0.013, 5), "silver")
    head.lathe(bore(0.020, up=0.009), UP, [(0.0, 0.005), (0.019, 0.005), (0.019, 0.020), (0.027, 0.020)],
               ["silver", "blue", "blue"], segments=6, cap_end="signal-blue")
    head.lathe(bore(0.080, up=-0.044), DOWN, [(0.0, 0.005), (0.016, 0.012), (0.033, 0.020), (0.046, 0.015), (0.052, 0.0)],
               ["cyan", "signal-blue", "signal-blue", "blue"], segments=6, sharp="none")


def head_wind(head):
    """A pinwheel on its pin."""
    head.lathe(bore(), FORWARD, [(-TESTER_CUP, 0.009), (0.040, 0.009)], "white", segments=5)
    hub = bore(0.036)
    sails = (("magenta", "pink"), ("cyan", "ice"), ("orange", "banana"), ("violet", "lavender"))
    for k, (bright, pale) in enumerate(sails):
        def spoke(degrees, radius, lift=0.0):
            angle = math.radians(90.0 * k + 20.0 + degrees)
            return hub + (X * math.cos(angle) + UP * math.sin(angle)) * radius + FORWARD * lift
        # Each sail is a corner of a paper square, and the paler fold beside it curls up to the pin.
        two_sided(head, [hub, spoke(0.0, 0.094), spoke(48.0, 0.060, 0.006)], bright, bright, FORWARD)
        two_sided(head, [hub + FORWARD * 0.018, spoke(48.0, 0.060, 0.006), spoke(96.0, 0.034, 0.018)], pale, pale, FORWARD)
    head.lathe(bore(), FORWARD, [(0.054, 0.013), (0.064, 0.013), (0.070, 0.007)], "orange", segments=6, cap_end="banana")


def head_bonk(head):
    """A boxing glove on a short spring."""
    head.lathe(bore(), FORWARD, [(-0.042, 0.013), (-0.022, 0.024), (-0.002, 0.013), (0.018, 0.024), (0.038, 0.013)],
               ["silver", "grey-mid", "silver", "grey-mid"], segments=6)
    head.lathe(bore(), FORWARD, [(0.036, 0.030), (0.066, 0.033)], "white", segments=8, cap_start="white")
    forward_poles = Matrix.Rotation(math.pi / 2.0, 4, "X")
    head.ellipsoid(bore(0.104), (0.042, 0.040, 0.046), "magenta", segments=8, rings=5, rotation=forward_poles)
    # The thumb, on the wearer's side, standing a little proud of the fist.
    head.ellipsoid(bore(0.088, x=0.043, up=0.010), (0.015, 0.017, 0.027), "magenta", segments=5, rings=4,
                   rotation=Matrix.Rotation(math.radians(-22.0), 4, "Z") @ forward_poles)


def head_poke(head):
    """A party hat: pointy, striped and topped with a pom-pom.

    Its tip flops upwards, so the hat is not the same all the way round and
    shows it when it is turned about its own length.
    """
    flop = 0.030
    stations = [(-0.030, 0.042, 0.0), (0.012, 0.034, 0.0), (0.050, 0.024, 0.12), (0.088, 0.013, 0.45), (0.118, 0.004, 1.0)]
    head.loft([ring_points(bore(t, up=flop * droop), X, UP, radius, radius, 8) for t, radius, droop in stations],
              ["banana", "magenta", "banana", "magenta"], smooth=True)
    head.lathe(bore(), FORWARD, [(0.000, 0.035), (0.008, 0.050), (0.017, 0.033)], "cyan", segments=8)
    head.ellipsoid(bore(0.124, up=flop * 1.12), (0.017, 0.017, 0.017), "white", segments=6, rings=4)


def head_snack(head):
    """A carrot on a fork."""
    head.lathe(bore(), FORWARD, [(-TESTER_CUP, 0.007), (0.020, 0.007)], "silver", segments=4)
    head.loft([rect(bore(0.018), X, UP, 0.007, 0.005), rect(bore(0.040), X, UP, 0.024, 0.004),
               rect(bore(0.052), X, UP, 0.024, 0.004)], "silver", cap_end="silver")
    for x in (-0.018, 0.0, 0.018):
        head.loft([rect(bore(0.050, x=x), X, UP, 0.0055, 0.0035), rect(bore(0.108, x=x), X, UP, 0.002, 0.002)],
                  "silver", cap_end="silver")
    along = (UP * math.cos(math.radians(15.0)) + FORWARD * math.sin(math.radians(15.0))).normalized()
    tip = bore(0.080) - along * 0.060
    head.lathe(tip, along, [(0.0, 0.0), (0.034, 0.012), (0.086, 0.022), (0.110, 0.021), (0.117, 0.012)],
               "orange", segments=6, sharp=(3,), cap_end="orange")
    u, v, _ = frame(along)
    for k in range(3):
        angle = math.radians(120.0 * k + 30.0)
        head.lathe(tip + along * 0.115, along + (u * math.cos(angle) + v * math.sin(angle)) * 0.5,
                   [(0.0, 0.007), (0.018, 0.010), (0.050, 0.0)], "leaf", segments=4, sharp="none")


def head_brush(head):
    """A hairbrush, bristles down."""
    head.lathe(bore(), FORWARD, [(-TESTER_CUP, 0.011), (0.016, 0.011)], "magenta", segments=6)
    middle = 0.060
    head.loft([chamfered_rect(bore(middle, up=side * 0.007), X, BACK, 0.028, 0.046, 0.013) for side in (-1, 1)],
              "magenta", cap_start="magenta", cap_end="magenta")
    head.loft([chamfered_rect(bore(middle, up=-0.007), X, BACK, 0.023, 0.041, 0.011),
               chamfered_rect(bore(middle, up=-0.012), X, BACK, 0.020, 0.038, 0.010)], "pink", cap_end="pink")
    for row in range(4):
        for column in range(3):
            root = bore(middle - 0.027 + 0.018 * row, x=0.013 * (column - 1), up=-0.012)
            head.lathe(root, DOWN, [(0.0, 0.0052), (0.022, 0.0)], "white", segments=3, phase=0.5 * (row % 2))
    head.fan(bore(middle, up=0.007 + HAIR), star_points(bore(middle, up=0.007 + HAIR), X, BACK, 0.017, 0.008, 5, 0.5),
             "banana", UP)


def head_dye(head):
    """A paint roller loaded with magenta, dripping."""
    head.lathe(bore(), FORWARD, [(-TESTER_CUP, 0.012), (0.006, 0.012)], "ink", segments=6, cap_end="ink")
    head.sweep([bore(0.004), bore(0.020), bore(0.040, x=0.060), bore(0.088, x=0.060)], UP, tube(0.006, 4), "silver",
               hard_section=True)
    roller = 0.088
    head.lathe(bore(roller, x=0.056), RIGHT, [(0.0, 0.012), (0.006, 0.025), (0.104, 0.025), (0.110, 0.012)],
               ["pink", "magenta", "pink"], segments=8, cap_start="pink", cap_end="pink")
    for x, drop in ((0.022, 0.034), (-0.026, 0.024)):
        head.lathe(bore(roller, x=x, up=-0.022), DOWN,
                   [(0.0, 0.008), (drop * 0.5, 0.0042), (drop * 0.8, 0.0068), (drop, 0.0)], "magenta", segments=4,
                   sharp="none")


def build_tester(mesh):
    """A contact tester: bubble blower, label maker and glue gun in one. Held by the grip, pointing forward."""
    muzzle = bore()
    body = mesh.part()
    # Half a step of phase puts a flat on top for the hopper and one on each side.
    body.lathe(at(0.0, 0.0, TESTER_AXIS), FORWARD, [
        (-0.125, 0.024), (-0.117, 0.038), (-0.100, 0.046), (0.082, 0.046),
        (0.088, 0.053), (0.104, 0.053), (0.110, 0.038), (0.138, 0.038),
        (0.190, 0.070), (TESTER_MOUTH, 0.070), (TESTER_MOUTH, 0.061), (TESTER_MOUTH - TESTER_CUP, 0.036),
    ], [
        "violet", "violet", "lavender",
        "magenta", "magenta", "magenta", "ink",
        "ice", "cyan", "cyan", "ink",
    ], segments=12, phase=0.5, cap_start="orange", cap_end="violet")

    # A raked grip hanging below, its top buried in the barrel, and a button for the finger.
    grip = [chamfered_rect(at(0.0, -0.019, -0.062), X, BACK, 0.016, 0.021, 0.006),
            chamfered_rect(at(0.0, -0.017, -0.052), X, BACK, 0.0185, 0.024, 0.007),
            chamfered_rect(at(0.0, 0.000, 0.050), X, BACK, 0.016, 0.021, 0.006)]
    body.loft(grip, ["orange", "ink"], cap_start="orange", smooth=True)
    body.loft([chamfered_rect(at(0.0, 0.024, 0.016), X, BACK, 0.006, 0.007, 0.002),
               chamfered_rect(at(0.0, 0.026, 0.045), X, BACK, 0.006, 0.010, 0.002)], "orange", cap_start="orange")

    # The hopper: a canister with a screw cap, its back sloped towards the wearer.
    half = 0.034
    outline = [(-0.092, 0.108), (0.010, 0.108), (0.004, 0.185), (-0.050, 0.185), (-0.092, 0.143)]
    body.loft([[at(side * half, forward, up) for forward, up in outline] for side in (-1, 1)], "banana",
              cap_start="banana", cap_end="banana")
    body.lathe(at(0.0, -0.023, 0.185), UP, [(0.0, 0.022), (0.012, 0.022), (0.016, 0.015)], "orange", segments=8,
               cap_end="orange")
    for side in (LEFT, RIGHT):
        rabbit_badge(body, at(0.0, -0.028, 0.139) + side * (half + HAIR), side, 0.011, "violet")

    # Six pips on the slope, read from behind: 1 2 3 along the top row, 4 5 6 below.
    panel = at(0.0, -0.071, 0.164)
    out = (BACK + UP).normalized()
    slope = (FORWARD + UP).normalized()
    body.polygon(rect(panel + out * HAIR, X, slope, 0.031, 0.027), "ink", out)
    heads = {}
    for row, rise in enumerate((0.0125, -0.0125)):
        for column, x in enumerate((0.020, 0.0, -0.020)):
            number = row * 3 + column + 1
            socket = panel + X * x + slope * rise
            body.polygon(rect(socket + out * (2.0 * HAIR), X, slope, 0.0088, 0.0088), "grey-mid", out)
            centre = socket + out * (3.0 * HAIR + 0.0025)
            slab(mesh.part(f"Pip{number}"), centre, X, slope, out, 0.0072, 0.0072, 0.0025, "glow-cyan", start=False)
            heads[f"Pip{number}"] = centre

    # The dial on the wearer's left, in a plate with a tick for each of its nine places.
    plate = at(0.050, 0.042, TESTER_AXIS)
    body.lathe(plate - X * 0.020, X, [(0.0, 0.037), (0.017, 0.037), (0.020, 0.034)], "ink", segments=10,
               cap_end="ink")
    for k in range(9):
        angle = math.radians(40.0 * k)
        out_to_tick = UP * math.cos(angle) + FORWARD * math.sin(angle)
        across = FORWARD * math.cos(angle) - UP * math.sin(angle)
        body.polygon(rect(plate + X * HAIR + out_to_tick * 0.0298, across, out_to_tick, 0.0028, 0.0036), "banana", X)
    dial = mesh.part("Dial")
    dial.lathe(plate, X, [(0.0, 0.021), (0.011, 0.021), (0.014, 0.017)], "orange", segments=8, cap_end="orange")
    dial.polygon(rect(plate + X * (0.014 + HAIR) + UP * 0.0095, FORWARD, UP, 0.003, 0.0065), "white", X)
    dial.loft([[plate + X * x + FORWARD * forward + UP * up
                for forward, up in ((-0.006, 0.018), (0.006, 0.018), (0.0, 0.0255))] for x in (0.002, 0.011)],
              "white", cap_start="white", cap_end="white")
    heads["Dial"] = plate

    # The flash: a crown of spikes round the muzzle and a cone of light inside it.
    flash = mesh.part("Flash", GLOW)
    for k in range(10):
        angle = 2.0 * math.pi * k / 10.0
        spike = [bore(0.010) + (X * math.cos(a) + UP * math.sin(a)) * r + FORWARD * lift
                 for a, r, lift in ((angle - 0.24, 0.078, 0.0), (angle + 0.24, 0.078, 0.0),
                                    (angle, 0.165 if k % 2 == 0 else 0.125, 0.025))]
        two_sided(flash, spike, "glow-warm", "glow-warm", FORWARD)
    flash.lathe(muzzle, FORWARD, [(0.004, 0.061), (0.044, 0.090)], "glow-white", segments=12, sharp="none")
    heads["Flash"] = muzzle

    builders = {"Fire": head_fire, "Ice": head_ice, "Water": head_water, "Wind": head_wind, "Bonk": head_bonk,
                "Poke": head_poke, "Snack": head_snack, "Brush": head_brush, "Dye": head_dye}
    for name in TESTER_HEADS:
        builders[name](mesh.part(f"Head{name}"))
        heads[f"Head{name}"] = muzzle
    return heads


# --------------------------------------------------------------------------
# Shots
# --------------------------------------------------------------------------

SHOT = PropSpec("Shot", "shots", triangle_budget=900,
                parts={"Dart": None, "Floater": None, "Lob": None, "Impact": None})

ORIGIN = Vector((0.0, 0.0, 0.0))


def build_shots(mesh):
    """What the tester launches. Unity makes one rigid mesh of each bone, so each piece is whole on its own bone.

    All four are modelled at the origin, on top of one another: each is only
    ever shown alone, at its own bone.
    """
    # A suction-cup dart, its bone at the middle of the cup's mouth: put the
    # bone on a wall and the dart is stuck to it.
    dart = mesh.part("Dart")
    dart.lathe(ORIGIN, FORWARD, [(-0.160, 0.0055), (-0.154, 0.0078), (-0.104, 0.0078), (-0.088, 0.0078), (-0.030, 0.0078)],
               ["orange", "banana", "cyan", "banana"], segments=6, cap_start="orange")
    dart.lathe(ORIGIN, FORWARD, [(-0.040, 0.007), (-0.031, 0.012), (-0.005, 0.027), (0.0, 0.027), (0.0, 0.022),
                                 (-0.017, 0.008)],
               ["magenta", "magenta", "magenta", "pink", "violet"], segments=8, cap_end="violet")
    dart_fins(dart, FORWARD * -0.158, FORWARD, 0.050, 0.030, 0.0078, "cyan", turn=math.pi / 2.0)

    # A toy planet with a ring and a moon.
    floater = mesh.part("Floater")
    tilt = Matrix.Rotation(math.radians(22.0), 4, "Y") @ Matrix.Rotation(math.radians(-14.0), 4, "X")
    floater.ellipsoid(ORIGIN, (0.066, 0.066, 0.066), ["violet", "lavender", "pink", "lavender", "pink", "lavender"],
                      segments=10, rings=6, rotation=tilt)
    for swatch, profile in (("banana", [(0.0006, 0.098), (0.0006, 0.076)]), ("orange", [(-0.0006, 0.076), (-0.0006, 0.098)])):
        floater.lathe(ORIGIN, UP, profile, swatch, segments=12, matrix=tilt)
    moon = tilt @ Vector((0.087 * math.cos(math.radians(250.0)), 0.087 * math.sin(math.radians(250.0)), 0.0))
    floater.ellipsoid(moon, (0.014, 0.014, 0.014), "cyan", segments=6, rings=4)

    # A beach ball with a cannonball's weight: dark gores, a stopper, patches and the rabbit.
    lob = mesh.part("Lob")
    radius = 0.16

    def gore(point):
        if abs(point.z) > radius * 0.84:
            return "orange"
        degrees = math.degrees(math.atan2(point.y, point.x)) % 360.0
        return ("ink", "violet", "blue")[int((degrees + 15.0) // 60.0) % 3]

    lob.ellipsoid(ORIGIN, (radius, radius, radius), gore, segments=12, rings=7, phase=0.5)
    lob.lathe(UP * (radius - 0.004), UP, [(0.0, 0.020), (0.010, 0.020), (0.014, 0.012)], "banana", segments=6,
              cap_end="banana")
    flat = radius * math.sin(math.pi * 3.0 / 7.0) * math.cos(math.pi / 12.0) + HAIR
    for facing in (FORWARD, BACK):
        rabbit_badge(lob, facing * flat - UP * 0.018, facing, 0.024, "pink")
    for side, swatch, stitch, turn in ((LEFT, "banana", "orange", 12.0), (RIGHT, "cyan", "white", -18.0)):
        centre = side * flat
        u = (FORWARD * math.cos(math.radians(turn)) + UP * math.sin(math.radians(turn)))
        v = side.cross(u)
        lob.polygon(rect(centre, u, v, 0.034, 0.030), swatch, side)
        for a, b in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
            lob.polygon(rect(centre + side * HAIR + u * (0.025 * a) + v * (0.021 * b), u, v, 0.006, 0.0022), stitch, side)

    # What a hit looks like: a comic starburst facing along forward, the same from behind.
    impact = mesh.part("Impact")
    burst(impact, ORIGIN, X, UP, [([0.150, 0.118, 0.142, 0.110, 0.150, 0.124], 0.072, 12, "glow-orange"),
                                  ([0.098, 0.080], 0.045, 10, "glow-warm"),
                                  (0.050, 0.024, 6, "glow-white")], gap=0.003)
    return {"Dart": ORIGIN, "Floater": ORIGIN, "Lob": ORIGIN, "Impact": ORIGIN}


# --------------------------------------------------------------------------
# Shield
# --------------------------------------------------------------------------

SHIELD = PropSpec("Shield", "shield", triangle_budget=900,
                  parts={"Disc": None, "Scorch1": None, "Scorch2": None, "Scorch3": None, "Flame": None, "Ash": None,
                         "Clonk": None},
                  materials=(SOLID, GLOW))

SHIELD_RADIUS = 0.275
# The disc's underside and its face, above the strap the hand goes through.
SHIELD_UNDER = 0.030
SHIELD_FACE = 0.050


def scorch(part, centre, radius, factors, lift, edge=0.008, turn=0.0):
    """An irregular char patch lying on the shield: an ember rim, soot, and a darker heart."""
    centre = Vector(centre)
    count = len(factors)

    def outline(inset, height, scale=1.0, shift=0):
        return [centre + UP * height + (X * math.cos(a) + BACK * math.sin(a)) * ((radius * f - inset) * scale)
                for a, f in ((turn + 2.0 * math.pi * k / count, factors[(k + shift) % count]) for k in range(count))]

    part.fan(centre + UP * lift, outline(0.0, lift), "glow-orange", UP)
    part.fan(centre + UP * (lift + 0.0006), outline(edge, lift + 0.0006), "soot", UP)
    part.polygon(outline(edge, lift + 0.0012, 0.5, 3)[::2], "night-0", UP)


def build_shield(mesh):
    """A round plank shield on the back of the left hand, facing up, and everything fire does to it."""
    face = UP * SHIELD_FACE

    # The strap the hand goes through, on the root: the one piece that never burns.
    strap = mesh.part()
    loop = [at(-0.056, 0.0, SHIELD_UNDER + 0.004), at(-0.056, 0.0, 0.000), at(-0.036, 0.0, -0.023), at(0.036, 0.0, -0.023),
            at(0.056, 0.0, 0.000), at(0.056, 0.0, SHIELD_UNDER + 0.004)]
    strap.sweep(loop, FORWARD, [(0.0035, -0.024), (0.0035, 0.024), (-0.0035, 0.024), (-0.0035, -0.024)], "ink",
                hard_section=True, cap_ends=False)

    disc = mesh.part("Disc")
    inner = SHIELD_RADIUS - 0.023
    disc.lathe(ORIGIN, UP, [(SHIELD_UNDER, SHIELD_RADIUS), (SHIELD_FACE + 0.007, SHIELD_RADIUS),
                            (SHIELD_FACE + 0.007, inner), (SHIELD_FACE, inner)],
               "brass", segments=24, cap_start="wood-dark")
    # Five planks running forward; their seams fall on corners of the rim.
    rim = [face + (X * math.cos(math.radians(15.0 * k)) + BACK * math.sin(math.radians(15.0 * k))) * inner
           for k in range(24)]
    planks = ((list(range(21, 24)) + list(range(0, 4)), "wood"), ([3, 4, 5, 19, 20, 21], "wood-dark"),
              ([5, 6, 7, 17, 18, 19], "wood"), ([7, 8, 9, 15, 16, 17], "wood-dark"), (list(range(9, 16)), "wood"))
    for corners, swatch in planks:
        disc.polygon([rim[k] for k in corners], swatch, UP)
    disc.lathe(ORIGIN, UP, [(SHIELD_FACE, 0.066), (SHIELD_FACE + 0.009, 0.064), (SHIELD_FACE + 0.027, 0.036),
                            (SHIELD_FACE + 0.033, 0.0)], ["brass", "brass", "banana"], segments=8, sharp=(0, 1))
    # A brass nail at each end of each plank.
    for x in (-0.215, -0.123, 0.0, 0.123, 0.215):
        reach = math.sqrt(inner * inner - x * x) - 0.024
        for end in (-1, 1):
            disc.polygon(ring_points(face + UP * HAIR + X * x + FORWARD * (reach * end), X, BACK, 0.009, 0.009, 4),
                         "brass", UP)

    # Three char patches shown one after another as stages, each staying once
    # it is there: a palm's worth, then half the face, then nearly all of it.
    # The larger lie over the smaller.
    patches = (
        ("Scorch1", at(0.075, 0.120, SHIELD_FACE), 0.052, 0.0010, 0.3,
         [1.0, 0.72, 0.95, 0.6, 0.88, 1.05, 0.7, 0.92, 0.64, 0.85]),
        ("Scorch2", at(0.020, 0.030, SHIELD_FACE), 0.208, 0.0030, 0.1,
         [0.95, 0.78, 1.0, 0.86, 0.74, 0.98, 0.80, 1.0, 0.76, 0.92, 1.0, 0.79]),
        ("Scorch3", at(0.0, 0.0, SHIELD_FACE), 0.247, 0.0050, 0.0,
         [1.0, 0.92, 0.98, 0.87, 1.0, 0.90, 0.97, 0.85, 0.99, 0.93, 0.88, 1.0, 0.90, 0.97, 0.86, 0.95]),
    )
    heads = {"Disc": face}
    for name, centre, radius, lift, turn, factors in patches:
        scorch(mesh.part(name), centre, radius, factors, lift, turn=turn)
        heads[name] = centre

    # A ragged row of flames along the forward edge.
    fire = mesh.part("Flame")
    row = ((-50.0, 0.200, 0.085, 0.024, (0.012, 0.0)), (-31.0, 0.208, 0.150, 0.034, (-0.020, 0.014)),
           (-12.0, 0.196, 0.100, 0.026, (0.014, -0.010)), (7.0, 0.208, 0.180, 0.038, (0.022, 0.012)),
           (27.0, 0.200, 0.120, 0.029, (-0.018, 0.0)), (46.0, 0.206, 0.080, 0.023, (0.010, 0.012)))
    for index, (degrees, reach, height, radius, (tip_x, tip_forward)) in enumerate(row):
        angle = math.radians(degrees)
        base = face + (FORWARD * math.cos(angle) + X * math.sin(angle)) * reach
        swatches = (["glow-warm", "glow-orange", "glow-red"] if height > 0.11
                    else ["glow-warm", "glow-orange", "glow-orange"])
        flame(fire, base, UP, height, radius, swatches, sway=(X * tip_x + FORWARD * tip_forward) * 1.6,
              phase=0.3 * index)
    heads["Flame"] = face

    # What is left: charcoal, ash, a few last embers, and the boss sitting on top of the heap.
    ash = mesh.part("Ash")
    dice = random.Random(11)
    floor = SHIELD_UNDER - 0.008
    for index in range(11):
        angle = 2.0 * math.pi * (index / 11.0) + dice.uniform(-0.2, 0.2)
        reach = 0.235 * math.sqrt((index % 4 + 1) / 4.0) * dice.uniform(0.82, 1.0)
        spot = UP * floor + (X * math.cos(angle) + BACK * math.sin(angle)) * reach
        turn = dice.uniform(0.0, math.pi)
        u = X * math.cos(turn) + BACK * math.sin(turn)
        v = UP.cross(u)
        long, wide, tall = dice.uniform(0.036, 0.062), dice.uniform(0.024, 0.036), dice.uniform(0.010, 0.024)
        top = spot + UP * tall + u * dice.uniform(-0.006, 0.006)
        swatch = ("soot", "night-0", "grey-dark", "soot")[index % 4]
        ash.loft([ring_points(spot, u, v, long, wide, 4, dice.uniform(0.0, 1.0)),
                  ring_points(top, u, v, long * 0.6, wide * 0.55, 4, dice.uniform(0.0, 1.0))],
                 swatch, cap_start=swatch, cap_end="grey-dark" if swatch != "grey-dark" else "grey-mid")
    for index in range(8):
        angle = 2.0 * math.pi * (index / 8.0) + 0.4
        reach = 0.20 * dice.uniform(0.35, 1.0)
        spot = UP * (floor + 0.001 + 0.0006 * index) + (X * math.cos(angle) + BACK * math.sin(angle)) * reach
        flake = ring_points(spot, X, BACK, dice.uniform(0.030, 0.052), dice.uniform(0.022, 0.036), 5, dice.uniform(0.0, 1.0))
        two_sided(ash, flake, ("grey-light", "grey-mid")[index % 2], "grey-mid", UP)
    for angle, reach in ((0.9, 0.11), (2.9, 0.17), (4.6, 0.09)):
        spot = UP * (floor + 0.004) + (X * math.cos(angle) + BACK * math.sin(angle)) * reach
        ash.lathe(spot, UP, [(0.0, 0.010), (0.011, 0.0)], "glow-orange", segments=3, phase=angle, cap_start="glow-red")
    fallen = (Matrix.Translation(at(0.030, -0.020, floor + 0.012)) @ Matrix.Rotation(math.radians(24.0), 4, "Y")
              @ Matrix.Rotation(math.radians(-14.0), 4, "X"))
    ash.lathe(ORIGIN, UP, [(0.0, 0.066), (0.009, 0.064), (0.027, 0.036), (0.033, 0.0)], ["brass", "brass", "banana"],
              segments=8, sharp=(0, 1), cap_start="wood-dark", matrix=fallen)
    heads["Ash"] = face

    # A hit: a star of light lying just clear of the boss.
    clonk = mesh.part("Clonk", GLOW)
    burst(clonk, face + UP * 0.040, X, BACK, [([0.215, 0.165], 0.085, 8, "glow-warm"), (0.110, 0.045, 8, "glow-white")])
    heads["Clonk"] = face
    return heads


# --------------------------------------------------------------------------
# Range
# --------------------------------------------------------------------------

RANGE = PropSpec("Range", "range", triangle_budget=1600,
                 parts={"Still": None, "Mover": None, "StillPop": None, "MoverPop": None},
                 materials=(SOLID, GLOW))

# The rail the mover rides: its top, and how far either side of the middle a trolley can go.
RAIL_TOP = 0.130
RAIL_HALF = 0.740
RANGE_END = 0.820
# The still target: where it hinges on its post, and its centre.
STILL_HINGE = 1.070
STILL_CENTRE = 1.300
STILL_RADIUS = 0.210
# Half the thickness of a target board.
BOARD = 0.016


def build_range(mesh):
    """A target stand to set down: a bullseye bunny on a post, and a carrot that rides the rail.

    Both targets face along forward, towards whoever stands in front of the
    stand. The post is at the stand's own left end (Blender +X, Unity -X).
    """
    stand = mesh.part()
    stand.loft([rect(at(side * RAIL_HALF, 0.0, RAIL_TOP - 0.030), FORWARD, UP, 0.030, 0.030) for side in (-1, 1)], "ink")
    # Checkers down the front of the rail and along its top.
    columns = int(round(2.0 * RAIL_HALF / 0.060))
    for column in range(columns):
        x = -RAIL_HALF + 0.060 * (column + 0.5)
        for row in range(4):
            if (column + row) % 2:
                continue
            if row < 2:
                stand.polygon(rect(at(x, 0.030 + HAIR, RAIL_TOP - 0.045 + 0.030 * row), X, UP, 0.030, 0.015), "white", FORWARD)
            else:
                stand.polygon(rect(at(x, 0.015 - 0.030 * (row - 2), RAIL_TOP + HAIR), X, FORWARD, 0.030, 0.015), "white", UP)
    for side in (-1, 1):
        middle = at(side * RANGE_END)
        stand.loft([chamfered_rect(middle, X, BACK, 0.060, 0.240, 0.030),
                    chamfered_rect(middle + UP * 0.045, X, BACK, 0.060, 0.240, 0.030),
                    chamfered_rect(middle + UP * 0.070, X, BACK, 0.042, 0.215, 0.022)], "violet", cap_end="violet")
        stand.loft([chamfered_rect(middle + UP * 0.060, X, BACK, 0.080, 0.058, 0.016),
                    chamfered_rect(middle + UP * 0.150, X, BACK, 0.080, 0.058, 0.016),
                    chamfered_rect(middle + UP * 0.166, X, BACK, 0.064, 0.044, 0.012)], "lavender", cap_end="lavender")

    # The post, striped like a barber's pole, with the hinge pin through its top.
    post = at(RANGE_END)
    stripes = [0.166 + (STILL_HINGE - 0.166) * k / 6.0 for k in range(7)]
    stand.lathe(post, UP, [(height, 0.028) for height in stripes], ["ice", "blue"] * 3, segments=6, phase=0.5)
    stand.lathe(post + UP * STILL_HINGE - X * 0.050, X, [(0.0, 0.021), (0.100, 0.021)], "brass", segments=6,
                cap_start="brass", cap_end="brass")

    # A pennant at the other end.
    pole = at(-RANGE_END)
    stand.lathe(pole, UP, [(0.166, 0.016), (0.960, 0.016)], "ice", segments=5, cap_end="ice")
    stand.ellipsoid(pole + UP * 0.975, (0.026, 0.026, 0.026), "banana", segments=6, rings=4)
    two_sided(stand, [pole + UP * 0.940, pole + UP * 0.790, pole + UP * 0.865 + X * 0.260], "magenta", "magenta", FORWARD)

    # The bullseye bunny: target rings with a pair of rabbit ears, hinged at its foot.
    hinge = post + UP * STILL_HINGE
    centre = post + UP * STILL_CENTRE
    still = mesh.part("Still")
    slab(still, hinge + UP * 0.018, X, FORWARD, UP, 0.034, BOARD, 0.022, "ink", start=False, end=False)
    still.lathe(centre, FORWARD, [(-BOARD, STILL_RADIUS), (BOARD, STILL_RADIUS), (BOARD, 0.166), (BOARD, 0.122),
                                  (BOARD, 0.078), (BOARD, 0.038), (BOARD + 0.008, 0.038)],
                ["ink", "magenta", "white", "cyan", "white", "magenta"], segments=20, cap_start="violet",
                cap_end="magenta")
    for side in (-1.0, 1.0):
        along = UP * math.cos(math.radians(13.0)) + X * (side * math.sin(math.radians(13.0)))
        across = FORWARD.cross(along)
        ear = centre + UP * 0.180 + X * (side * 0.088) + along * 0.150
        still.loft([ring_points(ear + FORWARD * (BOARD * face), along, across, 0.165, 0.050, 8) for face in (-1, 1)],
                   "ink", cap_start="violet", cap_end="white")
        still.polygon(ring_points(ear + FORWARD * (BOARD + HAIR) - along * 0.008, along, across, 0.118, 0.026, 6),
                      "pink", FORWARD)
    bullseye = centre + FORWARD * (BOARD + 0.008)
    still_pop = mesh.part("StillPop", GLOW)
    burst(still_pop, bullseye + FORWARD * 0.020, X, UP,
          [([0.310, 0.240], 0.130, 9, "glow-warm"), (0.160, 0.070, 8, "glow-white")])

    # The mover: a carrot board on a stick, on a trolley astride the rail.
    seat = at(0.0, 0.0, RAIL_TOP)
    mover = mesh.part("Mover")
    mover.loft([chamfered_rect(seat - UP * 0.028, X, BACK, 0.092, 0.050, 0.012),
                chamfered_rect(seat + UP * 0.052, X, BACK, 0.092, 0.050, 0.012),
                chamfered_rect(seat + UP * 0.072, X, BACK, 0.074, 0.036, 0.010)], "banana", cap_end="banana")
    for x in (-0.056, 0.056):
        for facing in (FORWARD, BACK):
            axle = seat + X * x - UP * 0.006 + facing * 0.050
            mover.lathe(axle, facing, [(0.0, 0.032), (0.013, 0.032)], "ink", segments=8, cap_end="ink")
            mover.polygon(ring_points(axle + facing * (0.013 + HAIR), X, UP, 0.013, 0.013, 6), "orange", facing)
    mover.lathe(seat, UP, [(0.072, 0.014), (0.240, 0.014)], "ice", segments=5)
    carrot = [(0.0, 0.200), (0.036, 0.290), (0.066, 0.392), (0.071, 0.446), (0.052, 0.478), (0.0, 0.488),
              (-0.052, 0.478), (-0.071, 0.446), (-0.066, 0.392), (-0.036, 0.290)]
    mover.loft([[seat + X * x + UP * up + FORWARD * (BOARD * face) for x, up in carrot] for face in (-1, 1)],
               "orange", cap_start="orange", cap_end="orange")
    for degrees, length in ((-30.0, 0.095), (0.0, 0.125), (30.0, 0.095)):
        along = UP * math.cos(math.radians(degrees)) + X * math.sin(math.radians(degrees))
        across = FORWARD.cross(along)
        root = seat + UP * 0.474
        leaf = [root - along * 0.010, root + along * (length * 0.45) + across * 0.024, root + along * length,
                root + along * (length * 0.45) - across * 0.024]
        mover.loft([[point + FORWARD * (0.010 * face) for point in leaf] for face in (-1, 1)], "leaf",
                   cap_start="leaf", cap_end="leaf")
    mark = seat + UP * 0.400 + FORWARD * BOARD
    for radius, swatch, layer in ((0.050, "white", 1.0), (0.031, "magenta", 2.0), (0.013, "white", 3.0)):
        mover.polygon(ring_points(mark + FORWARD * (HAIR * layer), X, UP, radius, radius, 10), swatch, FORWARD)
    mover_pop = mesh.part("MoverPop", GLOW)
    burst(mover_pop, mark + FORWARD * 0.020, X, UP,
          [([0.220, 0.170], 0.095, 9, "glow-warm"), (0.115, 0.050, 8, "glow-white")])
    return {"Still": hinge, "Mover": seat, "StillPop": bullseye, "MoverPop": mark}


# --------------------------------------------------------------------------
# Pouch
# --------------------------------------------------------------------------

POUCH = PropSpec("Pouch", "pouch", triangle_budget=400)

POUCH_DEPTH = 0.076


def build_pouch(mesh):
    """An open quiver for the right hip: its back is the plane through the hold point, its body is to the right."""
    pouch = mesh.part()
    low, band, high = -0.070, 0.044, 0.070

    def outline(up, half_width, inset=0.0):
        return chamfered_rect(RIGHT * (POUCH_DEPTH / 2.0) + UP * up, BACK, LEFT, half_width - inset,
                              POUCH_DEPTH / 2.0 - inset, 0.020 - inset * 0.4)

    pouch.loft([outline(low, 0.050), outline(band, 0.060), outline(high, 0.064)], ["violet", "orange"],
               cap_start="violet")
    lip, wall, floor = outline(high, 0.064), outline(high, 0.064, 0.007), outline(high - 0.034, 0.064, 0.009)
    middle = RIGHT * (POUCH_DEPTH / 2.0) + UP * high
    for k in range(8):
        k1 = (k + 1) % 8
        pouch.polygon([lip[k], lip[k1], wall[k1], wall[k]], "orange", UP)
        side = [wall[k], wall[k1], floor[k1], floor[k]]
        pouch.polygon(side, "ink", middle - (side[0] + side[1]) / 2.0)
    pouch.polygon(floor, "ink", UP)
    rabbit_badge(pouch, RIGHT * (POUCH_DEPTH + HAIR) - UP * 0.022, RIGHT, 0.017, "pink")

    # Three darts, tails up, and a planet and a ball on top of the heap.
    for x, forward, tilt_x, tilt_forward, rise, turn in ((-0.022, 0.034, 0.10, 0.22, 0.128, 0.3),
                                                         (-0.052, 0.008, -0.20, 0.04, 0.142, 1.3),
                                                         (-0.026, -0.010, 0.06, -0.12, 0.118, 2.2)):
        along = (UP + X * tilt_x + FORWARD * tilt_forward).normalized()
        foot = at(x, forward, high - 0.030)
        tail = foot + along * (rise - (high - 0.030))
        pouch.lathe(foot, along, [(0.0, 0.0075), ((tail - foot).length - 0.006, 0.0075), ((tail - foot).length, 0.0055)],
                    ["banana", "orange"], segments=5, cap_end="orange")
        dart_fins(pouch, tail - along * 0.002, -along, 0.042, 0.023, 0.0075, "cyan", turn=turn)
    planet = at(-0.040, -0.030, high + 0.020)
    tilt = Matrix.Translation(planet) @ Matrix.Rotation(math.radians(-24.0), 4, "Y") @ Matrix.Rotation(math.radians(18.0), 4, "X")
    pouch.ellipsoid(planet, (0.022, 0.022, 0.022), ["violet", "lavender", "pink", "lavender"], segments=6, rings=4)
    for swatch, profile in (("banana", [(0.0005, 0.033), (0.0005, 0.026)]), ("orange", [(-0.0005, 0.026), (-0.0005, 0.033)])):
        pouch.lathe(ORIGIN, UP, profile, swatch, segments=8, matrix=tilt)
    pouch.ellipsoid(at(-0.022, 0.006, high - 0.004), (0.017, 0.017, 0.017), "cyan", segments=5, rings=4)
    return {}


PROPS = [
    (TESTER, build_tester),
    (SHOT, build_shots),
    (SHIELD, build_shield),
    (RANGE, build_range),
    (POUCH, build_pouch),
]

if __name__ == "__main__":
    main_build(PROPS, REPO / "blender", MODELS)
