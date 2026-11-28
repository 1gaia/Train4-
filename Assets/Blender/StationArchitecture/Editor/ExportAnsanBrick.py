"""Preserve Ansan's supplied brick facade, restoring its compressed hall.
The 7.075m source upper floor is matched to the game's 7.2m crossing floor.
Upper-story headroom is adapted to the crossing's 3.3m envelope. These are
game clearances, not surveyed dimensions. The original .blend is never saved.
"""
from pathlib import Path
import bpy,importlib.util,json,hashlib
base=Path(__file__).resolve().parents[4]
spec=importlib.util.spec_from_file_location('station_export',Path(__file__).with_name('ExportStations.py'))
export=importlib.util.module_from_spec(spec);spec.loader.exec_module(export)
station=next(s for s in export.STATIONS if s['station']=='Ansan')
source=base/station['source'];before=hashlib.sha256(source.read_bytes()).hexdigest()
objects=export.source_geometry(station)
doors=export.scene_doors((base/'Assets/Scene/Oido_Run.unity').read_text(encoding='utf8'))
knots,targets,_=export.door_map(objects,station,doors)
report=json.loads((base/'Assets/Blender/StationArchitecture/StationArchitectureExport.json').read_text(encoding='utf8'))
lateral=next(s for s in report['stations'] if s['station']=='Ansan')['lateral_edge_correction']
graph=bpy.context.evaluated_depsgraph_get();created=[]
bpy.ops.object.select_all(action='DESELECT')
for obj in objects:
    if not obj.name.startswith('Station_Brick_Hall'):continue
    evaluated=obj.evaluated_get(graph);mesh=evaluated.to_mesh()
    points=[]
    for vertex in mesh.vertices:
        p=obj.matrix_world@vertex.co
        x=p.x+lateral*max(-1,min(1,p.x/.5))+2.65
        z=export.along(p.y,knots,targets)
        y=p.z*(7.2/7.075) if p.z<=7.075 else 7.2+(p.z-7.075)*1.8
        points.append((x,-z,y))
    output=bpy.data.meshes.new(obj.name+' restored')
    output.from_pydata(points,[],[list(p.vertices) for p in mesh.polygons])
    for material in mesh.materials:output.materials.append(material)
    for a,b in zip(output.polygons,mesh.polygons):a.material_index=b.material_index;a.use_smooth=b.use_smooth
    output.update();part=bpy.data.objects.new(obj.name,output);bpy.context.collection.objects.link(part);part.select_set(True);created.append(part)
    evaluated.to_mesh_clear()
for name,position in [('GameOrigin',(0,0,0)),('TrackForward',(0,-1,0)),('TrackUp',(0,0,1)),('TrackLeft',(-1,0,0))]:
    obj=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(obj);obj.location=position;obj.select_set(True);created.append(obj)
bpy.context.view_layer.objects.active=created[0]
bpy.context.scene.unit_settings.system='METRIC';bpy.context.scene.unit_settings.scale_length=1
destination=base/'Assets/Blender/StationArchitecture/AnsanBrick_Architecture.fbx'
bpy.ops.export_scene.fbx(filepath=str(destination),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_unit_scale=True,global_scale=1,use_mesh_modifiers=True,use_triangles=True,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
assert hashlib.sha256(source.read_bytes()).hexdigest()==before
print('Restored Ansan brick facade:',len(created)-4,'meshes; source unchanged')
