import math
import os
import bpy
import bmesh
from mathutils import Matrix, Euler, Vector

BASE_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
CUSTOM_DIR = os.path.join(BASE_DIR, "Assets", "Models", "Custom")


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
    return mat


def apply_box_uv(bm, uv_scale=3.0):
    uv_layer = bm.loops.layers.uv.verify()
    for face in bm.faces:
        n = face.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in face.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * uv_scale, co.y * uv_scale
            elif ax >= ay and ax >= az:
                u, v = co.y * uv_scale, co.z * uv_scale
            else:
                u, v = co.x * uv_scale, co.z * uv_scale
            loop[uv_layer].uv = (u, v)


class MeshBuilder:
    def __init__(self, name):
        self.name = name
        self.parts = []

    def _add_bm(self, bm, mat_name, loc=(0, 0, 0), rot_deg=(0, 0, 0), bevel=0.0, bevel_segs=2):
        if bevel > 0.0 and len(bm.edges) > 0:
            bmesh.ops.bevel(
                bm,
                geom=list(bm.edges),
                offset=bevel,
                segments=bevel_segs,
                profile=0.5,
                affect='EDGES',
                clamp_overlap=True,
            )
        rot_mat = Euler([math.radians(a) for a in rot_deg], 'XYZ').to_matrix().to_4x4()
        xf = Matrix.Translation(Vector(loc)) @ rot_mat
        bmesh.ops.transform(bm, matrix=xf, verts=bm.verts)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self.parts.append((bm, mat_name))

    def box(self, size, loc=(0, 0, 0), rot=(0, 0, 0), mat="Mat_DarkGunMetal", bevel=0.002, segs=2, taper_top=1.0, taper_front=1.0):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        sx, sy, sz = size
        for v in bm.verts:
            fx = taper_top if v.co.z > 0 else 1.0
            fz = taper_front if v.co.y > 0 else 1.0
            v.co.x *= sx * fx
            v.co.y *= sy
            v.co.z *= sz * fz
        self._add_bm(bm, mat, loc, rot, bevel=bevel, bevel_segs=segs)

    def cyl(self, radius, length, loc=(0, 0, 0), rot=(0, 0, 0), mat="Mat_DarkGunMetal", segs=20, axis='Y', r_end=None, bevel=0.001):
        bm = bmesh.new()
        r2 = radius if r_end is None else r_end
        bmesh.ops.create_cone(
            bm,
            cap_ends=True,
            cap_tris=False,
            segments=segs,
            radius1=radius,
            radius2=r2,
            depth=length,
        )
        if axis == 'Y':
            bmesh.ops.rotate(bm, verts=bm.verts, matrix=Euler((math.radians(-90), 0, 0), 'XYZ').to_matrix())
        elif axis == 'X':
            bmesh.ops.rotate(bm, verts=bm.verts, matrix=Euler((0, math.radians(90), 0), 'XYZ').to_matrix())
        self._add_bm(bm, mat, loc, rot, bevel=bevel, bevel_segs=1)

    def torus_ring(self, major_r, minor_r, loc=(0, 0, 0), rot=(0, 0, 0), mat="Mat_PolymerStippled", maj_segs=24, min_segs=10):
        bm = bmesh.new()
        rings = []
        for i in range(maj_segs):
            a = 2.0 * math.pi * i / maj_segs
            ca, sa = math.cos(a), math.sin(a)
            ring = []
            for j in range(min_segs):
                b = 2.0 * math.pi * j / min_segs
                cb, sb = math.cos(b), math.sin(b)
                r = major_r + minor_r * cb
                v = bm.verts.new((minor_r * sb, r * ca, r * sa))
                ring.append(v)
            rings.append(ring)
        for i in range(maj_segs):
            ni = (i + 1) % maj_segs
            for j in range(min_segs):
                nj = (j + 1) % min_segs
                bm.faces.new((rings[i][j], rings[ni][j], rings[ni][nj], rings[i][nj]))
        self._add_bm(bm, mat, loc, rot, bevel=0.0)

    def curved_mag(self, width, depth, segs, seg_len, curve_deg, loc, base_pitch, mat):
        pos = Vector(loc)
        pitch = base_pitch
        for i in range(segs):
            rad = math.radians(pitch)
            self.box((width, depth, seg_len * 1.08), loc=(pos.x, pos.y, pos.z), rot=(pitch, 0, 0), mat=mat, bevel=0.0015, segs=1)
            step = Vector((0, math.sin(rad) * seg_len, -math.cos(rad) * seg_len))
            pos += step
            pitch += curve_deg
        # Mag floorplate
        self.box((width * 1.15, depth * 1.18, 0.012), loc=(pos.x, pos.y, pos.z), rot=(pitch, 0, 0), mat="Mat_DarkGunMetal", bevel=0.0015, segs=1)

    def picatinny_rail(self, width, length, z_top, y_start, teeth, mat="Mat_DarkGunMetal"):
        self.box((width * 0.85, length, 0.006), loc=(0, y_start + length * 0.5, z_top), mat=mat, bevel=0.0008, segs=1)
        step = length / max(1, teeth)
        for i in range(teeth):
            y = y_start + (i + 0.5) * step
            self.box((width, step * 0.55, 0.005), loc=(0, y, z_top + 0.0045), mat=mat, bevel=0.0006, segs=1)

    def build_object(self, parent=None, uv_scale=3.2):
        merged = bmesh.new()
        mat_names = []
        mat_map = {}

        for part_bm, mat_name in self.parts:
            if mat_name not in mat_map:
                mat_map[mat_name] = len(mat_names)
                mat_names.append(mat_name)
            m_idx = mat_map[mat_name]

            vert_map = {}
            for v in part_bm.verts:
                vert_map[v] = merged.verts.new(v.co)
            for f in part_bm.faces:
                try:
                    nf = merged.faces.new([vert_map[v] for v in f.verts])
                    nf.material_index = m_idx
                    nf.smooth = True
                except ValueError:
                    pass
            part_bm.free()

        bmesh.ops.recalc_face_normals(merged, faces=merged.faces)
        apply_box_uv(merged, uv_scale=uv_scale)

        me = bpy.data.meshes.new(self.name + "_Mesh")
        merged.to_mesh(me)
        merged.free()

        for mn in mat_names:
            me.materials.append(get_mat(mn))

        obj = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(obj)
        if parent is not None:
            obj.parent = parent

        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.shade_smooth()
        mod = obj.modifiers.new("WeightedNormal", 'WEIGHTED_NORMAL')
        mod.keep_sharp = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        return obj


def export_fbx(out_path):
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=False,
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        global_scale=1.0,
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
    )
    print(f"[Blender HQ] Exported {out_path}")


# ==============================================================================
# 1. WEAPONS (Blender +Y = Unity +Z Forward, +Z = Unity +Y Up, Units = Meters)
# ==============================================================================

def build_ak47(out_path):
    reset_scene()
    b = MeshBuilder("AK47_HQ")
    # Receiver + stamped ribs + ribbed dust cover
    b.box((0.036, 0.25, 0.056), loc=(0, 0.02, 0.018), mat="Mat_BluedSteel", bevel=0.003)
    b.box((0.034, 0.23, 0.028), loc=(0, 0.025, 0.052), mat="Mat_BluedSteel", bevel=0.008, taper_top=0.72)
    for i in range(5):
        b.box((0.036, 0.012, 0.020), loc=(0, -0.04 + i * 0.032, 0.056), mat="Mat_BluedSteel", bevel=0.002, segs=1)
    # Charging handle
    b.box((0.026, 0.018, 0.012), loc=(0.025, 0.07, 0.038), mat="Mat_StainlessSteel", bevel=0.002, segs=1)
    # Wooden handguard + upper gas tube guard
    b.box((0.042, 0.17, 0.044), loc=(0, 0.23, 0.016), mat="Mat_LaminateWood", bevel=0.007, taper_top=0.88)
    b.cyl(0.015, 0.15, loc=(0, 0.225, 0.048), mat="Mat_LaminateWood", segs=16)
    # Gas block, barrel, front sight post, slanted compensator
    b.cyl(0.010, 0.36, loc=(0, 0.33, 0.026), mat="Mat_DarkGunMetal", segs=18)
    b.cyl(0.008, 0.12, loc=(0, 0.29, 0.048), mat="Mat_DarkGunMetal", segs=14)
    b.box((0.022, 0.032, 0.036), loc=(0, 0.35, 0.038), mat="Mat_DarkGunMetal", bevel=0.002, segs=1)
    b.box((0.014, 0.024, 0.046), loc=(0, 0.46, 0.044), mat="Mat_DarkGunMetal", bevel=0.002, segs=1)
    b.cyl(0.012, 0.035, loc=(0, 0.515, 0.026), rot=(14, 0, 0), mat="Mat_DarkGunMetal", segs=18)
    # Rear sight block
    b.box((0.026, 0.045, 0.022), loc=(0, 0.145, 0.058), mat="Mat_DarkGunMetal", bevel=0.002, segs=1)
    # Angled laminated buttstock + rubber buttpad
    b.box((0.036, 0.23, 0.088), loc=(0, -0.21, -0.012), rot=(-10, 0, 0), mat="Mat_LaminateWood", bevel=0.008, taper_front=0.65)
    b.box((0.038, 0.018, 0.095), loc=(0, -0.325, -0.030), rot=(-10, 0, 0), mat="Mat_DarkGunMetal", bevel=0.004, segs=1)
    # Ergonomic Bakelite/polymer pistol grip + trigger guard
    b.box((0.028, 0.042, 0.105), loc=(0, -0.055, -0.052), rot=(-19, 0, 0), mat="Mat_PolymerStippled", bevel=0.006)
    b.box((0.016, 0.046, 0.006), loc=(0, 0.005, -0.025), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    b.box((0.006, 0.010, 0.020), loc=(0, -0.002, -0.010), rot=(22, 0, 0), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    # Curved 30-rd banana magazine
    b.curved_mag(0.026, 0.062, segs=5, seg_len=0.038, curve_deg=6.5, loc=(0, 0.075, -0.032), base_pitch=10, mat="Mat_BluedSteel")

    b.build_object()
    export_fbx(out_path)


def build_awp(out_path):
    reset_scene()
    b = MeshBuilder("AWP_HQ")
    # Thumbhole sniper chassis (olive drab)
    b.box((0.044, 0.42, 0.064), loc=(0, 0.08, 0.008), mat="Mat_OlivePolymer", bevel=0.006)
    b.box((0.040, 0.18, 0.046), loc=(0, 0.34, 0.012), mat="Mat_OlivePolymer", bevel=0.006, taper_top=0.82)
    # Buttstock + thumbhole + adjustable cheekpiece + rubber pad
    b.box((0.040, 0.25, 0.036), loc=(0, -0.24, 0.018), mat="Mat_OlivePolymer", bevel=0.006)
    b.box((0.038, 0.19, 0.030), loc=(0, -0.22, -0.045), rot=(-8, 0, 0), mat="Mat_OlivePolymer", bevel=0.005)
    b.box((0.042, 0.022, 0.105), loc=(0, -0.355, -0.012), mat="Mat_PolymerStippled", bevel=0.004)
    b.box((0.042, 0.12, 0.022), loc=(0, -0.23, 0.044), mat="Mat_PolymerStippled", bevel=0.005)
    # Pistol grip portion
    b.box((0.032, 0.045, 0.088), loc=(0, -0.085, -0.040), rot=(-18, 0, 0), mat="Mat_OlivePolymer", bevel=0.006)
    # Action receiver + bolt + fluted heavy barrel + twin-chamber muzzle brake
    b.cyl(0.020, 0.22, loc=(0, 0.08, 0.044), mat="Mat_DarkGunMetal", segs=20)
    b.box((0.008, 0.055, 0.010), loc=(0.026, 0.01, 0.042), rot=(0, 0, -25), mat="Mat_StainlessSteel", bevel=0.002, segs=1)
    b.cyl(0.012, 0.012, loc=(0.046, 0.005, 0.032), mat="Mat_DarkGunMetal", segs=14)
    b.cyl(0.013, 0.48, loc=(0, 0.42, 0.044), mat="Mat_DarkGunMetal", segs=22, r_end=0.011)
    b.box((0.028, 0.062, 0.028), loc=(0, 0.675, 0.044), mat="Mat_DarkGunMetal", bevel=0.003)
    # Detachable 5-rd magazine
    b.box((0.028, 0.082, 0.055), loc=(0, 0.08, -0.042), mat="Mat_DarkGunMetal", bevel=0.003)
    # Picatinny rail + dual scope rings + 50mm sniper scope + glass lenses
    b.picatinny_rail(0.022, 0.18, 0.064, -0.01, 10)
    b.cyl(0.019, 0.020, loc=(0, 0.03, 0.094), mat="Mat_DarkGunMetal", segs=20)
    b.cyl(0.019, 0.020, loc=(0, 0.13, 0.094), mat="Mat_DarkGunMetal", segs=20)
    b.cyl(0.016, 0.22, loc=(0, 0.08, 0.094), mat="Mat_DarkGunMetal", segs=24)
    b.cyl(0.025, 0.09, loc=(0, 0.20, 0.094), mat="Mat_DarkGunMetal", segs=24, r_end=0.028)
    b.cyl(0.022, 0.06, loc=(0, -0.05, 0.094), mat="Mat_DarkGunMetal", segs=24, r_end=0.020)
    b.cyl(0.024, 0.008, loc=(0, 0.242, 0.094), mat="Mat_OpticGlass", segs=24, bevel=0.0)
    b.cyl(0.018, 0.008, loc=(0, -0.078, 0.094), mat="Mat_OpticGlass", segs=24, bevel=0.0)
    # Folded bipod legs
    b.cyl(0.007, 0.18, loc=(-0.022, 0.36, -0.015), mat="Mat_DarkGunMetal", segs=12)
    b.cyl(0.007, 0.18, loc=(0.022, 0.36, -0.015), mat="Mat_DarkGunMetal", segs=12)

    b.build_object()
    export_fbx(out_path)


def build_deagle(out_path):
    reset_scene()
    b = MeshBuilder("DesertEagle_HQ")
    # Triangular-profile barrel shroud (tapered top) + angled muzzle chin
    b.box((0.032, 0.21, 0.038), loc=(0, 0.085, 0.032), mat="Mat_StainlessSteel", bevel=0.004, taper_top=0.72)
    b.box((0.030, 0.030, 0.026), loc=(0, 0.182, 0.024), rot=(-28, 0, 0), mat="Mat_StainlessSteel", bevel=0.003, segs=1)
    b.cyl(0.0068, 0.020, loc=(0, 0.186, 0.036), mat="Mat_DarkGunMetal", segs=18)
    # Ported muzzle brake vents
    for i in range(4):
        y = 0.145 + i * 0.011
        b.box((0.033, 0.0045, 0.014), loc=(0, y, 0.038), rot=(-14, 0, 0), mat="Mat_DarkGunMetal", bevel=0.0005, segs=1)
    # Top & bottom Picatinny rails
    b.picatinny_rail(0.021, 0.155, 0.053, 0.01, 10, mat="Mat_StainlessSteel")
    b.picatinny_rail(0.020, 0.105, 0.007, 0.045, 6, mat="Mat_StainlessSteel")
    # Rear slide + angled serrations + sights + hammer
    b.box((0.033, 0.078, 0.038), loc=(0, -0.054, 0.032), mat="Mat_StainlessSteel", bevel=0.004, taper_top=0.80)
    for i in range(6):
        b.box((0.035, 0.0032, 0.024), loc=(0, -0.078 + i * 0.007, 0.031), rot=(-12, 0, 0), mat="Mat_DarkGunMetal", bevel=0.0005, segs=1)
    b.box((0.004, 0.014, 0.010), loc=(0, 0.175, 0.058), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    b.box((0.018, 0.014, 0.010), loc=(0, -0.080, 0.055), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    b.cyl(0.005, 0.012, loc=(-0.017, -0.068, 0.039), axis='X', mat="Mat_DarkGunMetal", segs=12)
    # Lower frame + beaver-tail + trigger guard + curved trigger
    b.box((0.028, 0.145, 0.018), loc=(0, -0.01, 0.011), mat="Mat_StainlessSteel", bevel=0.003)
    b.box((0.022, 0.030, 0.008), loc=(0, -0.088, 0.015), rot=(-12, 0, 0), mat="Mat_StainlessSteel", bevel=0.002)
    b.box((0.015, 0.048, 0.006), loc=(0, 0.015, -0.024), mat="Mat_StainlessSteel", bevel=0.0015, segs=1)
    b.box((0.015, 0.006, 0.035), loc=(0, 0.036, -0.006), mat="Mat_StainlessSteel", bevel=0.0015, segs=1)
    b.box((0.006, 0.008, 0.020), loc=(0, 0.008, -0.007), rot=(-22, 0, 0), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    # Grip + wrap-around stippled panels + mag baseplate
    b.box((0.028, 0.046, 0.105), loc=(0, -0.046, -0.048), rot=(-14, 0, 0), mat="Mat_StainlessSteel", bevel=0.005)
    b.box((0.032, 0.038, 0.084), loc=(0, -0.046, -0.048), rot=(-14, 0, 0), mat="Mat_PolymerStippled", bevel=0.004)
    b.box((0.031, 0.048, 0.010), loc=(0, -0.058, -0.100), rot=(-14, 0, 0), mat="Mat_DarkGunMetal", bevel=0.002, segs=1)

    b.build_object()
    export_fbx(out_path)


def build_mp5(out_path):
    reset_scene()
    b = MeshBuilder("MP5SD_HQ")
    # Upper receiver + cocking tube
    b.box((0.036, 0.24, 0.048), loc=(0, 0.01, 0.020), mat="Mat_BluedSteel", bevel=0.005)
    b.cyl(0.013, 0.21, loc=(0, 0.04, 0.046), mat="Mat_BluedSteel", segs=18)
    b.box((0.020, 0.014, 0.010), loc=(-0.016, 0.125, 0.052), mat="Mat_DarkGunMetal", bevel=0.002, segs=1)
    # Ribbed integral suppressor + rubberized SD handguard
    b.cyl(0.021, 0.15, loc=(0, 0.175, 0.024), mat="Mat_PolymerStippled", segs=22)
    b.cyl(0.0185, 0.18, loc=(0, 0.29, 0.024), mat="Mat_DarkGunMetal", segs=24)
    # Navy lower trigger group + contoured grip
    b.box((0.032, 0.14, 0.026), loc=(0, -0.02, -0.012), mat="Mat_PolymerStippled", bevel=0.004)
    b.box((0.028, 0.038, 0.095), loc=(0, -0.058, -0.056), rot=(-16, 0, 0), mat="Mat_PolymerStippled", bevel=0.006)
    b.box((0.014, 0.042, 0.006), loc=(0, -0.002, -0.032), mat="Mat_PolymerStippled", bevel=0.001, segs=1)
    # Curved 30-rd MP5 magazine
    b.curved_mag(0.022, 0.032, segs=5, seg_len=0.030, curve_deg=5.0, loc=(0, 0.062, -0.028), base_pitch=10, mat="Mat_BluedSteel")
    # Collapsible stock rails + buttpad
    b.cyl(0.005, 0.17, loc=(-0.016, -0.17, 0.015), mat="Mat_DarkGunMetal", segs=12)
    b.cyl(0.005, 0.17, loc=(0.016, -0.17, 0.015), mat="Mat_DarkGunMetal", segs=12)
    b.box((0.032, 0.024, 0.088), loc=(0, -0.255, 0.002), mat="Mat_PolymerStippled", bevel=0.005)
    # HK drum sight + mini optic rail
    b.cyl(0.009, 0.016, loc=(0, -0.05, 0.056), axis='Z', mat="Mat_DarkGunMetal", segs=14)
    b.picatinny_rail(0.020, 0.09, 0.056, -0.02, 6)

    b.build_object()
    export_fbx(out_path)


def build_p90(out_path):
    reset_scene()
    b = MeshBuilder("P90_HQ")
    # Bullpup ergonomic FDE/Tan chassis (upper spine, lower grip frame, buttstock)
    b.box((0.044, 0.36, 0.052), loc=(0, 0.02, 0.020), mat="Mat_TanPolymer", bevel=0.007)
    b.box((0.042, 0.14, 0.092), loc=(0, -0.11, -0.012), mat="Mat_TanPolymer", bevel=0.008)
    b.box((0.044, 0.022, 0.105), loc=(0, -0.185, -0.014), mat="Mat_PolymerStippled", bevel=0.005)
    # Forward thumbhole grip & bridge
    b.box((0.036, 0.044, 0.085), loc=(0, 0.09, -0.036), rot=(-16, 0, 0), mat="Mat_TanPolymer", bevel=0.007)
    b.box((0.034, 0.16, 0.022), loc=(0, 0.02, -0.072), mat="Mat_TanPolymer", bevel=0.005)
    b.box((0.036, 0.046, 0.082), loc=(0, 0.165, -0.034), rot=(14, 0, 0), mat="Mat_TanPolymer", bevel=0.006)
    # Top horizontal 50-rd translucent/smoked magazine
    b.box((0.038, 0.24, 0.024), loc=(0, 0.04, 0.056), mat="Mat_PolymerStippled", bevel=0.004)
    b.box((0.032, 0.20, 0.014), loc=(0, 0.04, 0.068), mat="Mat_OpticGlass", bevel=0.002, segs=1)
    # Elevated optic bridge + reflex sight + lens
    b.box((0.028, 0.075, 0.032), loc=(0, 0.11, 0.082), mat="Mat_DarkGunMetal", bevel=0.003)
    b.box((0.024, 0.045, 0.026), loc=(0, 0.11, 0.108), mat="Mat_DarkGunMetal", bevel=0.003)
    b.cyl(0.011, 0.008, loc=(0, 0.13, 0.108), mat="Mat_OpticGlass", segs=18, bevel=0.0)
    # Recessed barrel & ported muzzle compensator
    b.cyl(0.010, 0.07, loc=(0, 0.22, 0.026), mat="Mat_DarkGunMetal", segs=18)
    b.cyl(0.013, 0.03, loc=(0, 0.255, 0.026), mat="Mat_DarkGunMetal", segs=18)

    b.build_object()
    export_fbx(out_path)


def build_spas12(out_path):
    reset_scene()
    b = MeshBuilder("SPAS12_HQ")
    # Heavy receiver
    b.box((0.044, 0.25, 0.064), loc=(0, 0.0, 0.020), mat="Mat_DarkGunMetal", bevel=0.005)
    # Perforated heat shield + barrel + underbarrel mag tube
    b.box((0.038, 0.34, 0.034), loc=(0, 0.29, 0.042), mat="Mat_BluedSteel", bevel=0.006, taper_top=0.80)
    b.cyl(0.012, 0.42, loc=(0, 0.33, 0.038), mat="Mat_DarkGunMetal", segs=20)
    b.cyl(0.011, 0.38, loc=(0, 0.31, 0.012), mat="Mat_DarkGunMetal", segs=18)
    # Ribbed pump forend
    b.box((0.046, 0.16, 0.042), loc=(0, 0.25, 0.008), mat="Mat_PolymerStippled", bevel=0.006)
    for i in range(6):
        b.box((0.048, 0.008, 0.036), loc=(0, 0.19 + i * 0.022, 0.008), mat="Mat_PolymerStippled", bevel=0.001, segs=1)
    # Contoured SPAS grip
    b.box((0.032, 0.044, 0.105), loc=(0, -0.09, -0.042), rot=(-20, 0, 0), mat="Mat_PolymerStippled", bevel=0.006)
    b.box((0.016, 0.046, 0.006), loc=(0, -0.025, -0.020), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    # Over-folder metal stock + hook
    b.box((0.038, 0.28, 0.012), loc=(0, -0.02, 0.062), mat="Mat_BluedSteel", bevel=0.002)
    b.box((0.038, 0.032, 0.028), loc=(0, 0.11, 0.068), rot=(-20, 0, 0), mat="Mat_BluedSteel", bevel=0.002)

    b.build_object()
    export_fbx(out_path)


def build_usps(out_path):
    reset_scene()
    b = MeshBuilder("USPS_HQ")
    # Match-grade chamfered slide + serrations + raised suppressor-height sights
    b.box((0.028, 0.19, 0.032), loc=(0, 0.015, 0.028), mat="Mat_BluedSteel", bevel=0.004, taper_top=0.82)
    for i in range(6):
        b.box((0.030, 0.003, 0.020), loc=(0, -0.065 + i * 0.0065, 0.028), mat="Mat_DarkGunMetal", bevel=0.0005, segs=1)
    b.box((0.004, 0.010, 0.012), loc=(0, 0.096, 0.048), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    b.box((0.016, 0.010, 0.012), loc=(0, -0.066, 0.048), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    # Polymer HK frame + rail + trigger guard + grip
    b.box((0.025, 0.175, 0.018), loc=(0, 0.01, 0.005), mat="Mat_PolymerStippled", bevel=0.003)
    b.box((0.014, 0.044, 0.005), loc=(0, 0.01, -0.022), mat="Mat_PolymerStippled", bevel=0.001, segs=1)
    b.box((0.014, 0.005, 0.028), loc=(0, 0.030, -0.008), mat="Mat_PolymerStippled", bevel=0.001, segs=1)
    b.box((0.005, 0.007, 0.018), loc=(0, 0.005, -0.006), rot=(-20, 0, 0), mat="Mat_DarkGunMetal", bevel=0.001, segs=1)
    b.box((0.027, 0.042, 0.098), loc=(0, -0.048, -0.044), rot=(-15, 0, 0), mat="Mat_PolymerStippled", bevel=0.005)
    b.box((0.028, 0.044, 0.010), loc=(0, -0.060, -0.092), rot=(-15, 0, 0), mat="Mat_DarkGunMetal", bevel=0.002, segs=1)
    # Cylindrical baffled silencer
    b.cyl(0.015, 0.165, loc=(0, 0.195, 0.025), mat="Mat_DarkGunMetal", segs=24)
    b.cyl(0.016, 0.018, loc=(0, 0.120, 0.025), mat="Mat_BluedSteel", segs=24)

    b.build_object()
    export_fbx(out_path)


def build_butterfly_knife(out_path):
    reset_scene()
    b = MeshBuilder("ButterflyKnife_HQ")
    # Two articulated balisong handles (slightly splayed in ready grip)
    b.box((0.012, 0.115, 0.016), loc=(-0.007, -0.042, -0.005), rot=(0, 0, 4), mat="Mat_PolymerStippled", bevel=0.003)
    b.box((0.012, 0.115, 0.016), loc=(0.007, -0.042, 0.006), rot=(0, 0, -4), mat="Mat_PolymerStippled", bevel=0.003)
    b.cyl(0.004, 0.028, loc=(0, 0.014, 0), axis='X', mat="Mat_StainlessSteel", segs=12)
    # Clip-point hollow-ground blade (+Y forward)
    b.box((0.005, 0.115, 0.024), loc=(0, 0.075, 0.002), mat="Mat_TitaniumBlade", bevel=0.0018, taper_front=0.25)
    b.box((0.004, 0.036, 0.014), loc=(0, 0.145, 0.004), rot=(-16, 0, 0), mat="Mat_TitaniumBlade", bevel=0.001, taper_front=0.15)
    # Latch
    b.box((0.007, 0.022, 0.009), loc=(0.006, -0.105, 0.006), rot=(0, 0, 18), mat="Mat_StainlessSteel", bevel=0.001, segs=1)

    b.build_object()
    export_fbx(out_path)


def build_karambit(out_path):
    reset_scene()
    b = MeshBuilder("Karambit_HQ")
    # Ergonomic curved handle + finger retention ring
    b.box((0.018, 0.060, 0.026), loc=(0, 0.0, 0.0), rot=(-6, 0, 0), mat="Mat_PolymerStippled", bevel=0.005)
    b.box((0.018, 0.055, 0.026), loc=(0, -0.048, -0.006), rot=(8, 0, 0), mat="Mat_PolymerStippled", bevel=0.005)
    b.torus_ring(0.016, 0.005, loc=(0, -0.088, -0.004), mat="Mat_PolymerStippled", maj_segs=24, min_segs=10)
    # Swept curved hawkbill claw blade (+Y forward curving downward)
    b.box((0.006, 0.055, 0.028), loc=(0, 0.055, -0.004), rot=(-18, 0, 0), mat="Mat_TitaniumBlade", bevel=0.002, taper_front=0.72)
    b.box((0.005, 0.050, 0.020), loc=(0, 0.098, -0.024), rot=(-38, 0, 0), mat="Mat_TitaniumBlade", bevel=0.0015, taper_front=0.45)
    b.box((0.004, 0.035, 0.012), loc=(0, 0.125, -0.052), rot=(-58, 0, 0), mat="Mat_TitaniumBlade", bevel=0.001, taper_front=0.15)

    b.build_object()
    export_fbx(out_path)


# ==============================================================================
# 2. FIRST-PERSON GLOVED TACTICAL ARMS (FPSHand_Right & FPSHand_Left)
# ==============================================================================

def build_fps_hand(out_path, is_right=True):
    reset_scene()
    s = 1.0 if is_right else -1.0
    b = MeshBuilder("FPSHand_Right" if is_right else "FPSHand_Left")

    # Forearm combat sleeve extending back (-Y)
    b.cyl(0.044, 0.28, loc=(0.022 * s, -0.20, -0.055), rot=(-14, -8 * s, 0), mat="Mat_TacticalFabric", segs=18, r_end=0.038, bevel=0.003)
    # Rolled wrist cuff + tactical watch on left wrist
    b.cyl(0.039, 0.036, loc=(0.004 * s, -0.068, -0.012), rot=(-8, 0, 0), mat="Mat_LeatherGlove", segs=18, bevel=0.003)
    if not is_right:
        b.box((0.028, 0.026, 0.012), loc=(-0.010, -0.068, 0.032), mat="Mat_DarkGunMetal", bevel=0.002)
        b.box((0.020, 0.018, 0.004), loc=(-0.010, -0.068, 0.038), mat="Mat_OpticGlass", bevel=0.0005, segs=1)

    # Gloved palm + padded carbon-fiber knuckle plate
    b.box((0.066, 0.088, 0.034), loc=(0, 0.0, 0), mat="Mat_LeatherGlove", bevel=0.010)
    b.box((0.062, 0.022, 0.012), loc=(0, 0.034, 0.016), mat="Mat_DarkGunMetal", bevel=0.004)

    # Anatomical Thumb (inner side)
    b.cyl(0.011, 0.036, loc=(-0.036 * s, 0.022, 0.010), rot=(22, 32 * s, 0), mat="Mat_LeatherGlove", segs=12, bevel=0.002)
    b.cyl(0.0095, 0.026, loc=(-0.048 * s, 0.048, 0.018), rot=(10, 18 * s, 0), mat="Mat_SkinTone", segs=12, bevel=0.002)

    # 4 Articulated Fingers curling forward around grip/handguard
    finger_x = [-0.022 * s, -0.007 * s, 0.008 * s, 0.022 * s]
    finger_len = [0.038, 0.042, 0.039, 0.032]
    for fx, fl in zip(finger_x, finger_len):
        b.cyl(0.009, fl, loc=(fx, 0.056, -0.004), rot=(-28, 0, 0), mat="Mat_LeatherGlove", segs=10, bevel=0.002)
        b.cyl(0.008, fl * 0.72, loc=(fx, 0.072, -0.026), rot=(-75, 0, 0), mat="Mat_SkinTone", segs=10, bevel=0.002)

    b.build_object()
    export_fbx(out_path)


# ==============================================================================
# 3. TACTICAL OPERATOR BOT (Preserves Leg_L, Leg_R, Arm_L, Head_Helmet, Head_Visor)
# ==============================================================================

def build_operator_bot(out_path):
    reset_scene()
    root = bpy.data.objects.new("OperatorBot_Root", None)
    bpy.context.scene.collection.objects.link(root)

    # 1. Torso & Plate Carrier + MOLLE Pouches + Belt
    torso = MeshBuilder("Torso_Armor")
    torso.box((0.40, 0.24, 0.56), loc=(0, 0, 1.12), mat="Mat_TacticalFabric", bevel=0.025)
    torso.box((0.44, 0.28, 0.40), loc=(0, 0, 1.16), mat="Mat_ArmorPlate", bevel=0.020, taper_top=0.92)
    # 3 front mag pouches
    for px in (-0.11, 0.0, 0.11):
        torso.box((0.085, 0.06, 0.14), loc=(px, 0.155, 1.06), mat="Mat_TanPolymer", bevel=0.008)
    # Tactical belt & holster
    torso.box((0.43, 0.26, 0.07), loc=(0, 0, 0.87), mat="Mat_LeatherGlove", bevel=0.01)
    torso.box((0.06, 0.11, 0.16), loc=(0.22, 0.02, 0.78), mat="Mat_PolymerStippled", bevel=0.008)
    # Shoulder pads
    torso.box((0.12, 0.18, 0.14), loc=(-0.26, 0.0, 1.33), mat="Mat_ArmorPlate", bevel=0.02)
    torso.box((0.12, 0.18, 0.14), loc=(0.26, 0.0, 1.33), mat="Mat_ArmorPlate", bevel=0.02)
    torso.build_object(parent=root, uv_scale=2.2)

    # 2. Head Helmet (separate object so Unity tags it "Head")
    helm = MeshBuilder("Head_Helmet")
    helm.cyl(0.11, 0.16, loc=(0, 0, 1.50), axis='Z', mat="Mat_SkinTone", segs=16, bevel=0.015)
    helm.box((0.25, 0.27, 0.21), loc=(0, -0.01, 1.61), mat="Mat_ArmorPlate", bevel=0.05, segs=3)
    helm.box((0.06, 0.04, 0.06), loc=(0, 0.135, 1.63), mat="Mat_DarkGunMetal", bevel=0.005)
    helm.build_object(parent=root, uv_scale=2.5)

    # 3. Head Visor (separate object so Unity tags it "Head")
    vis = MeshBuilder("Head_Visor")
    vis.box((0.19, 0.06, 0.075), loc=(0, 0.12, 1.56), mat="Mat_VisorGlow", bevel=0.012, segs=2)
    vis.build_object(parent=root, uv_scale=2.5)

    # 4. Left & Right Legs (pivoted around hip height for clean TacticalBotController swing)
    for name, sx in (("Leg_L", -0.13), ("Leg_R", 0.13)):
        leg = MeshBuilder(name)
        leg.cyl(0.088, 0.36, loc=(0, 0, -0.22), axis='Z', mat="Mat_TacticalFabric", segs=14, r_end=0.098, bevel=0.01)
        leg.box((0.14, 0.12, 0.11), loc=(0, 0.04, -0.42), mat="Mat_LeatherGlove", bevel=0.018)
        leg.cyl(0.078, 0.28, loc=(0, 0, -0.58), axis='Z', mat="Mat_TacticalFabric", segs=14, r_end=0.086, bevel=0.01)
        leg.box((0.14, 0.25, 0.15), loc=(0, 0.04, -0.77), mat="Mat_LeatherGlove", bevel=0.022)
        obj = leg.build_object(parent=root, uv_scale=2.2)
        obj.location = (sx, 0, 0.85)

    # 5. Left Arm (pivoted at shoulder for walk swing)
    arm_l = MeshBuilder("Arm_L")
    arm_l.cyl(0.065, 0.44, loc=(0, 0.06, -0.20), rot=(-18, 0, 0), axis='Z', mat="Mat_TacticalFabric", segs=14, bevel=0.01)
    arm_l.box((0.08, 0.09, 0.09), loc=(0, 0.14, -0.43), mat="Mat_LeatherGlove", bevel=0.015)
    al_obj = arm_l.build_object(parent=root, uv_scale=2.5)
    al_obj.location = (-0.28, 0.02, 1.30)

    # 6. Right Arm aiming forward + Held Tactical Carbine
    arm_r = MeshBuilder("Arm_R")
    arm_r.cyl(0.065, 0.42, loc=(0.27, 0.18, 1.24), rot=(-75, 0, 0), axis='Z', mat="Mat_TacticalFabric", segs=14, bevel=0.01)
    arm_r.box((0.08, 0.09, 0.09), loc=(0.23, 0.36, 1.20), mat="Mat_LeatherGlove", bevel=0.015)
    arm_r.build_object(parent=root, uv_scale=2.5)

    rifle = MeshBuilder("BotRifle")
    rifle.box((0.042, 0.38, 0.062), loc=(0.22, 0.44, 1.25), mat="Mat_BluedSteel", bevel=0.004)
    rifle.cyl(0.012, 0.28, loc=(0.22, 0.72, 1.26), mat="Mat_DarkGunMetal", segs=14)
    rifle.curved_mag(0.024, 0.048, segs=4, seg_len=0.032, curve_deg=6, loc=(0.22, 0.46, 1.21), base_pitch=10, mat="Mat_DarkGunMetal")
    rifle.box((0.036, 0.16, 0.085), loc=(0.22, 0.22, 1.24), mat="Mat_PolymerStippled", bevel=0.005)
    rifle.build_object(parent=root, uv_scale=3.0)

    export_fbx(out_path)


# ==============================================================================
# 4. ENVIRONMENT PROPS (Corrugated Shipping Container & Framed Double Door)
# ==============================================================================

def build_container(out_path):
    reset_scene()
    b = MeshBuilder("ShippingContainer_HQ")
    # Unit-normalized 1x1x1 base container (Dust2LevelBuilder scales by localScale)
    b.box((0.96, 0.96, 0.96), loc=(0, 0, 0), mat="Mat_CorrugatedOlive", bevel=0.015, segs=2)
    # Corner structural posts & top/bottom rails
    for cx in (-0.48, 0.48):
        for cy in (-0.48, 0.48):
            b.box((0.07, 0.07, 1.0), loc=(cx, cy, 0), mat="Mat_DarkGunMetal", bevel=0.005, segs=1)
    for cz in (-0.48, 0.48):
        b.box((1.0, 0.06, 0.06), loc=(0, -0.48, cz), mat="Mat_DarkGunMetal", bevel=0.004, segs=1)
        b.box((1.0, 0.06, 0.06), loc=(0, 0.48, cz), mat="Mat_DarkGunMetal", bevel=0.004, segs=1)
        b.box((0.06, 1.0, 0.06), loc=(-0.48, 0, cz), mat="Mat_DarkGunMetal", bevel=0.004, segs=1)
        b.box((0.06, 1.0, 0.06), loc=(0.48, 0, cz), mat="Mat_DarkGunMetal", bevel=0.004, segs=1)
    # Corrugation ribs on all sides
    for i in range(-4, 5):
        p = i * 0.10
        b.box((0.03, 0.04, 0.88), loc=(-0.485, p, 0), mat="Mat_CorrugatedOlive", bevel=0.004, segs=1)
        b.box((0.03, 0.04, 0.88), loc=(0.485, p, 0), mat="Mat_CorrugatedOlive", bevel=0.004, segs=1)
        b.box((0.04, 0.03, 0.88), loc=(p, -0.485, 0), mat="Mat_CorrugatedOlive", bevel=0.004, segs=1)
    # Vertical locking bars on front doors
    for lx in (-0.18, -0.06, 0.06, 0.18):
        b.cyl(0.012, 0.90, loc=(lx, 0.495, 0), axis='Z', mat="Mat_StainlessSteel", segs=10, bevel=0.0)

    b.build_object(uv_scale=1.5)
    export_fbx(out_path)


def build_double_door_leaf(out_path):
    reset_scene()
    b = MeshBuilder("IndustrialDoorLeaf_HQ")
    # Unit-normalized 1x1x1 door panel
    b.box((0.96, 0.92, 0.96), loc=(0, 0, 0), mat="Mat_CorrugatedDoor", bevel=0.015, segs=2)
    # Heavy perimeter steel frame
    b.box((1.0, 1.0, 0.06), loc=(0, 0, 0.47), mat="Mat_DarkGunMetal", bevel=0.006, segs=1)
    b.box((1.0, 1.0, 0.06), loc=(0, 0, -0.47), mat="Mat_DarkGunMetal", bevel=0.006, segs=1)
    b.box((0.07, 1.0, 1.0), loc=(-0.465, 0, 0), mat="Mat_DarkGunMetal", bevel=0.006, segs=1)
    b.box((0.07, 1.0, 1.0), loc=(0.465, 0, 0), mat="Mat_DarkGunMetal", bevel=0.006, segs=1)
    # Cross-brace
    b.box((0.92, 1.0, 0.06), loc=(0, 0, 0.0), mat="Mat_DarkGunMetal", bevel=0.005, segs=1)

    b.build_object(uv_scale=1.8)
    export_fbx(out_path)


def main():
    whq = os.path.join(CUSTOM_DIR, "WeaponsHQ")
    build_ak47(os.path.join(whq, "ak47", "ak47.fbx"))
    build_awp(os.path.join(whq, "awp", "awp.fbx"))
    build_deagle(os.path.join(whq, "deagle", "deagle.fbx"))
    build_mp5(os.path.join(whq, "mp5", "mp5.fbx"))
    build_p90(os.path.join(whq, "p90", "p90.fbx"))
    build_spas12(os.path.join(whq, "spas12", "spas12.fbx"))
    build_usps(os.path.join(whq, "usps", "usps.fbx"))
    build_butterfly_knife(os.path.join(whq, "knife", "knife.fbx"))
    build_karambit(os.path.join(whq, "karambit", "karambit.fbx"))

    hands = os.path.join(CUSTOM_DIR, "FPSHands")
    build_fps_hand(os.path.join(hands, "FPSHand_Right", "FPSHand_Right.fbx"), is_right=True)
    build_fps_hand(os.path.join(hands, "FPSHand_Left", "FPSHand_Left.fbx"), is_right=False)

    build_operator_bot(os.path.join(CUSTOM_DIR, "Characters", "OperatorBot.fbx"))
    build_container(os.path.join(CUSTOM_DIR, "Container", "Container.fbx"))
    build_double_door_leaf(os.path.join(CUSTOM_DIR, "DoubleDoor", "DoubleDoor.fbx"))
    print("[Blender HQ] All 14 HQ models generated successfully!")


if __name__ == "__main__":
    main()
