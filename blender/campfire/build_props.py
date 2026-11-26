"""Builds the skill-check props: the campfire, the match that lights it and the skewer that toasts over it.

    blender -b --python blender/campfire/build_props.py [-- --only STEM] [-- --previews DIR]

Each prop is modelled from the code below, saved as `blender/<stem>.blend`,
checked against the wirenook prop contract and exported to the package's
`Models/<stem>.fbx`. See README.md beside this file.

Sides: a prop's forward is Blender -Y and its up is +Z, which puts the
wearer's LEFT on Blender +X. Unity mirrors X on import, so Blender +X is
Unity -X.

Everything here is in the one solid material. Fire, embers and sparks are
emissive swatches on it; a second material would cost the avatar a slot.
"""

import math
import pathlib
import random
import sys

sys.dont_write_bytecode = True

REPO = pathlib.Path(__file__).resolve().parents[2]
MODELS = REPO / "Packages" / "net.wirenook.contacts" / "Models"
LIBRARY = REPO.parent / "wirenook-assets" / "tools" / "blender"
if not (LIBRARY / "wirenook_props.py").is_file():
    raise SystemExit(f"The shared prop kit is missing: {LIBRARY / 'wirenook_props.py'}\n"
                     "Clone wirenook-assets beside this repository and run again.")
sys.path.insert(0, str(LIBRARY))

from mathutils import Vector

from wirenook_props import FORWARD, UP, PropSpec, frame, main_build, ring_points

X = Vector((1.0, 0.0, 0.0))
BACK = -FORWARD
DOWN = -UP

ORIGIN = Vector((0.0, 0.0, 0.0))


# --------------------------------------------------------------------------
# Shapes shared by the props
# --------------------------------------------------------------------------


def at(x=0.0, forward=0.0, up=0.0):
    """A point `x` to the wearer's left, `forward` ahead and `up` above the hold point."""
    return X * x + FORWARD * forward + UP * up


def rect(centre, u, v, half_u, half_v):
    centre = Vector(centre)
    return [centre + u * (half_u * a) + v * (half_v * b) for a, b in ((1, 1), (-1, 1), (-1, -1), (1, -1))]


def around(degrees, reach=1.0):
    """A level offset `reach` from the middle, `degrees` round from the wearer's left towards the back."""
    angle = math.radians(degrees)
    return (X * math.cos(angle) + BACK * math.sin(angle)) * reach


# A flame's outline, foot to tip: (how far up, how wide, how far along its sway). Fat low down and
# quick to a point, so it reads as a teardrop and not a cone. Three bands, or four for a rounder one.
TONGUE = ((0.0, 0.50, 0.0), (0.25, 1.0, -0.30), (0.60, 0.74, 0.10), (1.0, 0.03, 1.0))
TEARDROP = ((0.0, 0.50, 0.0), (0.18, 1.0, -0.30), (0.45, 0.86, -0.08), (0.74, 0.46, 0.34), (1.0, 0.03, 1.0))


def flame(part, base, axis, height, radius, swatches, segments=5, sway=None, phase=0.0):
    """A tongue of fire standing on `base`: it bellies out one way and its tip curls over the other, by `sway`.

    A closed, faceted body, so it is a flame from every side. Its foot is
    left open and has to be buried in whatever is burning. One swatch per
    band: three for a tongue, four for a teardrop.
    """
    u, v, w = frame(axis)
    base, sway = Vector(base), Vector(sway) if sway is not None else Vector()
    stations = TEARDROP if len(swatches) == 4 else TONGUE
    rings = [ring_points(base + w * (height * distance) + sway * drift, u, v, radius * scale, radius * scale, segments, phase)
             for distance, scale, drift in stations]
    part.loft(rings, list(swatches), cap_end=swatches[-1], smooth=True)


def lump(part, centre, along, across, long, wide, tall, swatches, dice, sides=5, sink=0.0, crown=0.6):
    """A rough stone or coal sitting on `centre`: two uneven bands and a flat top, no two alike.

    `swatches` are the lower band, the upper band and the top.
    """
    centre = Vector(centre)
    turn = dice.uniform(0.0, 1.0)

    def outline(height, scale, wobble):
        points = []
        for k in range(sides):
            angle = 2.0 * math.pi * (k + turn) / sides
            reach = scale * dice.uniform(1.0 - wobble, 1.0 + wobble)
            points.append(centre + along * (long * reach * math.cos(angle)) + across * (wide * reach * math.sin(angle))
                          + UP * (height * dice.uniform(1.0 - wobble, 1.0 + wobble)))
        return points

    low, high, top = swatches
    part.loft([outline(-sink, 0.9, 0.0), outline(tall * 0.5, 1.0, 0.12), outline(tall, crown, 0.14)], [low, high],
              cap_end=top)


def split_log(part, foot, top, radius, roll, bark="wood-dark", heart="wood", end="brass"):
    """A wedge split from a log, lying from `foot` to `top`: a round bark back and two pale split faces.

    `roll` turns the wedge about its own length, in degrees; at zero the
    bark faces up and out.
    """
    foot, top = Vector(foot), Vector(top)
    tangent = (top - foot).normalized()
    level = UP.cross(tangent).normalized()
    normal = tangent.cross(level)
    if normal.z < 0.0:
        normal = -normal
    turn = math.radians(roll)
    outline = [(radius * math.cos(math.radians(a)), radius * math.sin(math.radians(a))) for a in (10.0, 63.0, 117.0, 170.0)]
    outline.append((0.0, -0.5 * radius))
    section = [(x * math.cos(turn) - y * math.sin(turn), x * math.sin(turn) + y * math.cos(turn)) for x, y in outline]
    part.sweep([foot, top], normal, section, [bark, bark, bark, heart, heart], hard_section=True, cap_ends=False)
    across = tangent.cross(normal)
    for point, facing in ((foot, -tangent), (top, tangent)):
        part.polygon([point + across * x + normal * y for x, y in section], end, facing)


# --------------------------------------------------------------------------
# Campfire
# --------------------------------------------------------------------------

CAMPFIRE = PropSpec("Campfire", "campfire", triangle_budget=900,
                    parts={"Flame": None, "Embers": None, "Spark": None, "Smoke": None})

# How far from the middle the stones' centres sit; their outer edges make a ring 0.70 m across.
CAMPFIRE_RING = 0.292
# Where each part's bone is, above the middle of the fire.
CAMPFIRE_FLAME = 0.06
CAMPFIRE_EMBERS = 0.05
CAMPFIRE_SPARK = 0.20
CAMPFIRE_SMOKE = 0.30
# The fire at full size: how far its tallest tongue reaches above the flame's bone.
CAMPFIRE_FLAME_HEIGHT = 0.50
# Round the ring, in degrees: where each log's foot is.
CAMPFIRE_LOGS = (28.0, 118.0, 204.0, 296.0)

# The twelve corners of an icosahedron and six of the twenty faces between them: directions evenly spread.
_PHI = (1.0 + math.sqrt(5.0)) / 2.0
SPIKES = [Vector(v).normalized() for a in (-1.0, 1.0) for b in (-_PHI, _PHI)
          for v in ((0.0, a, b), (a, b, 0.0), (b, 0.0, a))]
STRAYS = [Vector(v).normalized() for v in ((1.0, 1.0, 1.0), (-1.0, 1.0, 1.0), (1.0, -1.0, 1.0), (-1.0, -1.0, 1.0),
                                             (1.0, -1.0, -0.4), (-1.0, 1.0, -0.4))]


def build_campfire(mesh):
    """A campfire to set down: a ring of stones, split logs leaned together, and everything a fire does.

    The root is on the ground at the middle of the fire. Unlit it is stones,
    logs and ash; the flame, the embers, the spark of it catching and the
    smoke of it going out are a bone each.
    """
    dice = random.Random(7)

    # The hearth: a patch of ash, darker towards the middle, tucked under the stones.
    hearth = mesh.part()
    for radius, lift, swatch, count in ((0.262, 0.004, "grey-dark", 10), (0.185, 0.007, "soot", 8)):
        rim = [UP * lift + around(360.0 * (k + 0.3) / count, radius * dice.uniform(0.9, 1.04)) for k in range(count)]
        hearth.polygon(rim, swatch, UP)

    # Eight stones, no two the same size, shoulder to shoulder.
    tones = (("night-3", "grey-mid", "grey-light"), ("grey-dark", "night-3", "grey-mid"),
             ("night-3", "lilac-3", "lilac-0"), ("night-3", "grey-mid", "grey-light"))
    sizes = ((0.118, 0.070, 0.105), (0.098, 0.064, 0.078), (0.124, 0.072, 0.118), (0.102, 0.062, 0.070),
             (0.112, 0.068, 0.096), (0.120, 0.066, 0.086), (0.096, 0.070, 0.112), (0.110, 0.064, 0.080))
    spot = 6.0
    share = 360.0 / sum(long for long, _wide, _tall in sizes)
    for index, (long, wide, tall) in enumerate(sizes):
        out = around(spot + 0.5 * share * long)
        reach = CAMPFIRE_RING - (wide - 0.066)
        lump(hearth, out * reach, UP.cross(out), out, long, wide, tall, tones[(index * 3) % len(tones)], dice,
             sides=6, sink=0.004)
        spot += share * long

    # Four split logs leaned into a low cone, each passing beside the others at the top.
    for index, degrees in enumerate(CAMPFIRE_LOGS):
        out = around(degrees)
        beside = UP.cross(out)
        foot = out * 0.196 + UP * 0.024
        top = out * -0.036 + beside * 0.030 + UP * (0.246 + 0.007 * (index % 2))
        split_log(hearth, foot, top, 0.045 + 0.003 * (index % 2), (0.0, 150.0, -35.0, 205.0)[index])

    # The fire: a yellow heart inside a ring of orange tongues that lean in to red tips.
    fire = mesh.part("Flame")
    seat = UP * CAMPFIRE_FLAME
    flame(fire, seat, UP, CAMPFIRE_FLAME_HEIGHT, 0.104, ["glow-warm", "glow-warm", "glow-warm", "glow-orange"],
          segments=6, sway=around(70.0, 0.060))
    tongues = ((250.0, 0.100, 0.350, 0.060), (322.0, 0.106, 0.235, 0.056), (34.0, 0.102, 0.305, 0.059),
               (106.0, 0.106, 0.215, 0.054), (178.0, 0.104, 0.275, 0.058))
    for index, (degrees, reach, height, radius) in enumerate(tongues):
        flame(fire, seat + around(degrees, reach), UP, height, radius, ["glow-orange", "glow-orange", "glow-red"],
              sway=around(degrees, 0.026) + around(degrees + 90.0, 0.036), phase=0.3 * index)

    # Coals in the gaps between the logs' feet, and two in the middle.
    embers = mesh.part("Embers")
    coals = [(0.5 * (a + b), 0.128) for a, b in zip(CAMPFIRE_LOGS, CAMPFIRE_LOGS[1:] + (CAMPFIRE_LOGS[0] + 360.0,))]
    coals += [(70.0, 0.045), (240.0, 0.050)]
    for index, (degrees, reach) in enumerate(coals):
        out = around(degrees + dice.uniform(-8.0, 8.0))
        tone = (("glow-red", "glow-orange", "glow-warm"), ("glow-red", "glow-red", "glow-orange"))[index % 2]
        lump(embers, out * reach + UP * 0.006, UP.cross(out), out, dice.uniform(0.040, 0.052), dice.uniform(0.030, 0.038),
             dice.uniform(0.036, 0.052), tone, dice, sides=4, crown=0.55)

    # The moment it catches: a spiky star with a white heart, and a few sparks flying clear of it.
    spark = mesh.part("Spark")
    pop = UP * CAMPFIRE_SPARK
    spark.ellipsoid(pop, (0.042, 0.042, 0.042), "glow-white", segments=4, rings=2)
    for index, way in enumerate(SPIKES):
        length = (0.150, 0.112, 0.130)[index % 3]
        spark.lathe(pop + way * 0.010, way, [(0.0, 0.030), (length - 0.010, 0.0)],
                    ("glow-warm", "glow-orange")[index % 2], segments=3, phase=0.25 * index)
    for index, way in enumerate(STRAYS):
        reach = 0.088 + 0.012 * (index % 2)
        spark.lathe(pop + way * reach, way, [(0.0, 0.0), (0.020, 0.0105), (0.040, 0.0)],
                    ("glow-white", "glow-warm")[index % 2], segments=3, phase=0.4 * index)

    # Put out: three puffs of smoke climbing from just above the logs, each bigger than the last.
    smoke = mesh.part("Smoke")

    def shade(middle, radius):
        def tone(point):
            height = (point.z - middle) / radius
            return "grey-light" if height < -0.3 else "lilac-4" if height < 0.45 else "paper"
        return tone

    volumes = []
    puffs = ((at(0.000, 0.000, 0.368), (0.070, 0.066, 0.068), at(0.050, 0.018, 0.384), 0.044),
             (at(0.034, 0.020, 0.497), (0.084, 0.080, 0.075), at(-0.036, -0.016, 0.474), 0.052),
             (at(-0.022, -0.020, 0.655), (0.104, 0.100, 0.095), at(0.060, 0.030, 0.628), 0.062))
    for index, (centre, radii, bud, bud_radius) in enumerate(puffs):
        volumes.append(smoke.ellipsoid(centre, radii, shade(centre.z, radii[2]), segments=7, rings=4, phase=0.5 * index))
        volumes.append(smoke.ellipsoid(bud, (bud_radius,) * 3, shade(centre.z, radii[2]), segments=5, rings=3))
    smoke.cull_enclosed(volumes)

    return {"Flame": seat, "Embers": UP * CAMPFIRE_EMBERS, "Spark": pop, "Smoke": UP * CAMPFIRE_SMOKE}


# --------------------------------------------------------------------------
# Match
# --------------------------------------------------------------------------

MATCH = PropSpec("Match", "match", triangle_budget=160, parts={"Flame": None})

# The match along its length: its tail behind the grip centre, and the tip of its head ahead.
MATCH_TAIL = -0.030
MATCH_TIP = 0.140
# The middle of the head, where the flame's bone is.
MATCH_HEAD = 0.124


def build_match(mesh):
    """A wooden match as long as a hand, held in the fist with its head forward."""
    match = mesh.part()
    half = 0.0056
    match.loft([rect(at(0.0, forward, 0.0), X, UP, half, half) for forward in (MATCH_TAIL, MATCH_HEAD - 0.012)],
               "cream", cap_start="brass")
    match.lathe(ORIGIN, FORWARD, [(MATCH_HEAD - 0.019, 0.0072), (MATCH_HEAD - 0.010, 0.0125), (MATCH_HEAD + 0.003, 0.0135),
                                  (MATCH_HEAD + 0.012, 0.0092), (MATCH_TIP, 0.0)],
                "orange", segments=8, sharp="none")

    lit = mesh.part("Flame")
    head = at(0.0, MATCH_HEAD, 0.0)
    flame(lit, head, UP, 0.062, 0.0160, ["glow-warm", "glow-warm", "glow-orange", "glow-red"], segments=6,
          sway=BACK * 0.009)
    return {"Flame": head}


# --------------------------------------------------------------------------
# Skewer
# --------------------------------------------------------------------------

SKEWER_STAGES = ("White", "Tan", "Golden", "Dark", "Burnt")

SKEWER = PropSpec("Skewer", "skewer", triangle_budget=420,
                  parts={**{stage: None for stage in SKEWER_STAGES}, "Flame": None})

# The stick along its length, and where the marshmallow's centre is on it.
SKEWER_TAIL = -0.040
SKEWER_TIP = 0.460
SKEWER_MALLOW = 0.430
# The marshmallow: across, and along the stick.
MALLOW_RADIUS = 0.025
MALLOW_HALF = 0.0225
MALLOW_BEVEL = 0.0065
BURNT_SCALE = 0.85


def build_skewer(mesh):
    """A toasting stick held in the fist, pointing forward, with a marshmallow near its tip.

    The marshmallow is there five times over, one for each stage of
    toasting, all in the same place: Unity shows one and scales the rest
    away.
    """
    stick = mesh.part()
    # A twig, not a dowel: it wanders off the line between the grip and the
    # marshmallow, and is on it at both. Its tail is set a little off the
    # line so that the first length passes through the grip centre.
    bend = (0.175, -0.005, 0.010)
    tail = SKEWER_TAIL / bend[0]
    spine = ((SKEWER_TAIL, bend[1] * tail, bend[2] * tail, 0.0066), (*bend, 0.0058),
             (0.295, 0.004, -0.006, 0.0048), (0.385, 0.0, 0.0, 0.0040), (SKEWER_TIP, 0.0, 0.0, 0.0022))
    stick.loft([ring_points(at(x, forward, up), X, UP, radius, radius, 4, 0.5) for forward, x, up, radius in spine],
               ["wood-dark", "wood-dark", "wood", "wood"], cap_start="wood", cap_end="wood", smooth=True)

    centre = at(0.0, SKEWER_MALLOW, 0.0)
    plain = [(-MALLOW_HALF, MALLOW_RADIUS - MALLOW_BEVEL), (-MALLOW_HALF + MALLOW_BEVEL, MALLOW_RADIUS),
             (MALLOW_HALF - MALLOW_BEVEL, MALLOW_RADIUS), (MALLOW_HALF, MALLOW_RADIUS - MALLOW_BEVEL)]

    def mallow(stage, bands, ends, profile=plain):
        mesh.part(stage).lathe(centre, FORWARD, profile, bands, segments=8, phase=0.5, cap_start=ends, cap_end=ends)

    mallow("White", "white", "white")
    # Just starting to colour: a band round its middle.
    banded = plain[:2] + [(-0.0075, MALLOW_RADIUS), (0.0075, MALLOW_RADIUS)] + plain[2:]
    mallow("Tan", ["white", "white", "brass", "white", "white"], "white", banded)
    mallow("Golden", ["wood", "brass", "wood"], "brass")

    # Left too long: dark all over and darker in patches.
    def patchy(point):
        offset = point - centre
        degrees = math.degrees(math.atan2(offset.z, offset.x)) % 360.0
        patch = int(degrees // 45.0) + (3 if offset.dot(FORWARD) > 0.012 else 0)
        return ("wood-dark", "soot", "wood-dark", "wood", "wood-dark", "wood-dark", "soot", "wood")[patch % 8]

    mallow("Dark", [patchy, patchy, patchy], "wood-dark")

    # Burnt: smaller, out of shape, and one ember still alight in it.
    burnt = mesh.part("Burnt")
    dice = random.Random(23)
    rings = []
    for distance, radius in plain:
        dent = [dice.uniform(0.84, 1.12) for _ in range(8)]
        rings.append([centre + FORWARD * (distance * BURNT_SCALE * dice.uniform(0.9, 1.1))
                      + (point - centre) * (BURNT_SCALE * dent[k])
                      for k, point in enumerate(ring_points(centre, X, UP, radius, radius, 8, 0.5))])

    def charred(point):
        offset = point - centre
        return ("soot", "night-0", "soot", "grey-dark", "night-0")[int((math.degrees(math.atan2(offset.z, offset.x)) % 360.0) // 72.0)]

    burnt.loft(rings, [charred, "soot", charred], cap_start="night-0", cap_end="night-0", smooth=True)
    out = (X * 0.75 + UP * 0.66).normalized()
    burnt.lathe(centre + FORWARD * 0.004 + out * 0.0135, out, [(0.0, 0.0075), (0.0105, 0.0)], "glow-orange", segments=3)

    # Caught fire: a flame standing on top of whichever marshmallow is showing.
    alight = mesh.part("Flame")
    flame(alight, centre + UP * 0.010, UP, 0.075, 0.020, ["glow-warm", "glow-warm", "glow-orange", "glow-red"],
          sway=BACK * 0.013 + X * 0.005)

    heads = {stage: centre for stage in SKEWER_STAGES}
    heads["Flame"] = centre
    return heads


PROPS = [
    (CAMPFIRE, build_campfire),
    (MATCH, build_match),
    (SKEWER, build_skewer),
]

if __name__ == "__main__":
    main_build(PROPS, REPO / "blender" / "campfire", MODELS)
