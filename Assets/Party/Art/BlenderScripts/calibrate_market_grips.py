"""Calibra los dedos contra la superficie de los FBX activos en una escena aparte."""
import bpy, json
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

here = Path(__file__).resolve().parent
art = here.parent
source = here / 'build_hand_poses.py'
ns = {'__file__': str(source)}
exec(source.read_text(encoding='utf-8').split('\nPOSES = ')[0], ns)
Hand, chain, fingers = ns['Hand'], ns['chain'], ns['FINGERS']
scene = bpy.data.scenes.new('Mercado_Agarres_FBXR')
bpy.context.window.scene = scene
catalog = art / 'Characters/Animations/hand_poses.json'
data = json.loads(catalog.read_text(encoding='utf-8'))
rigs = sorted((art / 'Characters/Cast').glob('NPC*.fbx'))
products = ('LataCola', 'Aceite', 'Cereal', 'Billetes')

def fit(hand, path, product):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    objects = set(bpy.data.objects) - before
    root = bpy.data.objects.new('Revision_' + product, None)
    scene.collection.objects.link(root)
    for obj in objects:
        if obj.parent not in objects:
            world = obj.matrix_world.copy()
            obj.parent = root
            obj.matrix_world = world
    bpy.context.view_layer.update()
    vertices, faces = [], []
    for obj in objects:
        if obj.type != 'MESH':
            continue
        start = len(vertices)
        vertices.extend(obj.matrix_world @ v.co for v in obj.data.vertices)
        faces.extend(tuple(start + i for i in p.vertices) for p in obj.data.polygons)
    if product == 'Billetes':
        lo = Vector(tuple(min(v[i] for v in vertices) for i in range(3)))
        hi = Vector(tuple(max(v[i] for v in vertices) for i in range(3)))
        grip = (lo + hi) * .5
        grip.x += (hi.x - lo.x) * .4
        grip.z = lo.z
        direction, normal = Vector((0,-1,0)), Vector((0,0,1))
    else:
        grip = next(o for o in objects if o.name.startswith('Grip_R')).matrix_world.translation.copy()
        if product == 'LataCola':
            grip.z = .058
        normal = Vector((-1 if grip.x > 0 else 1,0,0))
        direction = Vector((0,-1,0))
    frame = ns['Matrix']
    def basis(f, n):
        n = (n - f * n.dot(f)).normalized()
        return frame((f.cross(n), f, n)).transposed()
    rotation = basis(hand.fingers, hand.normal) @ basis(direction, normal).transposed()
    scale = .6 if product == 'Billetes' else 1.
    move = hand.palm - rotation @ (grip * scale)
    root.matrix_world = Matrix.Translation(move) @ rotation.to_4x4() @ Matrix.Scale(scale, 4)
    tree = BVHTree.FromPolygons([move + rotation @ (v * scale) for v in vertices], faces)
    angles = {}
    for finger in fingers:
        names = chain(finger)
        limits = (36, 28, 24) if finger == 'Thumb' else (68, 62, 46)
        if product == 'Billetes' and finger != 'Thumb':
            limits = (24, 24, 12)
        values = []
        for i, name in enumerate(names):
            before = hand.b[name].matrix_basis.copy()
            def gap():
                a, b = hand.head(name), hand.end(names, i)
                distances = []
                for step in range(1, 9):
                    point = a.lerp(b, step / 8)
                    hit, outward, _, distance = tree.find_nearest(point)
                    if hit is not None:
                        distances.append(distance if (point-hit).dot(outward) >= 0 else -distance)
                return min(distances, default=1.)
            clearance = min(.006, gap())
            safe = 0
            for angle in range(2, limits[i] + 1, 2):
                hand.b[name].matrix_basis = before
                bpy.context.view_layer.update()
                hand.bend(name, angle)
                if gap() < clearance - .0005:
                    break
                safe = angle
            hand.b[name].matrix_basis = before
            bpy.context.view_layer.update()
            hand.bend(name, safe)
            values.append(safe)
        angles[finger.lower()] = values
    return angles

hands = []
for i, product in enumerate(products):
    hand = Hand(rigs[0], Vector((0, i * 2, 0)))
    path = art / 'Props' / ('Prop_CashStack.fbx' if product == 'Billetes' else 'ShopObjects/' + product + '.fbx')
    angles = fit(hand, path, product)
    hands.append(hand)
    name = 'Mercado_' + product
    data['poses'] = [p for p in data['poses'] if p['id'] != name] + [dict(id=name, **angles)]
    data['objects'] = [o for o in data['objects'] if o['id'] != product] + [dict(id=product, pose=name)]
    print(product, angles)
catalog.write_text(json.dumps(data, indent=1) + '\n', encoding='utf-8')
ns['render']('mercado_fbx_costado.png', hands, 'costado')
ns['render']('mercado_fbx_palma.png', hands, 'palma')
