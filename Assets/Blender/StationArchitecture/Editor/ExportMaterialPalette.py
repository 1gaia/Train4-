"""Read authored base colours that FBX loses on procedural material inputs.
No source is saved. The named Line4 palette is shared with FBX-only stations;
it is a model palette, not an on-site colour measurement.
"""
import bpy,json,hashlib
from pathlib import Path
root=Path(__file__).resolve().parents[4]
sources=['Line4_Ansan_v1.blend','Line4_Jeongwang_v1.blend','Line4_SingilOncheon_v1.blend','Line4_Choji_v1.blend','OidoStation_Line4_v2.blend']
entries={};conflicts=[]
for name in sources:
    source=root/'Assets/Blender'/name;before=hashlib.sha256(source.read_bytes()).hexdigest()
    bpy.ops.wm.open_mainfile(filepath=str(source),load_ui=False,use_scripts=False)
    for material in bpy.data.materials:
        if not material.name.startswith(('Line4_','Oido_')):continue
        color=list(material.diffuse_color)
        row=dict(name=material.name,rgba=color,source=str(source.relative_to(root)).replace('\\','/'))
        if material.name in entries:
            if max(abs(a-b) for a,b in zip(entries[material.name]['rgba'],color))>.001:
                conflicts.append(dict(name=material.name,selected=entries[material.name],alternative=row))
        else:entries[material.name]=row
    assert hashlib.sha256(source.read_bytes()).hexdigest()==before
destination=root/'Assets/Blender/StationArchitecture/StationMaterialPalette.json'
destination.write_text(json.dumps(dict(entries=list(entries.values()),conflicts=conflicts,note='Authored base colours, before FBX loses procedural inputs. Shared named palette for FBX-only models; not measured real colours.'),indent=2),encoding='utf8')
print('STATION_PALETTE',len(entries),'materials;',len(conflicts),'source differences')
