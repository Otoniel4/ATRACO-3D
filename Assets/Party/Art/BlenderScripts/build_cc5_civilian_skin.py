"""Prepara la piel del comprador NPC01 sobre su rig de comercio, en la carpeta local de evaluación."""
from collections import defaultdict
import json
from math import cos, pi, sin
from pathlib import Path
import sys

import bpy
import bmesh
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_cc5_player_locomotion import ROOT, BONE, use
from fit_cc5_clothes import fit_layers

CAST = ROOT.parents[1] / "Art/Characters/Cast"
FEMALE = "--camila" in sys.argv
ID = "NPC02_Denim" if FEMALE else "NPC01_Bomber"


def correspondence():
    pairs = {"Hip": "Hips", "Pelvis": "Hips", "Waist": "Abdomen", "Spine01": "Torso",
             "Spine02": "Chest", "NeckTwist01": "Neck", "Head": "Head"}
    ends = {"Waist": "Spine01", "Spine01": "Spine02", "Spine02": "NeckTwist01"}
    for side in ("L", "R"):
        for key, target in (("Clavicle","Shoulder"), ("Upperarm","UpperArm"), ("Forearm","LowerArm"),
                            ("Hand","Wrist"), ("Thigh","UpperLeg"), ("Calf","LowerLeg"), ("Foot","Foot")):
            pairs[side+"_"+key] = target+"."+side
        for key, end in (("Upperarm","Forearm"), ("Forearm","Hand"), ("Hand","Mid1"),
                         ("Thigh","Calf"), ("Calf","Foot")):
            ends[side+"_"+key] = side+"_"+end
        for digit, target in (("Index","Index"), ("Mid","Middle"), ("Pinky","Pinky"), ("Ring","Ring"), ("Thumb","Thumb")):
            for j in range(1,4):
                key = f"{side}_{digit}{j}"
                pairs[key] = f"{target}{j if digit == 'Thumb' else j+1}.{side}"
                if j < 3:
                    ends[key] = f"{side}_{digit}{j+1}"
    return pairs, ends


def load_rig(path, animated):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path), use_anim=animated, use_image_search=False)
    return next(o for o in set(bpy.data.objects)-before if o.type == "ARMATURE")


def flexion_weights(point, pivot, axis, half_width):
    t = max(0., min(1., .5 + (point-pivot).dot(axis)/(2*half_width)))
    t = t*t*(3-2*t)
    return 1-t,t


def fit_sleeves(shirt, body):
    mesh = body.data
    mesh.calc_loop_triangles()
    triangles = [tuple(tri.vertices) for tri in mesh.loop_triangles]
    tree = BVHTree.FromPolygons([v.co for v in mesh.vertices],triangles,all_triangles=True)
    for vertex in shirt.data.vertices:
        blend = max(0.,min(1.,(abs(vertex.co.x)-.10)/.055))
        if not blend: continue
        point,normal,index,distance = tree.find_nearest(vertex.co)
        if distance>.09: continue
        vertex.co = vertex.co.lerp(point+normal*.006,blend)
        weights = defaultdict(float)
        for g in vertex.groups:
            weights[shirt.vertex_groups[g.group].name] += (1-blend)*g.weight
        corners = [mesh.vertices[i] for i in triangles[index]]
        factors = [1/max(.0001,(v.co-point).length) for v in corners]
        for v,factor in zip(corners,factors):
            for g in v.groups:
                weights[body.vertex_groups[g.group].name] += blend*factor/sum(factors)*g.weight
        for name,weight in weights.items():
            shirt.vertex_groups[name].add([vertex.index],weight,"REPLACE")


def garment_bind_frames(path):
    # Cada prenda CC conserva matrices de enlace propias, incluso para el mismo hueso.
    from io_scene_fbx import parse_fbx
    tree,_ = parse_fbx.parse(str(path))
    def child(node,key):
        return next(e for e in node.elems if e.id == key)
    objects = {e.props[0]:e for e in child(tree,b"Objects").elems}
    parents,children = defaultdict(list),defaultdict(list)
    for edge in child(tree,b"Connections").elems:
        if edge.props[0] == b"OO":
            a,b = edge.props[1:3]
            parents[a].append(b)
            children[b].append(a)
    def label(node):
        return node.props[1].split(b"\0")[0].decode()
    basis = Matrix.Scale(.01,4) @ Matrix.Rotation(pi/2,4,"X")
    frames = {}
    for key,node in objects.items():
        if node.id != b"Geometry" or node.props[-1] != b"Mesh": continue
        model = next(objects[p] for p in parents[key] if p in objects and objects[p].id==b"Model")
        skin = next(objects[c] for c in children[key] if objects[c].props[-1]==b"Skin")
        bones = {}
        for c in children[skin.props[0]]:
            cluster = objects[c]
            if cluster.props[-1] != b"Cluster": continue
            link = next(objects[n] for n in children[c] if objects[n].id==b"Model")
            values = child(cluster,b"TransformLink").props[0]
            bones[label(link)] = basis @ Matrix([values[i:i+4] for i in range(0,16,4)]).transposed()
        frames[label(model)] = bones
    return frames


def cap(body):
    points = [v.co.copy() for v in body.data.vertices]
    top = max(v.z for v in points)
    skull = [v for v in points if top-.085 < v.z < top-.035]
    xmin,xmax = min(v.x for v in skull),max(v.x for v in skull)
    ymin,ymax = min(v.y for v in skull),max(v.y for v in skull)
    head = Vector(((xmin+xmax)/2,(ymin+ymax)/2,top-.070))
    width,depth = (xmax-xmin)*.57,(ymax-ymin)*.58
    rings = ((.98,0), (1,.005), (1.02,.026), (.99,.031), (1,.034), (.96,.055),
             (.83,.077), (.59,.094), (.26,.102))
    verts, faces = [], []
    for i,(scale,z) in enumerate(rings):
        for j in range(96):
            a = 2*pi*j/96
            rib = .0017 * (j % 2) if 0 < i < 4 else 0
            verts.append(head + Vector(((width*scale+rib)*cos(a),(depth*scale+rib)*sin(a),z-.006*sin(a))))
            if i:
                p = 96*(i-1)
                k = (j+1)%96
                faces.append((p+j,p+k,p+96+k,p+96+j))
    faces.append(tuple(range(len(verts)-96,len(verts))))
    mesh = bpy.data.meshes.new("Punto acanalado")
    mesh.from_pydata(verts,[],faces)
    obj = bpy.data.objects.new("Gorro",mesh)
    bpy.context.collection.objects.link(obj)
    mat = bpy.data.materials.new("Civil_Knit")
    mat.diffuse_color = (.038,.069,.093,1)
    mesh.materials.append(mat)
    obj.vertex_groups.new(name="Head").add(list(range(len(verts))),1,"REPLACE")
    for poly in mesh.polygons:
        poly.use_smooth = True
    return obj


def export_actor(rig, skin, pairs, ends):
    data = json.loads((ROOT/"Civil_CC5_Mixamo_Poses.json").read_text())
    take = data["sprint"]
    names = data["bones"]
    source_index = {name.removeprefix(BONE):i for i,name in enumerate(names)}
    def vector(value):
        return Vector((-value["x"],-value["z"],value["y"]))
    reference = [vector(v) for v in data["bindPositions"]]
    source_for = {bone:key for key,bone in pairs.items()}
    source_for["Hips"] = "Hip"
    bones = rig.data.bones
    rest = {bone.name:rig.matrix_world @ bone.matrix_local for bone in bones}
    basis = {name:matrix.to_quaternion() for name,matrix in rest.items()}
    for start,end in ends.items():
        direction = reference[source_index[end]] - reference[source_index[start]]
        name = pairs[start]
        dest = rest[pairs[end]].translation - rest[name].translation
        basis[name] = dest.rotation_difference(direction) @ basis[name]
    # El pie del elenco cuelga de Root y su pivote está a la altura de la suela.
    # El tobillo real gira por encima; conserva ese brazo de palanca al pisar.
    ankles = {}
    for side in ("L","R"):
        foot = "Foot."+side
        ankles[foot] = rest[foot].translation.copy()
        ankles[foot].z = reference[source_index[side+"_Foot"]].z
    scene = bpy.context.scene
    frames = take["frameCount"]
    scene.render.fps = round((frames-1)/take["duration"])
    scene.frame_start,scene.frame_end = 1,frames
    last = {}
    for frame in range(frames):
        pose = {}
        for bone in bones:
            name = bone.name
            neutral = rest[name]
            parent = bone.parent.name if bone.parent else None
            inherited = pose[parent] @ rest[parent].inverted() if parent else Matrix.Identity(4)
            matrix = inherited @ neutral
            if name in source_for:
                index = frame*len(names) + source_index[source_for[name]]
                q = take["rotations"][index]
                rot = Quaternion((q["w"],q["x"],q["z"],-q["y"])).normalized()
                matrix = (rot @ basis[name]).to_matrix().to_4x4()
                matrix.translation = inherited @ neutral.translation
                if name in ankles:
                    shin = "LowerLeg."+name[-1]
                    joint = pose[shin] @ rest[shin].inverted() @ ankles[name]
                    matrix.translation = joint + rot @ (neutral.translation-ankles[name])
            if name == "Body":
                matrix.translation += vector(take["hipOffsets"][frame])
            pose[name] = matrix
            parent_space = (pose[parent] @ rest[parent].inverted() @ neutral) if parent else neutral
            pb = rig.pose.bones[name]
            local = parent_space.inverted() @ matrix
            quat = local.to_quaternion()
            if name in last:
                quat.make_compatible(last[name])
            last[name] = quat.copy()
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = quat
            pb.keyframe_insert(data_path="rotation_quaternion",frame=frame+1)
            if name == "Body" or name in ankles:
                pb.location = local.translation
                pb.keyframe_insert(data_path="location",frame=frame+1)
    rig.animation_data.action.name = "Sprint_Mixamo"
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    skin.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(ROOT/(ID+"_Urbano.fbx")),use_selection=True,
        object_types={"ARMATURE","MESH"},add_leaf_bones=False,bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,path_mode="STRIP")


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    src = load_rig(ROOT/("Civil_Camila.fbx" if FEMALE else "Civil_Cazadora.fbx"),True)
    use(src,next(a for a in bpy.data.actions if a.name.endswith("|Default" if FEMALE else "|0_T-Pose")))
    scene.frame_set(1)
    src.animation_data.action = None
    for o in scene.objects:
        if o.type=="MESH" and o.data.shape_keys:
            o.data.shape_keys.animation_data_clear()
    if not FEMALE:
        fit_layers(scene,src)
    else:
        src.data.pose_position = "REST"
        bpy.context.view_layer.update()
    pieces = [o for o in scene.objects if o.type=="MESH" and o.name in {
        "CC_Base_Body","CC_Base_Eye","CC_Base_Teeth","Male_Bushy","Tank_top","Jeans","Boots","Punk_Leather_Jacket"}]
    if FEMALE:
        pieces = [o for o in scene.objects if o.type=="MESH" and o.name in {
            "CC_Base_Body","CC_Base_Eye","Camila_Brow","Denim_shorts",
            "Canvas_shoes","Crop_T_shirts","Side_part_wavy"}]
    rig = load_rig(CAST/(ID+".fbx"),False)
    pairs, ends = correspondence()
    source = {k:(src.matrix_world @ src.pose.bones[BONE+k].matrix).translation for k in pairs}
    if FEMALE:
        upright = Matrix.Rotation(-pi/2, 3, "X")
        source = {k:upright @ v for k,v in source.items()}
        frames = garment_bind_frames(ROOT/"Civil_Camila.fbx")
        body_frames = dict(frames["CC_Base_Body"])
        for key in pairs:
            if BONE+key in body_frames:
                source[key] = body_frames[BONE+key].translation
    target = {k:rig.matrix_world @ rig.data.bones[b].head_local for k,b in pairs.items()}
    # El pivote del pie del elenco está junto a la suela. Conserva allí el plano de apoyo.
    for side in ("L","R"):
        target[side+"_Foot"].z = source[side+"_Foot"].z
    matrices = {}
    for k in pairs:
        linear = Matrix.Identity(3)
        if k in ends:
            child = ends[k]
            a,b = source[child]-source[k],target[child]-target[k]
            stretch = Matrix.Scale(b.length/a.length,3,a.normalized())
            linear = a.rotation_difference(b).to_matrix() @ stretch
        matrices[k] = Matrix.Translation(target[k]) @ linear.to_4x4() @ Matrix.Translation(-source[k])
    # Ropa, pelvis y pecho se cortaron para el mismo cuerpo; conserva sus superficies coincidentes.
    src_pelvis = (source["L_Thigh"] + source["R_Thigh"])*.5
    dst_pelvis = (target["L_Thigh"] + target["R_Thigh"])*.5
    height = (target["Head"].z-dst_pelvis.z)/(source["Head"].z-src_pelvis.z)
    trunk = Matrix.Translation(dst_pelvis) @ Matrix.Diagonal(Vector((.95,.95,height,1))) @ Matrix.Translation(-src_pelvis)
    for k in ("Hip","Pelvis","Waist","Spine01","Spine02","NeckTwist01","Head"):
        matrices[k] = trunk

    def mapped(group):
        bone = src.pose.bones.get(group)
        while bone:
            label = bone.name.removeprefix(BONE)
            if label in pairs:
                return label
            bone = bone.parent
        return None

    models = []
    for piece in pieces:
        evaluated = piece.evaluated_get(bpy.context.evaluated_depsgraph_get())
        mesh = bpy.data.meshes.new_from_object(evaluated,preserve_all_data_layers=True,depsgraph=bpy.context.evaluated_depsgraph_get())
        obj = bpy.data.objects.new("Civil_"+piece.name,mesh)
        scene.collection.objects.link(obj)
        keys = [mapped(g.name) for g in piece.vertex_groups]
        # Los índices de pesos originales siguen en la copia de malla hasta retirar sus grupos.
        weights = [[(keys[g.group],g.weight) for g in v.groups if keys[g.group] and g.weight>0] for v in mesh.vertices]
        if FEMALE:
            frame = frames[piece.name]
            corrections = {
                name:body_frames[name] @ matrix.inverted_safe()
                for name,matrix in frame.items() if name in body_frames}
            points = []
            for v in mesh.vertices:
                p = evaluated.matrix_world @ v.co
                offset = Vector()
                for g in v.groups:
                    correction = corrections.get(piece.vertex_groups[g.group].name)
                    if correction is not None:
                        offset += ((correction @ p)-p)*g.weight
                points.append(p+offset)
        for g in piece.vertex_groups:
            obj.vertex_groups.new(name=g.name)
        obj.vertex_groups.clear()
        groups = {v:obj.vertex_groups.new(name=v) for v in dict.fromkeys(pairs.values())}
        for vert, influences in zip(mesh.vertices,weights):
            if not influences:
                raise ValueError(f"Sin hueso para {piece.name}, vértice {vert.index}")
            p = evaluated.matrix_world @ vert.co
            if FEMALE:
                p = points[vert.index]
            if FEMALE and piece.name == "Crop_T_shirts" and abs(p.x) < .16:
                p.y -= .012 * max(0, min(1, -p.y/.07))
            combined = defaultdict(float)
            total = sum(w for _,w in influences)
            vert.co = sum(((matrices[k] @ p)*(w/total) for k,w in influences),Vector())
            for k,w in influences:
                combined[pairs[k]] += w/total
            if FEMALE and piece.name=="CC_Base_Body":
                side = "L" if p.x>0 else "R"
                thigh,calf = side+"_Thigh",side+"_Calf"
                pivot = source[calf]
                along = (source[side+"_Foot"]-source[thigh]).normalized()
                if abs((p-pivot).dot(along)) < .16 and p.z < src_pelvis.z:
                    top,bottom = flexion_weights(p,pivot,along,.092)
                    combined = {pairs[thigh]:top,pairs[calf]:bottom}
                    vert.co = (matrices[thigh] @ p)*top + (matrices[calf] @ p)*bottom
            for bone,w in combined.items():
                groups[bone].add([vert.index],w,"REPLACE")
        if FEMALE and piece.name == "CC_Base_Body":
            # El calzado cerrado sustituye la piel debajo del empeine.
            cut = bmesh.new()
            cut.from_mesh(mesh)
            bmesh.ops.delete(cut,geom=[v for v in cut.verts if points[v.index].z < .042],context="VERTS")
            cut.to_mesh(mesh)
            cut.free()
        models.append(obj)
    if not FEMALE:
        models.append(cap(next(o for o in models if o.name=="Civil_CC_Base_Body")))
    else:
        parts = {o.name:o for o in models}
        fit_sleeves(parts["Civil_Crop_T_shirts"],parts["Civil_CC_Base_Body"])
    bpy.ops.object.select_all(action="DESELECT")
    for obj in models:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = models[0]
    bpy.ops.object.join()
    skin = bpy.context.object
    skin.name = "Compradora_Camila" if FEMALE else "Comprador_Punto"
    skin.parent = rig
    mod = skin.modifiers.new("Elenco","ARMATURE")
    mod.object = rig
    print("PIEL",len(skin.data.vertices),"vértices",len(skin.data.materials),"materiales")
    export_actor(rig,skin,pairs,ends)

if __name__=="__main__":
    build()
