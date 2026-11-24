"""Valida el FBX y las poses de alcance de las prendas con los rigs del juego."""
import json
import math
from pathlib import Path

import bpy
from mathutils import Vector, Quaternion
from mathutils.bvhtree import BVHTree


HERE = Path(__file__).resolve().parent
ART = HERE.parent
OUT = HERE / "ModaAgarres90~"
UP = Vector((0, 0, 1))
FRONT = Vector((0, 1, 0))
RIGHT = Vector((1, 0, 0))
OLD = HERE / "CounterContact40~" / "verify.py"
TOOLS = {"__file__": str(OLD)}
exec(OLD.read_text(encoding="utf-8").split("\nactors=", 1)[0], TOOLS)
rig_setup, turn, hand_frame = (TOOLS[name] for name in ("rig_setup", "turn", "frame"))


def joint(rig, name):
    return rig.matrix_world @ rig.pose.bones[name].head


def rotation(rig, name):
    return (rig.matrix_world @ rig.pose.bones[name].matrix).to_quaternion()


def arm_pose(rig, side, point, facing, normal, yaw, tree, strong_grip, pose_digits=True):
    bones = rig.pose.bones
    wrist, shoulder, elbow = ("Wrist"+side, "UpperArm"+side, "LowerArm"+side)
    wrist_pos = joint(rig,wrist)
    fingers = joint(rig,"Middle2"+side) - wrist_pos
    across = joint(rig,"Index2"+side) - joint(rig,"Pinky2"+side)
    palm_normal = across.cross(fingers).normalized()
    if side == ".L":
        palm_normal = -palm_normal
    palm = joint(rig,"Middle2"+side) - fingers.normalized()*.025 + palm_normal*.015
    current = rotation(rig,wrist)
    offset = current.inverted() @ (palm-wrist_pos)
    frame = current.inverted() @ hand_frame(fingers,palm_normal)
    goal_rotation = hand_frame(facing,normal) @ frame.inverted()
    goal = point - goal_rotation @ offset
    upper, lower = joint(rig,shoulder), joint(rig,elbow)
    a, b = (lower-upper).length, (wrist_pos-lower).length
    path = goal-upper
    axis = path.normalized()
    distance = min(a+b-.001,max(abs(a-b)+.001,path.length))
    along = (a*a-b*b+distance*distance)/(2*distance)
    sign = -1 if side==".L" else 1
    bend = (-UP + yaw @ (RIGHT*sign*.45-FRONT*.25))
    bend = (bend-axis*bend.dot(axis)).normalized()
    pivot=upper+along*axis
    radius=math.sqrt(max(0,a*a-along*along))
    hinge=pivot+bend*radius
    if side==".R":
        aligned=-facing+axis*facing.dot(axis)
        agreement=(goal-hinge).normalized().dot(facing.normalized())
        correction=.52*min(1,max(0,(.743-agreement)/.243))
        if aligned.length_squared>.001 and correction>0:
            hinge=pivot+bend.lerp(aligned.normalized(),correction).normalized()*radius
    turn(rig,bones[shoulder],(lower-upper).rotation_difference(hinge-upper) @ rotation(rig,shoulder))
    turn(rig,bones[elbow],(joint(rig,wrist)-joint(rig,elbow)).rotation_difference(goal-joint(rig,elbow)) @ rotation(rig,elbow))
    turn(rig,bones[wrist],goal_rotation)
    palm_error=(joint(rig,wrist)+goal_rotation@offset-point).length
    wrist_bend=math.degrees((joint(rig,wrist)-joint(rig,elbow)).angle(facing))
    if not pose_digits:
        return palm_error, wrist_bend, None

    def clearance(name, child):
        start,end=joint(rig,name),joint(rig,child)
        near=[]
        for i in range(9):
            p=start.lerp(end,i/8)
            hit, outward, _, distance = tree.find_nearest(p)
            if hit is not None:
                near.append(-interior_depth(tree,p,hit,outward,distance) or distance)
        return min(near, default=1)

    finger_gap=1
    for finger in ("Thumb","Index","Middle","Ring","Pinky"):
        for segment in (1,2):
            name, child = f"{finger}{segment}{side}", f"{finger}{segment+1}{side}"
            if name not in bones or child not in bones: continue
            p=joint(rig,name)
            direction=(joint(rig,child)-p).normalized()
            toward = (point-p).normalized() if finger == "Thumb" else normal
            axis=direction.cross(toward).normalized()
            old=rotation(rig,name)
            initial=clearance(name,child)
            best=initial
            selected=0
            if initial < .003:
                for angle in range(-2,-32,-2):
                    turn(rig,bones[name],Quaternion(axis,math.radians(angle)) @ old)
                    measured=clearance(name,child)
                    if measured > best: best,selected=measured,angle
                    if best >= .003: break
            else:
                for angle in range(3, 28 if strong_grip else 19, 3):
                    turn(rig,bones[name],Quaternion(axis,math.radians(angle)) @ old)
                    measured=clearance(name,child)
                    if measured < .003: break
                    best,selected=measured,angle
            turn(rig,bones[name],Quaternion(axis,math.radians(selected)) @ old)
            finger_gap=min(finger_gap,best)
    return palm_error, wrist_bend, finger_gap


def load_item(label):
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(OUT / (label+".fbx")))
    objects=set(bpy.data.objects)-before
    root=bpy.data.objects.new("Ajuste_"+label,None)
    bpy.context.scene.collection.objects.link(root)
    for piece in objects:
        if piece.parent not in objects:
            world=piece.matrix_world.copy()
            piece.parent=root
            piece.matrix_world=world
    bpy.context.view_layer.update()
    markers = {}
    for name in ("Support","Grip_R","Grip_L","GripNormal_R","GripNormal_L","GripForward_R","GripForward_L"):
        source=[obj for obj in objects if obj.name.split(".")[0]==name]
        assert len(source)==1,(label,name,len(source))
        markers[name]=source[0].matrix_world.translation.copy()
    return root, objects, markers


def collision(objects):
    vertices, polygons=[],[]
    for obj in objects:
        if obj.type!="MESH": continue
        start=len(vertices)
        vertices.extend(obj.matrix_world@v.co for v in obj.data.vertices)
        polygons.extend(tuple(start+n for n in p.vertices) for p in obj.data.polygons)
    return BVHTree.FromPolygons(vertices,polygons)


def hand_vertices(body,sides,fingers=("Thumb","Index","Middle","Ring","Pinky"),include_wrist=True):
    stems=[finger+str(segment) for finger in fingers for segment in (1,2,3,4)]
    if include_wrist: stems.append("Wrist")
    names={stem+"."+side for side in sides for stem in stems}
    for obj in body:
        if obj.type!="MESH": continue
        groups={group.index for group in obj.vertex_groups if group.name in names}
        indices=[vert.index for vert in obj.data.vertices
            if any(group.group in groups and group.weight>.30 for group in vert.groups)]
        if indices:
            yield obj,indices


def interior_depth(tree,point,hit,normal,distance):
    if distance==0 or (point-hit).dot(normal)>=0: return 0
    direction=(hit-point).normalized()
    if tree.ray_cast(point,direction,distance+.0001)[0] is None: return 0
    if tree.ray_cast(point,-direction)[0] is None: return 0
    return distance


def skin_penetration(hands, objects, side_direction=None):
    parts=[collision([obj]) for obj in objects if obj.type=="MESH"]
    graph=bpy.context.evaluated_depsgraph_get()
    maximum=0
    count=0
    gap=float("inf")
    for obj,indices in hands:
        evaluated=obj.evaluated_get(graph)
        skin=evaluated.to_mesh()
        try:
            assert len(skin.vertices)==len(obj.data.vertices),obj.name
            for index in indices:
                point=evaluated.matrix_world@skin.vertices[index].co
                depth=0
                for tree in parts:
                    hit,normal,_,distance=tree.find_nearest(point,.032)
                    if hit is None: continue
                    if side_direction is None:
                        gap=min(gap,distance)
                    else:
                        # En el borde, el triángulo más cercano puede ser de canto. Mide la cara pedida.
                        for contact,outward,_,delta in tree.find_nearest_range(point,min(gap,.016)):
                            if outward.dot(side_direction)>.20 and (point-contact).dot(side_direction)>=0:
                                gap=min(gap,delta)
                    depth=max(depth,interior_depth(tree,point,hit,normal,distance))
                maximum=max(maximum,depth)
                count+=depth>.002
        finally:
            evaluated.to_mesh_clear()
    return maximum,count,gap


def review():
    catalog=json.loads((OUT/"catalog.json").read_text(encoding="utf-8"))["items"]
    definitions=[entry for entry in catalog if entry["shop"]=="ropa"]
    scene=bpy.data.scenes.new("Moda_R90_Pruebas_de_contacto")
    bpy.context.window.scene=scene
    scene.render.engine="BLENDER_WORKBENCH"
    scene.render.resolution_x,scene.render.resolution_y=1100,850
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format="PNG"
    shade=scene.display.shading
    shade.color_type="MATERIAL"
    shade.light="STUDIO"
    shade.show_shadows=False
    shade.show_cavity=True
    camera=bpy.data.objects.new("Camara_agarres",bpy.data.cameras.new("Camara_agarres"))
    scene.collection.objects.link(camera)
    scene.camera=camera
    camera.data.type="ORTHO"
    camera.data.ortho_scale=1.23
    cases=[]
    probes=[("levantar",0,0),("llevar",0,0),("girar",0,65),
        ("elevar",.4,0),("mirar",1,0),("bajar",.4,-30),("dejar",0,0)]
    featured={
        ("NPC04_Lavender","Camiseta","girar"):"Camiseta_giro",
        ("NPC07_PaddedVest","ConjuntoModa","llevar"):"Conjunto_dos_piezas",
        ("NPC04_Lavender","Chalina","mirar"):"Chalina_dos_manos",
        ("NPC07_PaddedVest","Gorra","levantar"):"Gorra_por_visera",
        ("NPC07_PaddedVest","Gorra","mirar"):"Gorra_inspeccion_lateral",
        ("NPC04_Lavender","Cinturon","mirar"):"Cinturon_por_hebilla",
    }
    cashier_probes=[("caja_tomar",0,180),("escanear",0,180),("devolver",0,180)]
    for actor in sorted((ART/"Characters"/"Cast").glob("NPC*.fbx")):
        character=actor.stem
        rig, body=rig_setup(actor)
        holder=bpy.data.objects.new("Cuerpo_"+character,None)
        scene.collection.objects.link(holder)
        for obj in body:
            if obj.parent in body: continue
            world=obj.matrix_world.copy()
            obj.parent=holder
            obj.matrix_world=world
        spine = next((rig.pose.bones[n] for n in ("Abdomen","Spine") if n in rig.pose.bones), None)
        rest={bone.name:bone.matrix_basis.copy() for bone in rig.pose.bones}
        right=joint(rig,"UpperArm.R")-joint(rig,"UpperArm.L")
        right.z=0
        base=right.normalized().rotation_difference(RIGHT)
        holder.rotation_mode="QUATERNION"
        phases=probes+cashier_probes if character in ("NPC02_Denim","NPC04_Lavender") else probes
        for product in definitions:
            label=product["id"]
            item,objects,links=load_item(label)
            current=collision(objects)
            one_or_two=("R","L") if product["twoHands"] else ("R",)
            hands=[list(hand_vertices(body,(suffix,))) for suffix in one_or_two]
            assert all(hands),(character,label)
            if label=="Gorra":
                visor=[obj for obj in objects if obj.type=="MESH" and obj.name.split(".")[0]=="Visera_curva"]
                thumb=list(hand_vertices(body,("R",),("Thumb",),False))
                fingers=list(hand_vertices(body,("R",),("Index","Middle"),False))
            distances=[current.find_nearest(links["Grip_"+s])[3] for s in one_or_two]
            # El ancla apunta a la palma, cuyos vértices se extienden hacia la superficie.
            assert max(distances)<.05,(label,distances)
            item.rotation_mode="QUATERNION"
            for pose,lift,angle in phases:
                yaw=Quaternion(UP,math.radians(angle))
                holder.rotation_quaternion=yaw@base
                for bone in rig.pose.bones:
                    bone.matrix_basis=rest[bone.name]
                bpy.context.view_layer.update()
                arm=(joint(rig,"LowerArm.R")-joint(rig,"UpperArm.R")).length+(joint(rig,"Wrist.R")-joint(rig,"LowerArm.R")).length
                sh=joint(rig,"UpperArm.R")
                side=(links["Grip_R"].x-links["Grip_L"].x)*.5 if product["twoHands"] else (sh @ (yaw@RIGHT))
                length=.42+.13*lift
                drop=.69-.32*lift
                item_frame=yaw@Quaternion(RIGHT,math.radians(20*lift))
                palm=yaw@Vector((side,sh.dot(yaw@FRONT)+length*arm,sh.z-drop*arm))
                center=palm-item_frame@links["Grip_R"]
                if pose in ("levantar","dejar","caja_tomar","escanear","devolver"):
                    center = yaw@Vector((side-links["Grip_R"].x,.37,.972))
                    if pose=="escanear":
                        item_frame=yaw@Quaternion(FRONT,math.radians(10))
                        center+=yaw@Vector((.05,-.03,.045))
                    if spine:
                        turn(rig,spine,Quaternion(yaw@RIGHT,math.radians(-12)) @ rotation(rig,spine.name))
                item.rotation_quaternion=item_frame
                item.location=center
                bpy.context.view_layer.update()
                bounds=collision(objects)
                measurements=[]
                for suffix in one_or_two:
                    point=links["Grip_"+suffix]
                    finger=item_frame@(links["GripForward_"+suffix]-point).normalized()
                    orientation=item_frame@(links["GripNormal_"+suffix]-point).normalized()
                    if finger.dot(yaw@FRONT)<0: finger=-finger
                    measurements.append(arm_pose(rig,"."+suffix, center+item_frame@point, finger, orientation, yaw, bounds, not product["twoHands"]))
                skin=[skin_penetration(hand,objects) for hand in hands]
                result=dict(npc=character,product=label,phase=pose,error_m=max(v[0] for v in measurements),
                    wrist_deg=max(v[1] for v in measurements),finger_clearance_m=min(v[2] for v in measurements),
                    skin_penetration_m=max(v[0] for v in skin),skin_vertices_over_2mm=sum(v[1] for v in skin),
                    skin_contact_gap_m=max(v[2] for v in skin))
                if label=="Gorra":
                    up=item_frame@UP
                    result["cap_thumb_gap_m"]=skin_penetration(thumb,visor,up)[2]
                    result["cap_fingers_gap_m"]=skin_penetration(fingers,visor,-up)[2]
                cases.append(result)
                name=featured.get((character,label,pose))
                if name:
                    focus=center+UP*.12
                    camera.location=focus+yaw@Vector((.95,.38,.45) if label=="Gorra" else (.54,1.08,.47))
                    camera.data.ortho_scale=.82 if label=="Gorra" else 1.23
                    camera.rotation_euler=(focus-camera.location).to_track_quat("-Z","Y").to_euler()
                    scene.render.filepath=str(OUT/(name+".png"))
                    bpy.ops.render.render(write_still=True)
                if (character,label,pose)==("NPC04_Lavender","Camiseta","girar"):
                    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"Moda_Agarres_R90.blend"),compress=True,copy=True)
            for obj in objects | {item}: bpy.data.objects.remove(obj,do_unlink=True)
        for obj in body | {holder}: bpy.data.objects.remove(obj,do_unlink=True)
    (OUT/"contactos_blender.json").write_text(json.dumps(cases,indent=2,ensure_ascii=False,allow_nan=False),encoding="utf-8")
    worst=max(cases,key=lambda case:case["error_m"])
    print("POSES",len(cases),"PEOR",worst)
    return cases


if __name__=="__main__":
    review()
