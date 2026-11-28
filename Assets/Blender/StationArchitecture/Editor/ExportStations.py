"""Create new station game copies without saving any authored source file.

Run explicitly, after coordinating with the open Unity editor:
  D:/blender.exe --background --disable-autoexec --python <this file> --
  D:/blender.exe --background --disable-autoexec --python <this file> -- --stations Handaeap Sangnoksu

Ansan is disabled by default because its authored lower hall disagrees with the
verified floor plan. --ansan-platform-only enables only its platforms, canopy,
platform furniture and PSD; a verified upper concourse is a separate task.
--enable Ansan explicitly exports the complete authored geometry instead.

Coordinates follow the existing AnsanLineStations exporter: author Z is height,
author Y maps through the existing 40-door piecewise map, author X receives the
same inner-edge correction. Height is ONLY translated to platform top 1.265.
No under-platform compression, inferred floors, track changes or source saves.

Each new FBX has LOD0/LOD1 roots and paired LOD0_Static_%+04d /
LOD1_Static_%+04d nodes in 40 m route bins. PSD_Front and PSD_Rear are shared
animated meshes outside both LOD roots. The Unity setup must select one static
LOD at a time and include the shared PSD in both levels. Empty far chunks are
reported explicitly. Oido reuses its existing Compact FBX and PSD bindings.
"""

import argparse
import bisect
import hashlib
import json
import math
import re
import sys
from collections import Counter
from pathlib import Path

import bpy
from mathutils import Vector


ROOT = Path(__file__).resolve().parents[4]
OUTPUT = ROOT / "Assets/Blender/StationArchitecture"
REPORT = OUTPUT / "StationArchitectureExport.json"
SCENE = ROOT / "Assets/Scene/Oido_Run.unity"
PLATFORM_TOP = 1.265
PLATFORM_INNER_EDGE = 4.29
TRACK_MIDPOINT_X = 2.65
CHUNK_LENGTH = 40.0
LEAF_PATTERN = re.compile(r"^PSD_(T\d+)_D(\d+)_Leaf_([AB])$")
STRIP_NAME_SUFFIX = re.compile(r"\.\d{3}$")

# Ground datum 0 is the authored coordinate reference, not a measured story
# count. Floor object bounds and upward horizontal face levels are measured
# separately and reported. Source files and existing game FBXs are never saved.
STATIONS = [
    dict(station="Oido", index=0, enabled=True, reuse_existing=True,
         source="Assets/Blender/OidoStation_Compact.fbx", ground=0.0,
         existing_psd="Assets/Blender/OidoScreenDoors.fbx"),
    dict(station="Jeongwang", index=1, enabled=True,
         source="Assets/Blender/Line4_Jeongwang_v1.blend", reference_track="T01", active_track="T01",
         ground=0.0, expected_top=6.78, floor_pattern=r"^Concourse_(Tile|Terrace)$"),
    dict(station="SingilOncheon", index=2, enabled=True,
         source="Assets/Blender/Line4_SingilOncheon_v1.blend", reference_track="T02", active_track="T02",
         ground=0.0, expected_top=1.41, floor_pattern=r"^(Crossover_Tiled_Deck|South_Pedestrian_Plaza)$"),
    dict(station="Ansan", index=3, enabled=False,
         source="Assets/Blender/Line4_Ansan_v1.blend", reference_track="T02", active_track="T02",
         ground=0.0, expected_top=5.01, floor_pattern=r"^(Hall_Floor|Platform_Concourse.*_tile)$",
         disabled_reason="Authored lower hall conflicts with verified upper-concourse floor plan"),
    dict(station="Choji", index=4, enabled=True,
         source="Assets/Blender/Line4_Choji_v1.blend", reference_track="T02", active_track="T02",
         ground=0.0, expected_top=6.53, floor_pattern=r"^Choji_Ground_Hall$"),
    dict(station="Gojan", index=5, enabled=True,
         source="Assets/Blender/Line4_Gojan_v1.fbx", reference_track="T01", active_track="T01",
         ground=0.0, expected_top=6.33, floor_pattern=r"^Gojan_Concourse_(Floor|Terrace)$"),
    dict(station="Jungang", index=6, enabled=True,
         source="Assets/Blender/Line4_Jungang_v1.fbx", reference_track="T01", active_track="T01",
         ground=0.0, expected_top=7.03, floor_pattern=r"^Jungang_Hall_Floor$"),
    dict(station="Handaeap", index=7, enabled=True,
         source="Assets/Blender/Line4_Handaeap_v1.fbx", reference_track="T02", active_track="T02",
         ground=0.0, expected_top=1.41,
         floor_pattern=r"^(Upper_Concourse.*_tile|Roadside_Hall.*_tile|Exit2_Tower.*_tile)$"),
    dict(station="Sangnoksu", index=8, enabled=True,
         source="Assets/Blender/Line4_Sangnoksu_v1.fbx", reference_track="T03", active_track="T03",
         ground=0.0, expected_top=4.68, floor_pattern=r"^Sangnoksu_Hall_Floor$"),
]

ALWAYS_EXCLUDE = ("Rails", "Catenary", "Background", "Distant", "Local", "Stopping")
# Optional surrounding terrain/streets. Preserve Ground_Railway concrete and
# metal retaining structures, Roadside_Hall, all Substructure/Embankment, access
# stairs, forecourts and auxiliary platforms/PSD. These are station architecture.
TERRAIN_PATTERN = re.compile(r"^(Ground|Landscape|Road_|Roads_|Street_)", re.I)
GROUND_STRUCTURE_PATTERN = re.compile(r"^Ground_Railway.*_(concrete|galvanized|steel)$", re.I)
ANSA_PLATFORM_PATTERN = re.compile(r"^(Platforms_|Platform_[+-]\d+_|Canop(?:y|ies)_|PSD_)")
FAR_OMIT_PATTERNS = [
    re.compile(r"^(Signs(?:_|$)|Ten(?:_|$)|Concourse_Fittings|Hall_Fittings)", re.I),
    re.compile(r"^Platform_[+-]\d+_(display|dark|red|muted|steel|line4|white|yellow|tactile)$", re.I),
    re.compile(r"(?:^|_)(Bench|Seat|Bin|Litter|Vending|Validator|TicketGate|Clock|Fastener|Bolt)(?:_|$)", re.I),
    re.compile(r"_(light|tactile)$", re.I),
]
VEGETATION_PATTERN = re.compile(r"(?:foliage|vegetation|tree_crown|shrub|bush)", re.I)
SUPPORT_NAME_PATTERN = re.compile(r"Canop|Column|Pillar|Concourse|Substructure", re.I)
SUPPORT_LIMIT = 200


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--stations", nargs="+", help="Export only these station names")
    parser.add_argument("--enable", action="append", default=[], help="Enable a disabled station")
    parser.add_argument("--disable", action="append", default=[], help="Disable a station")
    parser.add_argument("--ansan-platform-only", action="store_true")
    parser.add_argument("--keep-source-ground", action="store_true")
    parser.add_argument("--far-vegetation-ratio", type=float, default=0.70)
    parser.add_argument("--near-triangle-budget", type=int, default=250000)
    parser.add_argument("--far-triangle-budget", type=int, default=125000)
    parser.add_argument("--static-mesh-budget", type=int, default=32)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    names = {item["station"] for item in STATIONS}
    requested = set(args.stations or names) | set(args.enable) | set(args.disable)
    if requested - names:
        parser.error("Unknown station(s): " + ", ".join(sorted(requested - names)))
    if not .5 <= args.far_vegetation_ratio <= 1:
        parser.error("Vegetation ratio must be between 0.5 and 1.0")
    if min(args.near_triangle_budget, args.far_triangle_budget, args.static_mesh_budget) <= 0:
        parser.error("Budgets must be positive")
    return args


def file_hash(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def scene_doors(scene_text):
    block = re.search(r"^  passengerDoors:\n((?:  - [-\d.]+\n)+)", scene_text, re.M)
    if not block:
        raise ValueError("Train passengerDoors missing from Oido_Run scene")
    doors = [float(v) for v in re.findall(r"^  - ([-\d.]+)$", block[1], re.M)]
    if len(doors) != 40 or any(b >= a for a, b in zip(doors, doors[1:])):
        raise ValueError("Expected exactly 40 ordered passenger door coordinates")
    return doors


def along(value, knots, targets):
    index = max(0, min(len(knots) - 2, bisect.bisect_right(knots, value) - 1))
    t = (value - knots[index]) / (knots[index + 1] - knots[index])
    return targets[index] + (targets[index + 1] - targets[index]) * t


def door_map(objects, station, doors):
    tracks = {}
    for obj in objects:
        match = LEAF_PATTERN.fullmatch(obj.name)
        if match:
            tracks.setdefault(match[1], []).append((int(match[2]), match[3], obj))
    for purpose in ("reference_track", "active_track"):
        track = station[purpose]
        pairs = tracks.get(track, [])
        expected = {(number, leaf) for number in range(1, 41) for leaf in "AB"}
        actual = [(number, leaf) for number, leaf, obj in pairs]
        if len(actual) != 80 or set(actual) != expected:
            raise ValueError((station["station"], purpose, track, "Expected 40 complete PSD A/B pairs", len(actual)))
    reference = tracks[station["reference_track"]]
    centers = [sum(obj.matrix_world.translation.y for number, leaf, obj in reference if number == i) / 2
               for i in range(1, 41)]
    if any(b <= a for a, b in zip(centers, centers[1:])):
        raise ValueError((station["station"], "PSD center ordering"))
    # Preserve the existing 3 m doorway islands. Only car-to-car gaps absorb the
    # remaining spacing difference; height never participates in this mapping.
    scale = abs(doors[1] - doors[0]) / (centers[1] - centers[0])
    knots = [center + offset for center in centers for offset in (-1.5, 1.5)]
    targets = [door - offset * scale for door in doors for offset in (-1.5, 1.5)]
    if any(b <= a for a, b in zip(knots, knots[1:])) or any(b >= a for a, b in zip(targets, targets[1:])):
        raise ValueError((station["station"], "PSD doorway mapping overlaps"))
    active = tracks[station["active_track"]]
    for number in range(1, 41):
        center = sum(obj.matrix_world.translation.y for n, leaf, obj in active if n == number) / 2
        if abs(along(center, knots, targets) - doors[number - 1]) > .002:
            raise ValueError((station["station"], "Reference/active track door centers disagree", number))
    return knots, targets, dict(reference_track=station["reference_track"], active_track=station["active_track"],
                                door_pairs=40, doorway_scale=scale, source_centers=centers,
                                target_centers=doors, all_track_leaf_counts={k: len(v) for k, v in tracks.items()},
                                auxiliary_psd="All non-active tracks retained as fixed geometry")


def world_bounds(obj, mesh):
    points = [obj.matrix_world @ vertex.co for vertex in mesh.vertices]
    if not points:
        raise ValueError("Empty source geometry: " + obj.name)
    return dict(min=[min(p[i] for p in points) for i in range(3)],
                max=[max(p[i] for p in points) for i in range(3)])


def source_geometry(station):
    path = ROOT / station["source"]
    if path.suffix.lower() == ".blend":
        bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False, use_scripts=False)
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False)
    return [obj for obj in bpy.context.scene.objects
            if obj.type in {"MESH", "FONT", "CURVE", "SURFACE"} and not obj.hide_render]


def keep_near(name, args, station):
    if name.startswith(ALWAYS_EXCLUDE):
        return False, "existing_route_track_or_background"
    if station.get("platform_only") and not ANSA_PLATFORM_PATTERN.match(name):
        return False, "Ansan_verified_platform_scope_only"
    if not args.keep_source_ground and TERRAIN_PATTERN.match(name) and not GROUND_STRUCTURE_PATTERN.match(name) and not name.startswith("Road_Footbridge_"):
        return False, "source_terrain_and_surrounding_streets"
    return True, None


def keep_far(obj):
    if obj.type == "FONT":
        return False
    return not any(pattern.search(obj.name) for pattern in FAR_OMIT_PATTERNS)


class Materials:
    def __init__(self):
        self.items = {}
        self.warnings = []

    def canonical(self, material):
        if material is None:
            key = "Architecture_Unassigned"
            material = bpy.data.materials.get(key) or bpy.data.materials.new(key)
            material.diffuse_color = (.5, .5, .5, 1)
        key = STRIP_NAME_SUFFIX.sub("", material.name)
        if key not in self.items:
            canonical = bpy.data.materials.get(key) or material
            canonical.name = key
            self.items[key] = canonical
        canonical = self.items[key]
        if material != canonical and tuple(material.diffuse_color) != tuple(canonical.diffuse_color):
            warning = "Unified same-name material with different diffuse color: " + key
            if warning not in self.warnings:
                self.warnings.append(warning)
        return key, canonical


class MeshGroup:
    def __init__(self):
        self.vertices, self.faces, self.uv = [], [], []
        self.material_indices, self.materials, self.smooth = [], [], []
        self.cache, self.material_slots = {}, {}

    def add(self, obj_index, mesh, poly, coords, materials):
        face = []
        for vertex in poly.vertices:
            key = (obj_index, vertex)
            if key not in self.cache:
                self.cache[key] = len(self.vertices)
                self.vertices.append(coords[vertex])
            face.append(self.cache[key])
        self.faces.append(face)
        uv = mesh.uv_layers.active.data if mesh.uv_layers.active else None
        self.uv.extend(tuple(uv[i].uv) if uv else (0, 0) for i in poly.loop_indices)
        material = mesh.materials[poly.material_index] if poly.material_index < len(mesh.materials) else None
        key, canonical = materials.canonical(material)
        if key not in self.material_slots:
            self.material_slots[key] = len(self.materials)
            self.materials.append(canonical)
        self.material_indices.append(self.material_slots[key])
        self.smooth.append(poly.use_smooth)

    @property
    def triangles(self):
        return sum(len(face) - 2 for face in self.faces)


def append_mesh(groups, obj_index, obj, mesh, point, materials, fixed_name=None):
    coords = [point(obj.matrix_world @ vertex.co) for vertex in mesh.vertices]
    for poly in mesh.polygons:
        mean = sum(-coords[v][1] for v in poly.vertices) / len(poly.vertices)
        key = fixed_name if fixed_name else math.floor(mean / CHUNK_LENGTH) * int(CHUNK_LENGTH)
        groups.setdefault(key, MeshGroup()).add(obj_index, mesh, poly, coords, materials)


def far_mesh(obj, source_mesh, vegetation_ratio):
    """Simplify a temporary copy; never collapse roof/wall/slab geometry.

    Planar dissolve is limited to 0.25 degrees, preserves boundaries and material,
    UV, seam and sharp edges. Collapse decimation is allowed only for explicitly
    named vegetation and never below 50%. Result is already in source local axes.
    """
    copy = source_mesh.copy()
    temporary = bpy.data.objects.new("__StationArchitectureFarTemp", copy)
    bpy.context.scene.collection.objects.link(temporary)
    temporary.matrix_world = obj.matrix_world.copy()
    dissolve = temporary.modifiers.new("Preserve architectural boundaries", "DECIMATE")
    dissolve.decimate_type = "DISSOLVE"
    dissolve.angle_limit = math.radians(.25)
    dissolve.use_dissolve_boundaries = False
    dissolve.delimit = {"MATERIAL", "UV", "SEAM", "SHARP"}
    if VEGETATION_PATTERN.search(obj.name) and vegetation_ratio < 1:
        collapse = temporary.modifiers.new("Vegetation only", "DECIMATE")
        collapse.decimate_type = "COLLAPSE"
        collapse.ratio = vegetation_ratio
    graph = bpy.context.evaluated_depsgraph_get()
    graph.update()
    evaluated = temporary.evaluated_get(graph)
    result = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=graph).copy()
    evaluated.to_mesh_clear()
    bpy.data.objects.remove(temporary, do_unlink=True)
    if copy.users == 0:
        bpy.data.meshes.remove(copy)
    return result


def floor_reference(obj, mesh, height_offset):
    bounds = world_bounds(obj, mesh)
    levels = set()
    normals = obj.matrix_world.to_3x3().inverted().transposed()
    for poly in mesh.polygons:
        if (normals @ poly.normal).normalized().z < .9:
            continue
        points = [obj.matrix_world @ mesh.vertices[i].co for i in poly.vertices]
        low = [min(p[i] for p in points) for i in range(3)]
        high = [max(p[i] for p in points) for i in range(3)]
        if high[2] - low[2] < .02 and high[0] - low[0] > 1 and high[1] - low[1] > .8:
            levels.add(round(sum(p.z for p in points) / len(points), 3))
    return dict(object=obj.name, source_bounds=bounds, source_upward_slab_levels=sorted(levels),
                normalized_bounds_y=[bounds["min"][2] + height_offset, bounds["max"][2] + height_offset],
                normalized_upward_slab_levels=[level + height_offset for level in sorted(levels)],
                interpretation="Geometric floor candidates only; no story count inferred")


def support_candidates(obj, mesh, point):
    """Measure separate vertical components; do not certify load-bearing parts.

    Original and normalized cross sections must both be 0.18 to 1.2 m on
    each horizontal axis, height 1.5 to 8 m, with aligned top/bottom centers.
    The original name/material/component tag remains available for Unity QA.
    """
    if not SUPPORT_NAME_PATTERN.search(obj.name):
        return []
    parents = list(range(len(mesh.vertices)))

    def find(index):
        while parents[index] != index:
            parents[index] = parents[parents[index]]
            index = parents[index]
        return index

    for edge in mesh.edges:
        a, b = edge.vertices
        parents[find(a)] = find(b)
    groups = {}
    for vertex in mesh.vertices:
        groups.setdefault(find(vertex.index), dict(vertices=[], materials=Counter()))["vertices"].append(
            obj.matrix_world @ vertex.co)
    for poly in mesh.polygons:
        groups[find(poly.vertices[0])]["materials"][poly.material_index] += len(poly.vertices) - 2
    candidates = []
    for component, group in enumerate(groups.values()):
        points = group["vertices"]
        low = [min(p[i] for p in points) for i in range(3)]
        high = [max(p[i] for p in points) for i in range(3)]
        width, depth, height = [high[i] - low[i] for i in range(3)]
        if not (1.5 <= height <= 8 and .18 <= width <= 1.2 and .18 <= depth <= 1.2):
            continue
        bottom = [p for p in points if p.z <= low[2] + .01]
        top = [p for p in points if p.z >= high[2] - .01]
        bottom_center = [sum(p[i] for p in bottom) / len(bottom) for i in (0, 1)]
        top_center = [sum(p[i] for p in top) / len(top) for i in (0, 1)]
        if (abs(bottom_center[0] - top_center[0]) > max(.025, width * .12)
                or abs(bottom_center[1] - top_center[1]) > max(.025, depth * .12)):
            continue
        # point() returns Blender export XYZ. This metadata uses normalized
        # game XYZ: (export.x, export.z, -export.y), with game Y vertical.
        mapped = [point(p) for p in points]
        game = [(p[0], p[2], -p[1]) for p in mapped]
        game_min = [min(p[i] for p in game) for i in range(3)]
        game_max = [max(p[i] for p in game) for i in range(3)]
        size = [game_max[0] - game_min[0], game_max[2] - game_min[2]]
        if not all(.18 <= dimension <= 1.2 for dimension in size):
            continue
        center_x = (game_min[0] + game_max[0]) / 2
        center_z = (game_min[2] + game_max[2]) / 2
        names = []
        for index, count in group["materials"].most_common():
            material = mesh.materials[index] if index < len(mesh.materials) else None
            name = STRIP_NAME_SUFFIX.sub("", material.name) if material else "Architecture_Unassigned"
            if name not in names:
                names.append(name)
        candidates.append(dict(name=obj.name + "#" + str(component), source_object=obj.name,
                               source_component=component, tag="measured_vertical_component_candidate",
                               low=[center_x, game_min[1], center_z], high=[center_x, game_max[1], center_z],
                               size=size, material=names[0] if names else "Architecture_Unassigned",
                               materials=names, source_bounds=dict(min=low, max=high),
                               game_bounds=dict(min=game_min, max=game_max),
                               interpretation="Measured geometric candidate; structural function is not established"))
    return candidates


def select_supports(candidates):
    def priority(anchor):
        name = anchor["source_object"]
        if re.search(r"Column|Pillar", name, re.I):
            rank = 0
        elif re.search(r"concrete", anchor["material"], re.I):
            rank = 1
        elif re.search(r"Canop", name, re.I):
            rank = 2
        else:
            rank = 3
        return rank, name, anchor["low"][2], anchor["low"][0], anchor["low"][1]
    selected, seen = [], set()
    for candidate in sorted(candidates, key=priority):
        key = tuple(round(value, 3) for value in candidate["low"] + candidate["high"] + candidate["size"])
        if key in seen:
            continue
        seen.add(key)
        selected.append(candidate)
        if len(selected) >= SUPPORT_LIMIT:
            break
    return selected


def existing_compact_supports(station):
    source = ROOT / station["source"]
    original_hash = file_hash(source)
    objects = source_geometry(station)
    graph = bpy.context.evaluated_depsgraph_get()
    candidates = []
    # Compact is already a game-normalized legacy asset. Its current first-four
    # station import convention reflects author X; it does not use new markers.
    def compact_point(raw):
        return (-raw.x, raw.y, raw.z)
    for obj in objects:
        if not SUPPORT_NAME_PATTERN.search(obj.name):
            continue
        evaluated = obj.evaluated_get(graph)
        mesh = evaluated.to_mesh()
        if mesh:
            candidates.extend(support_candidates(obj, mesh, compact_point))
        evaluated.to_mesh_clear()
    if file_hash(source) != original_hash:
        raise RuntimeError("Existing Compact source changed during measurement")
    return select_supports(candidates), len(candidates)


def named_object(name, mesh=None, parent=None):
    # Renaming an in-memory source collision is safe: authored files are not saved.
    existing = bpy.data.objects.get(name)
    if existing:
        existing.name = "__Source_" + name
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    return obj


def output_mesh(name, group, parent, station):
    if group is None or not group.faces:
        return named_object(name, parent=parent)
    mesh = bpy.data.meshes.new(station + "_" + name)
    mesh.from_pydata(group.vertices, [], group.faces)
    for material in group.materials:
        mesh.materials.append(material)
    layer = mesh.uv_layers.new(name="UVMap")
    if len(layer.data) != len(group.uv):
        raise ValueError((station, name, "UV loop mismatch"))
    for i, value in enumerate(group.uv):
        layer.data[i].uv = value
    for i, poly in enumerate(mesh.polygons):
        poly.material_index = group.material_indices[i]
        poly.use_smooth = group.smooth[i]
    mesh.update()
    return named_object(name, mesh, parent)


def export_station(station, args, doors):
    source = ROOT / station["source"]
    original_hash = file_hash(source)
    objects = source_geometry(station)
    knots, targets, psd = door_map(objects, station, doors)
    graph = bpy.context.evaluated_depsgraph_get()
    platform = [obj for obj in objects if obj.name.startswith("Platforms") and "_tile" in obj.name]
    platform_vertices = []
    for obj in platform:
        evaluated = obj.evaluated_get(graph)
        mesh = evaluated.to_mesh()
        platform_vertices.extend(obj.matrix_world @ vertex.co for vertex in mesh.vertices)
        evaluated.to_mesh_clear()
    if not platform_vertices:
        raise ValueError((station["station"], "Platform tile geometry missing"))
    top = max(p.z for p in platform_vertices)
    if abs(top - station["expected_top"]) > .03:
        raise ValueError((station["station"], "Unexpected platform height", top, station["expected_top"]))
    edge = min(abs(p.x) for p in platform_vertices if abs(p.x) > 1)
    lateral = PLATFORM_INNER_EDGE - edge
    height_offset = PLATFORM_TOP - top

    def point(raw):
        x = raw.x + lateral * max(-1, min(1, raw.x / .5)) + TRACK_MIDPOINT_X
        return (x, -along(raw.y, knots, targets), raw.z + height_offset)

    near, far, animated = {}, {}, {}
    materials = Materials()
    floor_refs, included, excluded, far_omitted, support_components = [], [], [], [], []
    source_triangles = 0
    floor_pattern = re.compile(station["floor_pattern"])
    for obj_index, obj in enumerate(objects):
        keep, reason = keep_near(obj.name, args, station)
        if not keep:
            excluded.append(dict(name=obj.name, reason=reason))
            continue
        evaluated = obj.evaluated_get(graph)
        borrowed = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=graph)
        mesh = borrowed.copy() if borrowed else None
        evaluated.to_mesh_clear()
        # A temporary far-copy modifier updates the dependency graph. Keep an
        # owned mesh copy instead of retaining a borrowed evaluated pointer.
        if mesh is None or not mesh.polygons:
            if mesh is not None:
                bpy.data.meshes.remove(mesh)
            continue
        triangles = sum(len(poly.vertices) - 2 for poly in mesh.polygons)
        source_triangles += triangles
        included.append(dict(name=obj.name, triangles=triangles))
        support_components.extend(support_candidates(obj, mesh, point))
        if floor_pattern.search(obj.name):
            floor_refs.append(floor_reference(obj, mesh, height_offset))
        leaf = LEAF_PATTERN.fullmatch(obj.name)
        if leaf and leaf[1] == station["active_track"]:
            key = "PSD_Front" if leaf[3] == "A" else "PSD_Rear"
            append_mesh(animated, obj_index, obj, mesh, point, materials, key)
        else:
            append_mesh(near, obj_index, obj, mesh, point, materials)
            if keep_far(obj):
                reduced = far_mesh(obj, mesh, args.far_vegetation_ratio)
                append_mesh(far, obj_index, obj, reduced, point, materials)
                bpy.data.meshes.remove(reduced)
            else:
                far_omitted.append(obj.name)
        bpy.data.meshes.remove(mesh)
    if set(animated) != {"PSD_Front", "PSD_Rear"} or any(not group.faces for group in animated.values()):
        raise ValueError((station["station"], "Animated PSD geometry missing"))
    if not near or not far:
        raise ValueError((station["station"], "Static LOD geometry missing"))

    exports = []
    lod0, lod1 = named_object("LOD0"), named_object("LOD1")
    exports.extend((lod0, lod1))
    pairs = []
    for chunk in sorted(set(near) | set(far)):
        near_name, far_name = "LOD0_Static_%+04d" % chunk, "LOD1_Static_%+04d" % chunk
        exports.append(output_mesh(near_name, near.get(chunk), lod0, station["station"]))
        exports.append(output_mesh(far_name, far.get(chunk), lod1, station["station"]))
        pairs.append(dict(chunk=chunk, near=near_name, far=far_name,
                          near_triangles=near[chunk].triangles if chunk in near else 0,
                          far_triangles=far[chunk].triangles if chunk in far else 0,
                          near_mesh_present=chunk in near, far_mesh_present=chunk in far))
    for name, group in sorted(animated.items()):
        exports.append(output_mesh(name, group, None, station["station"]))
    for name, position in [("GameOrigin", (0, 0, 0)), ("TrackForward", (0, -1, 0)),
                           ("TrackUp", (0, 0, 1)), ("TrackLeft", (-1, 0, 0))]:
        marker = named_object(name)
        marker.location = position
        exports.append(marker)
    animated_triangles = sum(group.triangles for group in animated.values())
    near_triangles = sum(group.triangles for group in near.values()) + animated_triangles
    far_triangles = sum(group.triangles for group in far.values()) + animated_triangles
    budget = dict(near_target_triangles=args.near_triangle_budget, far_target_triangles=args.far_triangle_budget,
                  static_mesh_target_per_lod=args.static_mesh_budget, near_triangles=near_triangles,
                  far_triangles=far_triangles, animated_shared_triangles=animated_triangles,
                  near_static_meshes=len(near), far_static_meshes=len(far),
                  near_within_budget=near_triangles <= args.near_triangle_budget,
                  far_within_budget=far_triangles <= args.far_triangle_budget,
                  meshes_within_budget=max(len(near), len(far)) <= args.static_mesh_budget)
    warnings = list(materials.warnings)
    if not all(budget[key] for key in ("near_within_budget", "far_within_budget", "meshes_within_budget")):
        warnings.append("Soft geometry budget exceeded; inspect report before applying in Unity")
    if near_triangles > 600000 or far_triangles > 600000:
        raise ValueError((station["station"], "Hard triangle ceiling exceeded", near_triangles, far_triangles))
    bpy.ops.object.select_all(action="DESELECT")
    for obj in exports:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = exports[0]
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1
    destination = OUTPUT / ("Line4_" + station["station"] + "_Architecture.fbx")
    if destination.resolve() == source.resolve() or destination.parent.resolve() != OUTPUT.resolve():
        raise ValueError("Unsafe game-copy destination")
    bpy.ops.export_scene.fbx(filepath=str(destination), use_selection=True, object_types={"MESH", "EMPTY"},
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_unit_scale=True,
                             global_scale=1, use_mesh_modifiers=True, use_triangles=True, add_leaf_bones=False,
                             bake_anim=False, path_mode="STRIP")
    if file_hash(source) != original_hash:
        raise RuntimeError("Authored source changed during export: " + str(source))
    return dict(station=station["station"], station_index=station["index"], status="exported",
                source=station["source"], source_sha256=original_hash,
                output=str(destination.relative_to(ROOT)).replace("\\", "/"),
                scope="platform_only" if station.get("platform_only") else "authored_architecture",
                source_platform_top=top, normalized_platform_top=PLATFORM_TOP,
                source_platform_inner_edge=edge, lateral_edge_correction=lateral,
                source_ground_height=station["ground"], source_ground_reference="Authored coordinate datum; not an inferred floor",
                normalized_ground_height=station["ground"] + height_offset, height_offset=height_offset,
                ground_datum_applicable=not station.get("platform_only", False),
                height_transform="translation_only", floor_references=floor_refs, psd=psd,
                support_anchors=select_supports(support_components),
                support_anchor_candidates_total=len(support_components), support_anchor_limit=SUPPORT_LIMIT,
                lod_roots=["LOD0", "LOD1"], lod_pairs=pairs, animated_meshes=["PSD_Front", "PSD_Rear"],
                source_evaluated_triangles_included=source_triangles, budget=budget,
                material_names=sorted(materials.items), included_source_objects=included,
                excluded_source_objects=excluded, far_omitted_source_objects=far_omitted, warnings=warnings)


def scene_psd_snapshot(scene_text):
    """Read current serialized bindings; prefab default activity needs Unity QA.

    Counts of ordinary legacy renderers are intentionally separate from prefab
    internals. Record all PSD controllers, used/unused state, exact references,
    imported instance activity overrides and source GUIDs instead of guessing
    imported renderer defaults from YAML.
    """
    docs = {int(m[2]): (int(m[1]), m[3]) for m in re.finditer(
        r"^--- !u!(\d+) &(\d+)(?: stripped)?\n(.*?)(?=^--- !u!|\Z)", scene_text, re.M | re.S)}
    def refs(body, field):
        match = re.search(r"^  " + field + r":\n((?:  - \{fileID: -?\d+\}\n)*)", body, re.M)
        return [int(value) for value in re.findall(r"fileID: (-?\d+)", match[1])] if match else []
    bindings = []
    for kind, body in docs.values():
        if kind == 114 and "Assembly-CSharp::LineFour.Oido.Line4Drive" in body:
            bindings = refs(body, "screenDoors")
            break
    controllers = []
    for fid, (kind, body) in docs.items():
        if kind != 114 or "Assembly-CSharp::LineFour.Oido.PlatformScreenDoors" not in body:
            continue
        front, rear = refs(body, "frontLeaves"), refs(body, "rearLeaves")
        controllers.append(dict(component_id=fid, bound_station_indices=[i for i, value in enumerate(bindings) if value == fid],
                                front_leaves=front, rear_leaves=rear, front_count=len(front), rear_count=len(rear),
                                component_enabled=bool(re.search(r"^  m_Enabled: 1$", body, re.M))))
    model_guids = {}
    for pattern in ("Assets/Blender/**/*.fbx.meta", "Assets/Blender/*.fbx.meta"):
        for path in ROOT.glob(pattern):
            match = re.search(r"^guid: (\w+)", path.read_text(encoding="utf8"), re.M)
            if match:
                model_guids[match[1]] = str(path.relative_to(ROOT)).removesuffix(".meta").replace("\\", "/")
    instances = []
    for fid, (kind, body) in docs.items():
        if kind != 1001:
            continue
        match = re.search(r"m_SourcePrefab: \{fileID: -?\d+, guid: (\w+)", body)
        if not match or match[1] not in model_guids:
            continue
        overrides = []
        for item in re.finditer(r"- target: \{fileID: (-?\d+),[^\n]*\n      propertyPath: (.*?)\n      value: (.*?)\n", body):
            if item[2] in ("m_IsActive", "m_Enabled"):
                overrides.append(dict(source_file_id=int(item[1]), property=item[2], value=item[3]))
        instances.append(dict(instance_id=fid, asset=model_guids[match[1]], activity_overrides=overrides))
    legacy = []
    for fid, (kind, body) in docs.items():
        if kind != 1:
            continue
        name = re.search(r"^  m_Name: (.*)$", body, re.M)
        if not name or not re.fullmatch(r"Platform_45[0-6]|Platform_44[89]", name[1]):
            continue
        renderers = [dict(id=rid, enabled=bool(re.search(r"^  m_Enabled: 1$", rb, re.M)))
                     for rid, (rk, rb) in docs.items() if rk == 23 and "m_GameObject: {fileID: " + str(fid) + "}" in rb]
        legacy.append(dict(object_id=fid, name=name[1], active=bool(re.search(r"^  m_IsActive: 1$", body, re.M)), renderers=renderers))
    return dict(screen_doors_array=bindings, controllers=controllers, imported_instances=instances,
                legacy_platform_objects=legacy,
                limitation="Prefab default active state and renderer duplication require in-editor inspection; YAML only records explicit overrides")


def main():
    if "--disable-autoexec" not in sys.argv:
        raise RuntimeError("Run Blender with --background --disable-autoexec")
    args = arguments()
    scene_text = SCENE.read_text(encoding="utf8")
    doors = scene_doors(scene_text)
    scene_snapshot = scene_psd_snapshot(scene_text)
    OUTPUT.mkdir(parents=True, exist_ok=True)
    previous = {}
    if REPORT.exists():
        previous = {row["station"]: row for row in json.loads(REPORT.read_text(encoding="utf8")).get("stations", [])}
    results = []
    for definition in STATIONS:
        station = dict(definition)
        name = station["station"]
        if args.stations and name not in args.stations:
            results.append(previous.get(name, dict(station=name, station_index=station["index"], status="not_selected")))
            continue
        if name in args.enable:
            station["enabled"] = True
        if args.ansan_platform_only and name == "Ansan":
            station.update(enabled=True, platform_only=True)
        if name in args.disable:
            station["enabled"] = False
        if not station["enabled"]:
            result = dict(station=name, station_index=station["index"], status="disabled", source=station["source"],
                          reason=station.get("disabled_reason", "Disabled by configuration"))
        elif station.get("reuse_existing"):
            supports, candidate_count = existing_compact_supports(station)
            result = dict(station=name, station_index=station["index"], status="reuse_existing", source=station["source"],
                          output=station["source"], source_sha256=file_hash(ROOT / station["source"]),
                          existing_psd=station["existing_psd"], normalized_platform_top=PLATFORM_TOP,
                          source_platform_top=PLATFORM_TOP, height_offset=0.0,
                          source_ground_height=-.145, normalized_ground_height=-.145,
                          source_ground_reference="Existing Compact ground after its already-applied normalization",
                          support_anchors=supports, support_anchor_candidates_total=candidate_count,
                          support_anchor_limit=SUPPORT_LIMIT,
                          support_coordinate_mapping="Existing Compact current scene: game=(-authorX,authorZ,-authorY)",
                          note="Preserve current Compact geometry, its existing transform and existing PSD controller; no new floor labels")
        else:
            result = export_station(station, args, doors)
        results.append(result)
        report = dict(schema_version=1, scene="Assets/Scene/Oido_Run.unity", stations=results,
                      coordinate_frame=dict(author_up="Z", export_track_forward=[0, -1, 0], game_platform_top=PLATFORM_TOP,
                                            normalization="Use GameOrigin/TrackForward/TrackUp/TrackLeft markers; do not copy old root rotation"),
                      current_scene_psd=scene_snapshot,
                      selection_rules=dict(always_exclude=list(ALWAYS_EXCLUDE), optional_terrain_pattern=TERRAIN_PATTERN.pattern,
                                           ground_structures_preserved=GROUND_STRUCTURE_PATTERN.pattern,
                                           keep_source_ground=args.keep_source_ground,
                                           far_omit_patterns=[pattern.pattern for pattern in FAR_OMIT_PATTERNS],
                                           decimation="0.25-degree planar dissolve preserving boundaries/material/UV/seam/sharp; vegetation-only collapse"))
        temporary = REPORT.with_suffix(".json.tmp")
        temporary.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf8")
        temporary.replace(REPORT)
        print("STATION_ARCHITECTURE", json.dumps({key: result[key] for key in ("station", "status", "output", "budget") if key in result}, ensure_ascii=False), flush=True)
    print("STATION_ARCHITECTURE_REPORT", str(REPORT), flush=True)


if __name__ == "__main__":
    main()
