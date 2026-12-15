import bpy, json, sys, re, math
from pathlib import Path
from mathutils import Vector
out=Path(sys.argv[-1])
(out/'Textures').mkdir(exist_ok=True,parents=True)
scene=bpy.context.scene
scene.frame_set(1)
def safe(name):
    return re.sub(r'[^A-Za-z0-9_.-]+','_',name)
def add_empty(name,xyz):
    o=bpy.data.objects.new(name,None)
    scene.collection.objects.link(o)
    o.location=xyz
    return o
used_images={}
def export_image(i):
    if not i or not i.packed_file:
        return ''
    if i.name not in used_images:
        name=safe(i.name)
        data=i.packed_file.data
        if data.startswith(b'\x89PNG'):
            name=Path(name).stem+'.png'
        elif data.startswith(b'\xff\xd8'):
            name=Path(name).stem+'.jpg'
        else:
            return ''
        (out/'Textures'/name).write_bytes(data)
        used_images[i.name]=name
    return used_images[i.name]
def texture(socket,seen=None):
    seen=set() if seen is None else seen
    for link in socket.links:
        n=link.from_node
        if n in seen: continue
        seen.add(n)
        if n.type=='TEX_IMAGE' and n.image:
            return export_image(n.image)
        for inp in n.inputs:
            result=texture(inp,seen)
            if result:return result
    return ''
def rgba(socket,fallback):
    try:return list(socket.default_value)
    except TypeError: return list(fallback)
materials=[]
for m in bpy.data.materials:
    n=next((v for v in m.node_tree.nodes if v.type=='BSDF_PRINCIPLED'),None) if m.node_tree else None
    base=rgba(n.inputs['Base Color'],m.diffuse_color) if n else list(m.diffuse_color)
    emission=rgba(n.inputs['Emission Color'],(0,0,0,1)) if n else (0,0,0,1)
    strength=n.inputs['Emission Strength'].default_value if n else 0
    name=safe(m.name)
    materials.append(dict(name=name,color=base,texture=texture(n.inputs['Base Color']) if n else '',emission=emission,intensity=strength,metallic=n.inputs['Metallic'].default_value if n else 0,roughness=n.inputs['Roughness'].default_value if n else .8,glass='glass' in name.lower()))
    m.name=name
for i in bpy.data.images:
    export_image(i)
collision={o for o in bpy.data.collections['Collision'].all_objects if o.type=='MESH'}
objects=list(scene.objects)
interact=[]
door_visuals=[o for o in objects if o.type=='MESH' and o.name.startswith('DOOR_')]
window_visuals=[o for o in objects if o.type=='MESH' and o.name.startswith('WIN_')]
for o in objects:
    if o.type=='EMPTY' and o.name.startswith('Interact_Anchor') and o.parent:
        parent=o.parent
        label=parent.name
        o.name='BP_TARGET__'+o.name.rsplit('.',1)[-1] if '.' in o.name else 'BP_TARGET__000'
        interact.append(dict(marker=o.name,visual=parent.name,label=label,kind='inspect'))
for o in door_visuals+window_visuals:
    door=o in door_visuals
    o.name=safe(o.name)
    bb=[o.matrix_world@Vector(v) for v in o.bound_box]
    p=o.matrix_world.translation.copy()
    p.z=min(v.z for v in bb)+(max(v.z for v in bb)-min(v.z for v in bb))*.52
    q=sum(bb,Vector())/len(bb)
    p.x=q.x
    p.y=q.y
    marker=add_empty('BP_TARGET__'+o.name,p)
    interact.append(dict(marker=marker.name,visual=o.name,label=o.name,kind='door' if door else 'window'))
for i,o in enumerate(sorted(collision,key=lambda v:v.name)):
    o.name='BP_COLLIDER__'+safe(o.name)
spawn=add_empty('BP_START',(4.8,2.65,.15))
aim=add_empty('BP_LOOK',(4.8,5.2,.15))
selected=[]
bpy.ops.object.select_all(action='DESELECT')
for o in scene.objects:
    if o.type in {'MESH','EMPTY','LIGHT'} and (not o.hide_render or o in collision or o.name.startswith('BP_')):
        o.hide_set(False)
        o.hide_viewport=False
        o.select_set(True)
        if o.select_get(): selected.append(o)
for o in selected:
    if o.type=='MESH' and any(slot.link=='OBJECT' for slot in o.material_slots):
        slots=[v.material for v in o.material_slots]
        o.data=o.data.copy()
        for i,m in enumerate(slots):
            o.material_slots[i].link='DATA'
            o.material_slots[i].material=m
bpy.ops.export_scene.fbx(filepath=str(out/'Blackpine_v05.fbx'), use_selection=True, object_types={'MESH','EMPTY','LIGHT'}, global_scale=1, apply_unit_scale=True, axis_forward='-Z', axis_up='Y', bake_anim=False, use_mesh_modifiers=True, path_mode='STRIP')
(out/'BlackpineData.json').write_text(json.dumps(dict(materials=materials,targets=interact,colliderCount=len(collision),visualCount=sum(o.type=='MESH' and o not in collision for o in selected)),indent=2))
print('BLACKPINE_EXPORT',len(selected),len(interact),len(collision),len(used_images))
