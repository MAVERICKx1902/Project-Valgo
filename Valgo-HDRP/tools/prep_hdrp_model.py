import bpy
import sys
import os

def process_model(input_file, output_fbx):
    bpy.ops.wm.read_factory_settings(use_empty=True)

    ext = os.path.splitext(input_file)[1].lower()
    if ext in ['.glb', '.gltf']:
        bpy.ops.import_scene.gltf(filepath=input_file)
    elif ext == '.obj':
        bpy.ops.wm.obj_import(filepath=input_file)
    elif ext == '.fbx':
        bpy.ops.import_scene.fbx(filepath=input_file)
    else:
        raise ValueError(f"Unsupported format: {ext}")

    for obj in bpy.context.scene.objects:
        if obj.type == 'MESH':
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    os.makedirs(os.path.dirname(output_fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=output_fbx,
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        use_selection=False,
        global_scale=1.0
    )
    print(f"[Project BOP] Exported clean FBX: {output_fbx}")

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    process_model(args[0], args[1])
