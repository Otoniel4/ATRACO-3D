"""Mercancía de ropa con contactos y ejes de palma medidos en Blender."""
import json
import math
from pathlib import Path

import bpy
from mathutils import Vector


HERE = Path(__file__).resolve().parent
ART = HERE.parent
OUTPUT = HERE / "ModaAgarres90~"
PRODUCTS = ART / "Props" / "ShopObjects"
PALETTE = {
    "Algodon": (.24, .35, .28, 0, .78), "Costura": (.86, .79, .65, 0, .77),
    "Denim": (.15, .25, .41, 0, .83), "Ciruela": (.39, .20, .30, 0, .80),
    "Pizarra": (.075, .09, .11, 0, .77), "Cuero": (.25, .112, .058, 0, .67),
    "Laton": (.62, .44, .24, .60, .35), "Etiqueta": (.89, .88, .80, 0, .64),
}


def material(name):
    full = "Moda90_" + name
    current = bpy.data.materials.get(full)
    if current:
        return current
    r, g, b, metallic, roughness = PALETTE[name]
    current = bpy.data.materials.new(full)
    current.diffuse_color = (r, g, b, 1)
    current.use_nodes = True
    nodes = current.node_tree.nodes
    shader = next((node for node in nodes if node.type == "BSDF_PRINCIPLED"), None) or nodes.new("ShaderNodeBsdfPrincipled")
    output = next((node for node in nodes if node.type == "OUTPUT_MATERIAL"), None) or nodes.new("ShaderNodeOutputMaterial")
    current.node_tree.links.new(shader.outputs[0], output.inputs[0])
    shader.inputs["Base Color"].default_value = (r, g, b, 1)
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    return current


def mesh(root, name, vertices, faces, color):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = root
    data.materials.append(material(color))
    return obj


def rounded(root, name, location, dimensions, color, edge=.004):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.parent = root
    obj.dimensions = dimensions
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bevel = obj.modifiers.new("Canto redondo", "BEVEL")
    bevel.width = edge
    bevel.segments = 3
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    obj.data.materials.append(material(color))
    return obj


def cord(root, name, points, radius, color):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = 2
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for vertex, point in zip(spline.points, points):
        vertex.co = (*point, 1)
    obj = bpy.data.objects.new(name, curve)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = root
    curve.materials.append(material(color))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target="MESH")
    return bpy.context.object


def folds(root, name, width, depth, height, color, base=0, shift=0):
    profile = [(-1, -.74), (-.83, -1), (.77, -1), (1, -.76), (1, .72), (.78, 1), (-.78, 1), (-1, .76)]
    rings = [(base, .87), (base + height * .20, 1), (base + height * .68, .99), (base + height, .89)]
    vertices = [(x * width / 2 * size, shift + y * depth / 2 * size, z) for z, size in rings for x,y in profile]
    n = len(profile)
    faces = [tuple(reversed(range(n))), tuple(range(3*n, 4*n))]
    for ring in range(3):
        for i in range(n):
            j = (i + 1) % n
            faces.append((ring*n+i, ring*n+j, (ring+1)*n+j, (ring+1)*n+i))
    mesh(root, name, vertices, faces, color)
    for side in (-1,1):
        cord(root, name + "_Costura", [(side * width * .12, shift-depth*.425, base+height*.31),
            (side*width*.34, shift-depth*.425, base+height*.32),
            (side*width*.445, shift-depth*.35, base+height*.40)], .0008, "Costura")


def shirt(root):
    folds(root, "Camiseta_doblada", .244, .227, .045, "Algodon")
    cord(root, "Cuello_de_punto", [(math.cos(t*math.tau/36)*.038,
        .048+math.sin(t*math.tau/36)*.022, .047) for t in range(37)], .0025, "Costura")
    for x in (-.081,.081):
        cord(root, "Costura_lateral", [(x,-.085,.044),(x*1.06,-.029,.045),(x*.94,.062,.046)], .0012, "Costura")
    rounded(root, "Etiqueta_talla", (0,.071,.046), (.021,.012,.002), "Etiqueta", .0005)
    return folded_contacts(.122, .021)


def sweatshirt(root, paired=False):
    folds(root, "Sudadera_tela", .26, .238, .062, "Denim")
    folds(root, "Sudadera_tela_capucha", .152, .095, .021, "Denim", .059, .041)
    cord(root, "Cordones_capucha", [(-.025,.044,.079),(-.010,-.002,.063),(-.014,-.034,.063)], .0017, "Costura")
    cord(root, "Cordones_capucha", [( .025,.044,.079),( .010,-.002,.063),( .016,-.039,.063)], .0017, "Costura")
    if paired:
        folds(root, "Chalina_del_conjunto", .169, .117, .024, "Ciruela", .068, -.034)
        rounded(root, "Faja_del_conjunto", (0,-.035,.093), (.028,.122,.0024), "Etiqueta", .001)
        for x in range(-5, 6):
            cord(root, "Fleco_del_conjunto", [(x*.012,-.088,.086),(x*.012,-.101,.079)], .001, "Costura")
    return folded_contacts(.133, .021)


def scarf(root):
    folds(root, "Chalina_tejido", .214, .181, .047, "Ciruela")
    for i in range(-7,8):
        x = i*.012
        cord(root, "Trama_visible", [(x,-.076,.045),(x*.98,-.043,.047),(x,.073,.046)], .00068, "Costura")
        cord(root, "Fleco", [(x,-.086,.023),(x*1.03,-.109,.012)], .001, "Costura")
    rounded(root, "Etiqueta_chalina", (.04,.051,.047), (.032,.018,.002), "Etiqueta", .0007)
    return folded_contacts(.107, .019)


def cap(root):
    segments = 36
    rings = [(0.015,1), (.045,1), (.078,.88),(.103,.70),(.120,.41),(.126,.06)]
    verts = [(math.cos(i*math.tau/segments)*.084*s,.019+math.sin(i*math.tau/segments)*.09*s,z) for z,s in rings for i in range(segments)]
    faces = [tuple(reversed(range(segments))), tuple(range(5*segments,6*segments))]
    for k in range(5):
        for i in range(segments):
            j = (i+1) % segments
            faces.append((k*segments+i,k*segments+j,(k+1)*segments+j,(k+1)*segments+i))
    mesh(root, "Gorra_paneles",verts,faces,"Denim")
    rim = [(-.072,-.037),(-.086,-.069),(-.069,-.119),(-.045,-.147),(-.020,-.157),
        (.025,-.154),(.053,-.143),(.074,-.121),(.086,-.069),(.072,-.037),(0,-.043)]
    n = len(rim)
    # La copa apoya en la mesa. La visera deja sitio por debajo para cerrar el índice.
    vertices = [(x,y,z+abs(x)*.12) for z in (.039,.047) for x,y in rim]
    faces = [tuple(reversed(range(n))), tuple(range(n,2*n))]
    faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    mesh(root,"Visera_curva",vertices,faces,"Pizarra")
    for i in range(6):
        angle = i * math.tau / 6
        cord(root,"Costura_panel",[(math.cos(angle)*.084*s,.019+math.sin(angle)*.09*s,z+.001) for z,s in rings],.0009,"Costura")
    rounded(root, "Boton_corona", (0,.019,.128), (.014,.014,.008), "Pizarra")
    return single_contact((.11200,-.12995,.07118), (.43775,.84721,-.30101), (-.31651,-.16815,-.93357), 1)


def belt(root):
    for lap in range(2):
        angle = [i*math.tau/52 for i in range(53)]
        radius = .054 - lap*.008
        vertices = [(math.cos(t)*r, math.sin(t)*r,z) for t in angle for r,z in
            ((radius-.002,0),(radius+.002,0),(radius+.002,.029),(radius-.002,.029))]
        faces = [(i*4+j,(i+1)*4+j,(i+1)*4+(j+1)%4,i*4+(j+1)%4) for i in range(52) for j in range(4)]
        mesh(root,"Correa_enrollada",vertices,faces,"Cuero")
        cord(root,"Costura_correa",[(math.cos(t)*radius,math.sin(t)*radius,.0295) for t in angle],.0006,"Costura")
    rounded(root, "Lengueta", (0,-.063,.016), (.033,.035,.009), "Cuero", .0018)
    for x in (-.021,.021):
        rounded(root, "Marco_hebilla", (x,-.079,.014), (.006,.028,.009), "Laton", .0015)
    for y in (-.094,-.064):
        rounded(root, "Travesano_hebilla", (0,y,.014), (.043,.006,.009), "Laton", .0015)
    rounded(root,"Pasador",(0,-.077,.019),(.003,.024,.004),"Laton",.001)
    return single_contact((.015,-.100,.054), (.05,1,-.75), (-.30,0,-1), .42)


def folded_contacts(x, z):
    return (( x+.035,.02,z-.041),(-1,0,.40), (0,1,-.90)), ((-x-.035,.02,z-.041),(1,0,.40),(0,1,-.90)), .34


def single_contact(point, forward, normal, curl):
    return (point,normal,forward), None, curl


def marker(name, value, root):
    obj = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = root
    obj.location = value
    obj.empty_display_size = .010


def export_product(root, label, contacts):
    right,left,curl = contacts
    two = left is not None
    # Mantiene el ancla izquierda aunque el prop solo se levante con la derecha.
    left = left or right
    bpy.context.view_layer.update()
    support = (0, 0, min((obj.matrix_world @ Vector(point)).z
        for obj in root.children_recursive if obj.type == "MESH" for point in obj.bound_box))
    marker("Support",support,root)
    for suffix,(point,normal,forward) in (("R",right),("L",left)):
        marker("Grip_"+suffix,point,root)
        marker("GripNormal_"+suffix,Vector(point)+Vector(normal)*.06,root)
        marker("GripForward_"+suffix,Vector(point)+Vector(forward)*.06,root)
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for obj in root.children_recursive:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    old_name = root.name
    if label in ("Camiseta", "Bolso", "Zapatilla"): root.name = "R44_" + label
    try:
        bpy.ops.export_scene.fbx(filepath=str(OUTPUT/(label+".fbx")), use_selection=True, add_leaf_bones=False,
            axis_forward="-Z",axis_up="Y",bake_anim=False)
    finally:
        root.name = old_name
    def vector(v): return dict(x=v[0],y=v[2],z=-v[1])
    return dict(id=label,shop="ropa",support=vector(support),right=vector(right[0]),left=vector(left[0]),
        fingers=vector(right[2]),normal=vector(right[1]),leftFingers=vector(left[2]),leftNormal=vector(left[1]),
        curl=curl,twoHands=two,tryOn=label in ("Camiseta","Sudadera","ConjuntoModa"))


def refit_existing(label, contacts):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(PRODUCTS/(label+".fbx")))
    objects = set(bpy.data.objects)-before
    root = bpy.data.objects.new("Revision_"+label,None)
    bpy.context.scene.collection.objects.link(root)
    for obj in objects:
        if obj.type != "MESH": continue
        if label == "Zapatilla" and obj.name.split(".")[0] == "Tirador_talon": continue
        shape = obj.matrix_world.copy()
        obj.parent = root
        obj.matrix_world = shape
    for obj in objects:
        if obj.parent != root:
            bpy.data.objects.remove(obj,do_unlink=True)
    if label == "Zapatilla":
        cord(root, "Tirador_talon", [(-.016,.11,.088),(-.014,.142,.113),(-.01,.163,.126),
            (.01,.163,.126),(.014,.142,.112),(.016,.11,.088)], .003, "Pizarra")
    return root, export_product(root,label,contacts)


def run():
    OUTPUT.mkdir(exist_ok=True)
    scene = bpy.data.scenes.new("Moda_Contactos_R90")
    bpy.context.window.scene = scene
    scene.unit_settings.system = "METRIC"
    models = {}
    catalog = []
    for label,factory in (("Camiseta",shirt),("Sudadera",sweatshirt),("ConjuntoModa",lambda root:sweatshirt(root,True)),
                          ("Chalina",scarf),("Gorra",cap),("Cinturon",belt)):
        root = bpy.data.objects.new("Moda90_"+label,None)
        scene.collection.objects.link(root)
        catalog.append(export_product(root,label,factory(root)))
        models[label] = root
    existing = (("Bolso",single_contact((.02,-.070,.327),(.05,1,-.57),(.30,0,-1),.43)),
                ("Zapatilla",single_contact((0,.162,.148),(0,.95,-.31),(0,0,-1),.43)))
    for label,contacts in existing:
        models[label],data = refit_existing(label,contacts)
        catalog.append(data)
    original = json.loads((PRODUCTS/"catalog.json").read_text(encoding="utf-8"))
    original["items"] = [item for item in original["items"] if item["id"] not in models] + catalog
    material_names = set("Moda90_"+name for name in PALETTE)
    original["materials"] = [entry for entry in original["materials"] if entry["name"] not in material_names]
    for name,(r,g,b,metallic,roughness) in PALETTE.items():
        original["materials"].append(dict(name="Moda90_"+name,color=dict(r=r,g=g,b=b,a=1),metallic=metallic,roughness=roughness))
    (OUTPUT/"catalog.json").write_text(json.dumps(original,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    return scene,models,catalog


if __name__ == "__main__":
    run()
