"""Run with Blender --background --disable-autoexec --python <this file>.

Export game copies; source station files are never saved. After import, use
Unity's Tools/Line 4/Apply Choji Gojan Jungang stations menu.
"""
import bpy, json, math, bisect, re
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[4]
scene=(root/"Assets/Scene/Oido_Run.unity").read_text(encoding="utf-8")
door_block=re.search(r"^  passengerDoors:\n((?:  - [-\d.]+\n)+)",scene,re.MULTILINE)
if not door_block:raise ValueError("Train door coordinates missing from Oido_Run scene")
doors=[float(value) for value in re.findall(r"^  - ([-\d.]+)$",door_block[1],re.MULTILINE)]
if len(doors)!=40:raise ValueError("Expected 40 passenger doors per side")
sources=[("Choji","Assets/Blender/Line4_Choji_v1.blend"),("Gojan","Assets/Blender/Line4_Gojan_v1.fbx"),("Jungang","Assets/Blender/Line4_Jungang_v1.fbx")]
report=[]
def along(value,knots,targets):
    index=max(0,min(len(knots)-2,bisect.bisect_right(knots,value)-1))
    t=(value-knots[index])/(knots[index+1]-knots[index])
    return targets[index]+(targets[index+1]-targets[index])*t

for station,source in sources:
    if source.endswith(".blend"):bpy.ops.wm.open_mainfile(filepath=str(root/source),load_ui=False)
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(root/source))
    source_objects=[o for o in bpy.context.scene.objects if o.type in {"MESH","FONT","CURVE","SURFACE"} and not o.hide_render]
    leaves=[o for o in source_objects if re.match(r"PSD_T\d+_D\d+_Leaf_[AB]$",o.name)]
    centers=[]
    for number in range(1,41):
        pair=[o for o in leaves if f"_D{number:02}_" in o.name and "_T01_" in o.name]
        if len(pair)!=2:raise ValueError((station,"door pair",number))
        centers.append(sum(o.matrix_world.translation.y for o in pair)/2)
    if any(b<=a for a,b in zip(centers,centers[1:])):raise ValueError("Door ordering")
    # Keep both leaves and the doorway frame symmetric. Car-to-car gaps absorb
    # spacing differences instead of applying two different scales to one door.
    door_scale=abs(doors[1]-doors[0])/(centers[1]-centers[0])
    knots=[center+offset for center in centers for offset in (-1.5,1.5)]
    targets=[door-offset*door_scale for door in doors for offset in (-1.5,1.5)]
    if any(b<=a for a,b in zip(knots,knots[1:])):raise ValueError("Door frames overlap")
    platform=[o for o in source_objects if o.name.startswith("Platforms") and "_tile" in o.name]
    platform_vertices=[o.matrix_world@v.co for o in platform for v in o.data.vertices]
    top=max(p.z for p in platform_vertices)
    edge=min(abs(p.x) for p in platform_vertices if abs(p.x)>1)
    lateral=4.29-edge
    graph=bpy.context.evaluated_depsgraph_get()
    groups={}
    def point(raw):
        x=raw.x+lateral*max(-1,min(1,raw.x/.5))+2.65
        height=raw.z-top+1.265
        z=along(raw.y,knots,targets)
        return (x,-z,height)
    for obj_index,obj in enumerate(source_objects):
        if obj.name.startswith(("Rails","Catenary","Background","Distant","Local","Stopping")):continue
        evaluated=obj.evaluated_get(graph)
        mesh=evaluated.to_mesh()
        coords=[point(obj.matrix_world@v.co) for v in mesh.vertices]
        active_leaf=bool(re.match(r"PSD_T\d+_D\d+_Leaf_[AB]$",obj.name)) and obj.matrix_world.translation.x<0
        fixed_name=("PSD_Front" if obj.name.endswith("_A") else "PSD_Rear") if active_leaf else None
        uv=mesh.uv_layers.active.data if mesh.uv_layers.active else None
        for poly in mesh.polygons:
            mean=sum(-coords[v][1] for v in poly.vertices)/len(poly.vertices)
            key=fixed_name or "Static_%+04d"%(math.floor(mean/40)*40)
            group=groups.setdefault(key,dict(vertices=[],faces=[],uv=[],material_indices=[],materials=[],cache={},smooth=[]))
            indices=[]
            for v in poly.vertices:
                original=(obj_index,v)
                if original not in group["cache"]:
                    group["cache"][original]=len(group["vertices"])
                    group["vertices"].append(coords[v])
                indices.append(group["cache"][original])
            group["faces"].append(indices)
            group["uv"].extend([tuple(uv[i].uv) if uv else (0,0) for i in poly.loop_indices])
            material=mesh.materials[poly.material_index] if len(mesh.materials) else None
            if material not in group["materials"]:group["materials"].append(material)
            group["material_indices"].append(group["materials"].index(material))
            group["smooth"].append(poly.use_smooth)
        evaluated.to_mesh_clear()
    bpy.ops.object.select_all(action="DESELECT")
    exports=[]
    for name,group in sorted(groups.items()):
        mesh=bpy.data.meshes.new(station+"_"+name)
        mesh.from_pydata(group["vertices"],[],group["faces"])
        for m in group["materials"]:
            if m:mesh.materials.append(m)
        layer=mesh.uv_layers.new(name="UVMap")
        for i,value in enumerate(group["uv"]):layer.data[i].uv=value
        for i,poly in enumerate(mesh.polygons):
            poly.material_index=group["material_indices"][i]
            poly.use_smooth=group["smooth"][i]
        mesh.update()
        obj=bpy.data.objects.new(name,mesh)
        bpy.context.collection.objects.link(obj)
        obj.select_set(True)
        exports.append(obj)
    for name,position in [("GameOrigin",(0,0,0)),("TrackForward",(0,-1,0)),("TrackUp",(0,0,1)),("TrackLeft",(-1,0,0))]:
        obj=bpy.data.objects.new(name,None)
        bpy.context.collection.objects.link(obj)
        obj.location=position
        obj.select_set(True)
        exports.append(obj)
    bpy.context.view_layer.objects.active=exports[0]
    bpy.context.scene.unit_settings.system="METRIC"
    bpy.context.scene.unit_settings.scale_length=1
    destination=root/f"Assets/Blender/AnsanLineStations/Line4_{station}_Game.fbx"
    bpy.ops.export_scene.fbx(filepath=str(destination),use_selection=True,object_types={"MESH","EMPTY"},axis_forward="-Z",axis_up="Y",bake_space_transform=True,apply_unit_scale=True,global_scale=1,use_mesh_modifiers=True,use_triangles=True,add_leaf_bones=False,bake_anim=False,path_mode="STRIP")
    info=dict(station=station,source_objects=len(source_objects),game_meshes=len(groups),triangles=sum(sum(len(face)-2 for face in group["faces"]) for group in groups.values()),platform_top=top,platform_edge=edge,source=str(root/source),output=str(destination))
    print("EXPORTED",json.dumps(info,ensure_ascii=False),flush=True)
    report.append(info)
(root/"Library/StationModelExportReport.json").write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding="utf-8")
