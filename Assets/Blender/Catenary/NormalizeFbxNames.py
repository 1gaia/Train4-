"""Blender CLI utility. Repair binary FBX name/class metadata in the project copy.
Geometry arrays, object IDs, transforms, materials and the Downloads source stay intact.
"""
from pathlib import Path
import bpy
from io_scene_fbx import parse_fbx, encode_bin

folder=Path(__file__).parent
path=folder/'line4_catenary_detail_100m.fbx.bytes'
tree,version=parse_fbx.parse(str(path))
methods={'C':'bool','Y':'int16','I':'int32','L':'int64','F':'float32','D':'float64','R':'bytes','S':'string',
         'f':'float32_array','d':'float64_array','l':'int64_array','i':'int32_array','b':'bool_array','c':'byte_array'}
fixed=[]
def copy(node):
    result=encode_bin.FBXElem(node.id)
    for i,(kind,value) in enumerate(zip(node.props_type,node.props)):
        if node.id in (b'Geometry',b'Model',b'Material',b'NodeAttribute') and i==len(node.props)-2 and isinstance(value,bytes) and b'\x00\x01' not in value:
            value=value.split(b'::')[-1]+b'\x00\x01'+node.id
            fixed.append(node.id.decode())
        getattr(result,'add_'+methods[chr(kind)])(value)
    result.elems=[copy(child) for child in node.elems]
    return result
result=copy(tree)
if fixed:
    temporary=folder.parents[2]/'Library/CatenaryCompatible.fbx'
    encode_bin.write(str(temporary),result,version)
    # Check every geometry array against the original before replacing the project copy.
    checked,_=parse_fbx.parse(str(temporary))
    def geometry(node):
        found=[]
        if node.id in (b'Vertices',b'PolygonVertexIndex',b'Normals',b'UV',b'UVIndex'):
            found.append((node.id,tuple(node.props[0])))
        for child in node.elems:found.extend(geometry(child))
        return found
    assert geometry(tree)==geometry(checked),'FBX geometry changed unexpectedly'
else:
    temporary=folder.parents[2]/'Library/CatenaryCompatible.fbx'
    temporary.write_bytes(path.read_bytes())
print('Normalized FBX names:',len(fixed),'Geometry verified unchanged.')
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(temporary))
bpy.context.scene.unit_settings.system='METRIC'
bpy.context.scene.unit_settings.scale_length=1
bpy.ops.export_scene.fbx(filepath=str(folder/'Line4_Catenary_100m_Unity.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_unit_scale=True,global_scale=1,use_mesh_modifiers=False,use_triangles=True,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
