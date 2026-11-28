"""Read the four supplied FBXs and produce calibrated copies for Oido_Run."""
import bisect
import hashlib
import importlib.util
import json
import math
import re
from pathlib import Path

import bpy
from mathutils import Vector

spec = importlib.util.spec_from_file_location('station_export', Path(__file__).with_name('ExportStations.py'))
export = importlib.util.module_from_spec(spec)
spec.loader.exec_module(export)
ROOT = export.ROOT
OUTPUT = ROOT / 'Assets/Blender/StationArchitecture/Precision'
RESOURCES = ROOT / 'Assets/Resources'
RAIL_TOP = .2275
PARALLEL = 5.3
STATIONS = (
    ('Oido', 'OidoStation_Precision_v1', 'T04', -1, 10.4, 8.4, (12.4, 20.8)),
    ('Jeongwang', 'JeongwangStation_Precision_v1_SignFix', 'T01', 1, -2.12, 4.24, ()),
    ('Singil', 'SingilOncheonStation_Precision_v1', 'T02', 1, -2, 4, (-8.6, 12.6)),
)


def load(name):
    source = ROOT / 'Assets/Blender' / (name + '.fbx')
    original = hashlib.sha256(source.read_bytes()).hexdigest()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(source), use_anim=False)
    return source, original, list(bpy.context.scene.objects)


def marker(objects, name):
    return next(o for o in objects if o.name == name).matrix_world.translation.copy()


def vertices(obj):
    return [obj.matrix_world @ v.co for v in obj.data.vertices]


def save(name, objects):
    for label, p in [('GameOrigin', (0, 0, 0)), ('TrackForward', (0, -1, 0)),
                     ('TrackUp', (0, 0, 1)), ('TrackLeft', (-1, 0, 0))]:
        obj = export.named_object(label)
        obj.location = p
        objects.append(obj)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.context.scene.unit_settings.scale_length = 1
    bpy.ops.export_scene.fbx(filepath=str(OUTPUT / (name + '.fbx')), use_selection=True,
        object_types={'MESH', 'EMPTY'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        apply_unit_scale=True, use_triangles=True, add_leaf_bones=False, bake_anim=False, path_mode='RELATIVE')


def write_groups(groups, prefix, materials, reverse=True):
    result = []
    for key, group in sorted(groups.items()):
        if reverse:
            loop = 0
            for face in group.faces:
                count = len(face)
                face.reverse()
                group.uv[loop:loop + count] = reversed(group.uv[loop:loop + count])
                loop += count
        obj = export.output_mesh(prefix + key, group, None, materials)
        obj.data.set_sharp_from_angle(angle=math.radians(40))
        result.append(obj)
    return result


def append(groups, key, idx, obj, coords, materials, predicate=lambda p: True):
    for poly in obj.data.polygons:
        points = [coords[v] for v in poly.vertices]
        if not predicate(points):
            continue
        name = key if key else f'{math.floor(-sum(p[1] for p in points) / len(points) / 40):+04d}'
        groups.setdefault(name, export.MeshGroup()).add(idx, obj.data, poly, coords, materials)


def station_copy(station, doors):
    name, filename, track, direction, center, gap, extra_tracks = station
    source, checksum, objects = load(filename)
    stop = marker(objects, f'Line4_{track}_10Car_Front_Stop')
    assert abs(stop.x - center) < .01 and abs(stop.y - 100 * direction) < .01
    boarding = 1 if name == 'Oido' else -1
    objects = [obj for obj in objects if obj.type == 'MESH']
    leaf_names = re.compile(rf'^PSD_{track}_D(\d+)_Leaf_([AB])$')
    pairs = {}
    for obj in objects:
        m = leaf_names.fullmatch(obj.name)
        if not m:
            continue
        v = vertices(obj)
        y = (min(p.y for p in v) + max(p.y for p in v)) / 2
        pairs.setdefault(int(m[1]), []).append((obj.name, direction * (y - stop.y)))
    assert len(pairs) == 40 and all(len(p) == 2 for p in pairs.values())
    ordered = sorted(pairs.values(), key=lambda pair: -sum(p[1] for p in pair))
    front = {max(pair, key=lambda item: item[1])[0] for pair in ordered}
    rear = {min(pair, key=lambda item: item[1])[0] for pair in ordered}
    # Align every opening with the corresponding door on the existing train.
    centers = [sum(p[1] for p in pair) / 2 for pair in reversed(ordered)]
    targets = list(reversed(doors))
    knots = [c + d for c in centers for d in (-1.48, 1.48)]
    aligned = [c + d for c in targets for d in (-1.48, 1.48)]
    raw_edge = {'Oido': 1.675, 'Jeongwang': 1.825, 'Singil': 1.7}[name]
    def lateral(x):
        # Maintain clearance at the active platform lip and space both main lines
        # to the simulator's established pair separation.
        shift = boarding * (1.64 - raw_edge)
        if boarding * x >= 0 and abs(x) < raw_edge:
            x += shift * abs(x) / raw_edge
        elif boarding * x >= 0 and x < (gap * .5 if name == 'Oido' else 0):
            x += shift
        u = max(0, min(1, (x - raw_edge) / max(.12, gap - 2 * raw_edge)))
        return x + u * (PARALLEL - gap)

    groups, far, moving, rails = {}, {}, {}, {}
    materials = export.Materials()
    height = 1.265 - (stop.z + 1.13)
    no_atlas = []
    for index, obj in enumerate(objects):
        n = obj.name
        if 'Wayfinding_Atlas' in n and not any(
            node.type == 'TEX_IMAGE' and node.image and node.image.size[0] > 0
            for m in obj.data.materials if m and m.node_tree for node in m.node_tree.nodes):
            no_atlas.append(n)
            continue
        if n.startswith(('Environment_', 'Env_Ground', 'Env_Continuous_Terrain', 'Env_Building', 'Env_Road', 'Env_Tree',
                         'Catenary', 'RailClip', 'Track_RailSeats', 'Stopping', 'Local_', 'Distant_')):
            continue
        raw = vertices(obj)
        if n.startswith('Rails_'):
            if not extra_tracks:
                continue
            def is_extra(points):
                x = sum(p[0] for p in points) / len(points)
                return any(abs(x - lateral(side)) < 1.85 for side in extra_tracks)
            coords = [(lateral(direction * (p.x - center)),
                       -export.along(direction * (p.y - stop.y), knots, aligned),
                       p.z - stop.z + RAIL_TOP) for p in raw]
            append(rails, None, index, obj, coords, materials, is_extra)
            continue
        # Keep entrance furniture and paving close to the station. City blocks and
        # continuous streets are rendered by the corridor already in Oido_Run.
        if n.startswith('Env_') and (min(abs(p.x - center) for p in raw) > 65 or min(abs(p.y) for p in raw) > 140):
            continue
        coords = [(lateral(direction * (p.x - center)),
                   -export.along(direction * (p.y - stop.y), knots, aligned), p.z + height) for p in raw]
        if n in front or n in rear:
            append(moving, 'PSD_Front' if n in front else 'PSD_Rear', index, obj, coords, materials)
        else:
            append(groups, None, index, obj, coords, materials)
            if not n.startswith(('Platform_Services', 'Env_ForecourtLamp', 'Env_ParkedCar', 'Wayfinding_Atlas')) and export.keep_far(obj):
                append(far, None, index, obj, coords, materials)
    output = write_groups(groups, 'Near_', name) + write_groups(far, 'Far_', name)
    output += write_groups(moving, '', name) + write_groups(rails, 'Aux_', name)
    save(name + 'PrecisionGame', output)
    assert hashlib.sha256(source.read_bytes()).hexdigest() == checksum
    return dict(name=name, source=filename, track=track, ground=round(height, 4),
                dropped_atlases=len(no_atlas), door_count=len(pairs), near_triangles=sum(g.triangles for g in groups.values()),
                front_span=[min(doors), max(doors)], auxiliary_tracks=len(extra_tracks))


def route_copy():
    source, checksum, objects = load('Line4_Ansan_Singil_Route_v1')
    a = marker(objects, 'SingilOncheon_Line4_T02_10Car_Front_Stop')
    a_join = marker(objects, 'Connection_SingilOncheon_T02')
    b = marker(objects, 'Ansan_Line4_T02_10Car_Front_Stop')
    b_join = marker(objects, 'Connection_Ansan_T02')
    forward = (a_join - a).to_2d().normalized()
    right = Vector((forward.y, -forward.x))
    def plan(p):
        xy = p.to_2d() - a.to_2d()
        return (xy.dot(right), xy.dot(forward))

    # Each head mesh contains four rails, each made of consecutive 8-vertex rings.
    # Average the two top-midpoints on T02 to recover the authored track axis.
    centers = []
    for obj in objects:
        if not obj.name.startswith('Route_RailHeads_'):
            continue
        v = vertices(obj)
        assert len(v) % 32 == 0
        n = len(v) // 4
        for i in range(0, n, 8):
            p = sum((v[i + j + rail * n] for rail in (0, 1) for j in (4, 5)), Vector()) / 4
            centers.append((p, plan(p)[1]))
    points = [a.copy(), a_join.copy()]
    for p, _ in sorted(centers, key=lambda pair: pair[1]):
        if (p - points[-1]).length > .02 and (p - b_join).length > .02:
            points.append(p)
    points.extend([b_join, b])
    assert all(plan(q)[1] > plan(p)[1] for p, q in zip(points, points[1:]))
    stage = [plan(p)[1] for p in points]

    def strip_point(p):
        x, z = plan(p)
        i = max(0, min(len(points) - 2, bisect.bisect_right(stage, z) - 1))
        f = (z - stage[i]) / (stage[i + 1] - stage[i])
        axis = points[i].lerp(points[i + 1], f)
        direction = (points[i + 1] - points[i]).to_2d().normalized()
        across = (p.to_2d() - axis.to_2d()).dot(Vector((direction.y, -direction.x)))
        # Widen only the opposite line; rail gauge and main track stay intact.
        if across > 2:
            x += (PARALLEL - 4) * direction.dot(forward)
            z -= (PARALLEL - 4) * direction.dot(right)
        return x, -z, p.z - a.z + RAIL_TOP

    groups = {}
    materials = export.Materials()
    for i, obj in enumerate(objects):
        if not obj.name.startswith(('Route_RailHeads_', 'Route_RailWeb_', 'Route_Sleepers_', 'Route_Ballast_', 'Route_RailPads_')):
            continue
        chunk = int(re.search(r'_(\d+)_', obj.name)[1])
        append(groups, f'{chunk:03d}', i, obj, [strip_point(p) for p in vertices(obj)], materials)
    save('SingilAnsanTrackGame', write_groups(groups, 'RailStrip_', 'SingilAnsan'))
    assert hashlib.sha256(source.read_bytes()).hexdigest() == checksum
    return points, plan


def route_data(points, plan):
    path = RESOURCES / 'Line4MappedTrack.csv'
    rows = [line.split(',') for line in path.read_text(encoding='utf-8-sig').splitlines() if line and not line.startswith('#')]
    old = {i: [(float(x), float(z)) for j, x, z in rows if int(j) == i] for i in range(1, 50)}
    anchor, previous = old[1][-1], old[1][-2]
    yaw = math.atan2(anchor[0] - previous[0], anchor[1] - previous[1])
    def rotate(p, angle):
        x, z = p
        return x * math.cos(angle) + z * math.sin(angle), z * math.cos(angle) - x * math.sin(angle)
    authored = []
    for p in points:
        x, z = rotate(plan(p), yaw)
        authored.append((anchor[0] + x, anchor[1] + z))
    old_end = old[2][-1]
    old_yaw = math.atan2(old[3][1][0] - old_end[0], old[3][1][1] - old_end[1])
    end_yaw = math.atan2(authored[-1][0] - authored[-2][0], authored[-1][1] - authored[-2][1])
    downstream_angle = end_yaw - old_yaw
    old[2] = authored
    for i in range(3, 50):
        offsets = [rotate((x - old_end[0], z - old_end[1]), downstream_angle) for x, z in old[i]]
        old[i] = [(authored[-1][0] + x, authored[-1][1] + z) for x, z in offsets]
    csv = '# Section 2 from supplied Line4_Ansan_Singil_Route_v1.fbx rail heads; downstream rebased at Ansan.\n'
    csv += ''.join(f'{i},{x:.6f},{z:.6f}\n' for i, coords in old.items() for x, z in coords)
    (RESOURCES / 'Line4PrecisionTrack.csv').write_text(csv, encoding='utf-8')
    grades = [dict(distance=0, height=0)]
    distance = 0
    for p, q in zip(points, points[1:]):
        distance += (q - p).to_2d().length
        grades.append(dict(distance=distance, height=q.z - points[0].z))
    return grades


OUTPUT.mkdir(parents=True, exist_ok=True)
doors = export.scene_doors(export.SCENE.read_text(encoding='utf-8'))
stations = [station_copy(station, doors) for station in STATIONS]
points, plan = route_copy()
grades = route_data(points, plan)
(RESOURCES / 'Line4PrecisionRoute.json').write_text(json.dumps(dict(stations=stations, grades=grades), indent=2), encoding='utf-8')
print('PRECISION READY', stations, 'route length', grades[-1]['distance'], 'rail points', len(grades), flush=True)
