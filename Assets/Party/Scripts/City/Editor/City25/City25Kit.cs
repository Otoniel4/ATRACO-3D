using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Alarma.AI.CityLife;
using Alarma.AI.CityLife.Editor;
using Alarma.City.Playtest;
using Alarma.Traffic;
using Alarma.Vehicles;

namespace Alarma.City.Editor
{
    // Importa el kit y el suelo, les asigna materiales planos y crea un prefab con colisión por pieza del kit.
    // Todo vive en Art/City (arte versionado) y se actualiza sin cambiar GUID, así que repetirlo es rápido.
    internal static class City25Kit
    {
        // Autos del proyecto (ruedas y puertas separadas); ya traen sus materiales de paleta.
        public static readonly string[] Cars = { "Car_Sedan", "Car_Hatchback", "Car_SUV", "Car_Pickup", "Car_Van", "Car_Coupe", "Car_Taxi" };
        private const string Palette = "Assets/Party/Data/CarPalette.asset";
        // Taxi y patrulla conservan sus colores: el resto recibe una pintura al azar.
        private static readonly string[] FixedLivery = { "Car_Taxi", "Car_Police" };

        // Kit del mundo R9 (export_kit.py), de calle (build_street_kit.py) y de barrios y lugares (build_district_kit.py) en un solo catálogo.
        public static readonly string[] Manifests = { "/kit.json", "/street_kit.json", "/district_kit.json" };

        public static KitManifest Manifest()
            => new KitManifest { pieces = Manifests.SelectMany(m => City25Paths.Read<KitManifest>(City25Paths.Kit + m).pieces).ToArray() };

        public static Dictionary<string, GameObject> Prepare(KitManifest kit, string output)
        {
            string[] pieces = Directory.GetFiles(City25Paths.Kit, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).ToArray();
            string[] ground = Directory.GetFiles(City25Paths.Ground, "*.fbx").Select(p => p.Replace('\\', '/')).ToArray();
            if (pieces.Length != kit.pieces.Length) throw new InvalidOperationException($"El kit tiene {pieces.Length} FBX y kit.json describe {kit.pieces.Length}.");
            foreach (string path in pieces)
                Configure(path, false, useSourceMaterialNames: path.Contains("/Trees/"));
            Configure(City25Paths.Details + "/SignalFaces.fbx", false, useSourceMaterialNames: true);
            foreach (string path in ground) Configure(path, true, useSourceMaterialNames: true);
            string[] cars = Cars.Select(id => City25Paths.Vehicles + "/" + id + ".fbx")
                .Concat(Cars.Select(TrafficCarPath)).Append(FuelNozzlePath).Append(City25Paths.Vehicles + "/Car_Police.fbx").ToArray();
            // Los autos quedan legibles: CarDamage busca en la malla el punto exacto de cada bala o choque (grietas y rayones).
            foreach (string path in cars) Configure(path, false, useSourceMaterialNames: path == FuelNozzlePath
                || path.EndsWith("/Car_Police.fbx", StringComparison.Ordinal), readable: path != FuelNozzlePath);
            string[] shops = Directory.GetFiles(City25Paths.Shops, "*.fbx").Select(p => p.Replace('\\', '/')).ToArray();
            foreach (string path in shops)
            {
                string id = Path.GetFileNameWithoutExtension(path);
                bool service = id.StartsWith("Atencion_", StringComparison.Ordinal) || id == "Local_Reducidor"
                    || id == "Local_Taller" || id == "Local_Comisaria" || id == City25Office.ModelId;
                bool textured = id == "Local_Minimarket";
                Configure(path, false, useSourceMaterialNames: service || textured, normalMaps: textured);
            }
            string[] extensions = City25UpperShops.Load().Select(plan => City25UpperShops.ModelPath(plan.kind))
                .Concat(City25RetailStock.Load().Select(City25RetailStock.ModelPath)).Append(City25BankVault.ModelPath).ToArray();
            foreach (string path in extensions) Configure(path, false, useSourceMaterialNames: true);
            // Armas y herramientas que se ven en la mano del jugador.
            string[] weapons = Directory.GetFiles(City25Paths.Weapons, "*.fbx").Select(p => p.Replace('\\', '/')).ToArray();
            foreach (string path in weapons)
            {
                bool textured = path.EndsWith("/Weapon_Pistol.fbx", StringComparison.Ordinal);
                Configure(path, false, useSourceMaterialNames: textured, normalMaps: textured);
            }
            var models = pieces.Concat(ground).Concat(cars).Concat(shops).Concat(extensions).Concat(weapons).ToArray();
            var names = FlatMaterialLibrary.UsedNames(models);
            var materials = FlatMaterialLibrary.Create(City25Paths.Kit, City25Paths.ColorManifests
                .Append(City25UpperShops.PalettePath).Append(City25RetailStock.PalettePath).Append(City25SurfaceLook.WorldManifest), names);
            var missing = names.Where(n => !materials.ContainsKey(n)).ToArray();
            if (missing.Length > 0) Debug.LogWarning(City25Paths.DisplayName + ": materiales sin color en los manifiestos (se usa el color del FBX): " + string.Join(", ", missing));
            FlatMaterialLibrary.Remap(models, materials, City25Paths.DisplayName);
            var lamps = LampMaterials();
            var prefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (var piece in kit.pieces)
            {
                string model = pieces.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == piece.id) ?? throw new FileNotFoundException("Falta la pieza del kit", piece.id);
                prefabs[piece.id] = MakePrefab(piece, model, lamps, output);
            }
            var palette = CarColors();
            foreach (string id in Cars) prefabs[id] = MakeParked(id, palette, output);
            foreach (string path in shops)
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (id != City25Office.ModelId) prefabs[id] = MakeShop(path, output);
            }
            return prefabs;
        }

        private static readonly string[] Rugs = { "Runner", "LoungeRug", "CubicleRug", "Rug", "VipCarpet", "BankStripe" };

        // Local con interior: colisión de malla en la estructura y los muebles, y la puerta de dos hojas lista para abrirse.
        private static GameObject MakeShop(string path, string output)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            var root = new GameObject(id);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                model.transform.SetParent(root.transform, false);
                Transform left = Part(root, "DoorLeaf_L"), right = Part(root, "DoorLeaf_R");
                // Accesos adicionales de la guarida.
                Transform gate = Optional(root, "GateLeaf_L"), garage = Optional(root, "GarageDoor");
                Transform slide = garage != null ? garage : Optional(root, "SlideGate");
                var cells = id == "Local_Comisaria"
                    ? new[] { Part(root, "CellDoor_01"), Part(root, "CellDoor_02") }
                    : Array.Empty<Transform>();
                var moving = new[] { left, right, gate, slide }.Where(t => t != null).Concat(cells).ToArray();
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    string name = filter.name;
                    bool decoration = name.StartsWith("Detail_", StringComparison.Ordinal) || name.StartsWith("FloorTiles", StringComparison.Ordinal) || name.StartsWith("CeilingLight", StringComparison.Ordinal)
                        || name.StartsWith("Aisle", StringComparison.Ordinal) || name.StartsWith("Sign", StringComparison.Ordinal) || name.StartsWith("Awning", StringComparison.Ordinal)
                        // Alfombras a ras del piso: sin colisión para no frenar la puerta ni los pies.
                        || Rugs.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
                    if (decoration || moving.Any(leaf => filter.transform.IsChildOf(leaf))) continue;
                    if (name.StartsWith("LaneCounter", StringComparison.Ordinal) && filter.sharedMesh != null)
                    {
                        var bounds = filter.sharedMesh.bounds;
                        var box = filter.gameObject.AddComponent<BoxCollider>();
                        box.center = bounds.center;
                        box.size = bounds.size;
                    }
                    else filter.gameObject.AddComponent<MeshCollider>();
                    if (name.StartsWith("Collision_", StringComparison.Ordinal))
                        filter.GetComponent<MeshRenderer>().enabled = false;
                }
                foreach (var leaf in moving) LeafCollider(leaf);
                var gateway = new GameObject("Umbral").transform; gateway.SetParent(root.transform, false);
                gateway.position = (left.position + right.position) / 2f;
                root.AddComponent<ShopDoor>().Configure(left, right, gateway);
                if (gate != null) root.AddComponent<ShopDoor>().Configure(gate, null, Part(root, "Umbral_Porton"));
                if (slide != null)
                {
                    var open = Part(root, garage != null ? "GarageOpen" : "SlideGate_Abierto");
                    root.AddComponent<ReviewSlidingDoor>().Configure(slide, Part(root, "Umbral_Auto"),
                        slide.parent.InverseTransformVector(open.position - slide.position), garage != null);
                }
                for (int i = 0; i < cells.Length; i++)
                {
                    string number = (i + 1).ToString("00");
                    Transform open = Part(root, "CellOpen_" + number);
                    root.AddComponent<ReviewSlidingDoor>().Configure(cells[i], Part(root, "CellThreshold_" + number),
                        cells[i].parent.InverseTransformVector(open.position - cells[i].position));
                }
                if (id == "Local_Supermercado") City25MarketFinishes.Apply(root, output);
                if (id == "Local_Banco") OpenTellerServiceGaps(root.transform);
                return PrefabUtility.SaveAsPrefabAsset(root, output + "/Prefabs/" + id + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void OpenTellerServiceGaps(Transform bank)
        {
            float openingTop = bank.TransformPoint(Vector3.up * 1.38f).y;
            foreach (var renderer in bank.GetComponentsInChildren<MeshRenderer>())
            {
                bool glass = renderer.name.StartsWith("TellerGlass", StringComparison.Ordinal);
                bool tray = renderer.name.StartsWith("TellerSlot", StringComparison.Ordinal);
                if (!glass && !tray) continue;

                // La copia conserva el colisionador y permite ajustar el hueco sin mover un hijo del FBX.
                Bounds bounds = renderer.bounds;
                var pivot = new GameObject("Paso_Ventanilla_" + renderer.name).transform;
                pivot.SetParent(bank, false);
                Vector3 center = bounds.center;
                if (glass) center.y = bounds.max.y;
                pivot.position = center;
                var copy = UnityEngine.Object.Instantiate(renderer.gameObject, pivot, true);
                copy.name = renderer.name;
                renderer.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);

                if (glass)
                    pivot.localScale = new Vector3(1f, (bounds.max.y - openingTop) / bounds.size.y, 1f);
                else
                {
                    pivot.localScale = new Vector3(1f, 1f, .65f / .3f);
                    pivot.position -= bank.forward * .27f;
                }
            }
        }

        // Caja de colisión de una hoja de puerta, en el espacio de su bisagra para que gire con ella.
        private static void LeafCollider(Transform leaf)
        {
            var bounds = new Bounds();
            bool found = false, legacyFrame = false;
            foreach (var filter in leaf.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.name.StartsWith("Detail_", StringComparison.Ordinal)
                    || filter.name.Contains("Handle") || filter.name.StartsWith("DoorBar_", StringComparison.Ordinal)) continue;
                if (filter.name.StartsWith("DoorFrame_", StringComparison.Ordinal))
                {
                    // El borde superior importado rebasa el dintel por 2 cm.
                    filter.transform.position -= Vector3.up * .045f;
                    legacyFrame = true;
                }
                var mesh = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3((corner & 1) == 0 ? mesh.min.x : mesh.max.x,
                        (corner & 2) == 0 ? mesh.min.y : mesh.max.y, (corner & 4) == 0 ? mesh.min.z : mesh.max.z);
                    point = leaf.InverseTransformPoint(filter.transform.TransformPoint(point));
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
            if (!found) throw new InvalidOperationException("La hoja no tiene geometría de colisión: " + leaf.name);
            if (legacyFrame)
            {
                // En los locales anteriores, la bisagra coincide con la jamba. Dejar libre ese pequeño tramo
                // permite girar a ambos lados sin que el grosor de la caja bloquee la propia bisagra.
                float gap = Mathf.Min(bounds.size.x * .18f, .14f / leaf.TransformVector(Vector3.right).magnitude);
                bounds.center += Vector3.right * (Mathf.Sign(bounds.center.x) * gap * .5f);
                bounds.size -= Vector3.right * gap;
            }
            var box = leaf.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        public static GameObject CarModel(string id) => AssetDatabase.LoadAssetAtPath<GameObject>(City25Paths.Vehicles + "/" + id + ".fbx") ?? throw new FileNotFoundException("Falta el auto", id);

        internal static string TrafficCarPath(string id) => City25Paths.Vehicles + "/Fuel/" + id + ".fbx";
        internal const string FuelNozzlePath = City25Paths.Vehicles + "/Fuel/Prop_FuelNozzle.fbx";

        // Auto estacionado y libre: se puede entrar con E (DrivableCar sin conductor) y manejarlo. Usa el modelo con
        // puertas y asientos (el de tráfico); la puerta del conductor, el volante, las ruedas, el piso de la cabina y las
        // marcas de asiento quedan como piezas propias y las otras ~120 se juntan en una malla por material (unas 20).
        // Las luces y el tablero van apagados. Pintura fija según su posición. Se regenera con la ciudad.
        internal static GameObject MakeParked(string id, CarPalette palette, string output, string prefabName = null)
        {
            var root = new GameObject(id);
            try
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(TrafficCarPath(id));
                // Copia suelta (no instancia de prefab): Unity no deja sacar hijos de una instancia, y la puerta, las
                // ruedas y el volante tienen que pasar a la raíz antes de borrar el modelo.
                var model = source != null ? UnityEngine.Object.Instantiate(source) : (GameObject)PrefabUtility.InstantiatePrefab(CarModel(id));
                model.transform.SetParent(root.transform, false);
                var bounds = Bounds(root);
                var drive = source != null ? DriveParts(model) : null;
                var groups = new Dictionary<Material, List<CombineInstance>>();
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (drive != null && drive.Keeps(renderer.transform)) continue; // se mueve: queda como pieza propia
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    var mesh = filter.sharedMesh;
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < Mathf.Min(mesh.subMeshCount, materials.Length); i++)
                    {
                        if (materials[i] == null) continue;
                        if (!groups.TryGetValue(materials[i], out var parts)) groups[materials[i]] = parts = new List<CombineInstance>();
                        parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = root.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix });
                    }
                }
                drive?.MoveOut(root.transform);
                UnityEngine.Object.DestroyImmediate(model);
                if (drive != null && !drive.Survived)
                    throw new InvalidOperationException($"{id}: la puerta, las ruedas o el volante se borraron con el modelo.");
                // Las piezas sueltas (puerta con su espejo, ruedas, volante) también van con las luces apagadas.
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(m => m != null ? LightsOff(m, output) : null).ToArray();
                foreach (var group in groups)
                {
                    var combined = new Mesh { name = (prefabName ?? id) + "_" + group.Key.name, indexFormat = IndexFormat.UInt32 };
                    combined.CombineMeshes(group.Value.ToArray(), true, true);
                    FlatMaterialLibrary.EnsureFolder(output + "/Art");
                    AssetDatabase.CreateAsset(combined, output + "/Art/" + combined.name + ".asset");
                    var part = new GameObject(group.Key.name);
                    part.transform.SetParent(root.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = combined;
                    part.AddComponent<MeshRenderer>().sharedMaterial = LightsOff(group.Key, output);
                }
                var box = root.AddComponent<BoxCollider>(); box.center = bounds.center; box.size = bounds.size;
                if (drive != null)
                {
                    var body = root.AddComponent<Rigidbody>(); body.isKinematic = true; body.interpolation = RigidbodyInterpolation.None;
                    foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = City25Traffic.VehicleLayer;
                    root.AddComponent<DrivableCar>().Configure(City25Traffic.DrivingSettings(), drive.Wheels, drive.Radius, drive.Seat,
                        drive.Grip, drive.SteeringWheel, drive.Door, drive.Access, drive.Floor, null);
                    // Atropello: daña a las personas que toca mientras lo maneja un jugador.
                    root.AddComponent<CarImpact>();
                    // Choques: estacionado sale empujado; manejado reparte el golpe con el otro auto.
                    root.AddComponent<CarShove>();
                    root.AddComponent<CarCrash>();
                    root.AddComponent<CarDamage>(); // vidrios que se rompen y carrocería con vida
                    // Volcado o caído bajo el nivel de la calle: vuelve al último lugar seguro.
                    root.AddComponent<CarRecovery>();
                }
                root.AddComponent<CarAppearance>().Configure(palette, false, PaintRenderers(root, id), null);
                FlatMaterialLibrary.EnsureFolder(output + "/Prefabs");
                return PrefabUtility.SaveAsPrefabAsset(root, output + "/Prefabs/" + (prefabName ?? id + "_Estacionado") + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // Piezas del modelo que un auto manejable necesita sueltas (se mueven o marcan lugares); null si le falta alguna.
        private static ParkedDriveParts DriveParts(GameObject model)
        {
            var seat = Optional(model, "Seat_Driver");
            var grip = Optional(model, "SteeringGrip");
            var door = Optional(model, "Door_FL");
            var access = Optional(model, "DoorAccess_FL");
            var floor = Optional(model, "CabinFloor");
            var parts = model.GetComponentsInChildren<Transform>(true);
            var wheels = parts.Where(t => t.name.StartsWith("Wheel_", StringComparison.Ordinal)).ToArray();
            if (wheels.Length != 4) wheels = parts.Where(t => t.name.StartsWith("Tire_", StringComparison.Ordinal)).ToArray();
            if (seat == null || grip == null || door == null || access == null || floor == null || floor.GetComponent<Renderer>() == null || wheels.Length != 4)
                return null;
            float radius = wheels[0].GetComponentsInChildren<Renderer>(true).Where(t => t.name.StartsWith("Tire_", StringComparison.Ordinal))
                .Select(t => t.bounds.extents.y).DefaultIfEmpty(.34f).Max();
            var steering = parts.FirstOrDefault(t => t.name.StartsWith("SteeringWheel", StringComparison.Ordinal));
            return new ParkedDriveParts(wheels, radius, seat, grip, steering, door, access, floor.GetComponent<Renderer>());
        }

        private sealed class ParkedDriveParts
        {
            public readonly Transform[] Wheels;
            public readonly float Radius;
            public readonly Transform Seat, Grip, SteeringWheel, Door, Access;
            public readonly Renderer Floor;
            private readonly Transform[] loose;

            public ParkedDriveParts(Transform[] wheels, float radius, Transform seat, Transform grip, Transform steeringWheel,
                Transform door, Transform access, Renderer floor)
            {
                Wheels = wheels; Radius = radius; Seat = seat; Grip = grip; SteeringWheel = steeringWheel; Door = door; Access = access; Floor = floor;
                loose = wheels.Concat(new[] { seat, grip, steeringWheel, door, access, floor.transform }).Where(t => t != null).ToArray();
            }

            // Siguen vivas después de borrar el modelo (las piezas que se sacaron a tiempo).
            public bool Survived => loose.All(part => part != null && part.parent != null && part.root != part);

            // La malla está dentro de una pieza suelta (la puerta con su manija, una rueda, el volante, el piso).
            public bool Keeps(Transform part) => loose.Any(part.IsChildOf);

            // Saca las piezas sueltas del modelo antes de borrarlo, en el mismo lugar (las anidadas siguen con su padre).
            public void MoveOut(Transform root)
            {
                foreach (var part in loose)
                    if (!loose.Any(other => other != part && part.IsChildOf(other))) part.SetParent(root, true);
            }
        }

        // Copia sin emisión de los materiales que brillan (faros, pilotos, intermitentes, pantallas): un auto estacionado está apagado.
        private static Material LightsOff(Material material, string output)
        {
            if (!material.IsKeywordEnabled("_EMISSION")) return material;
            string path = output + "/Materials/" + material.name + "_Apagado.mat";
            var off = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (off != null) return off;
            FlatMaterialLibrary.EnsureFolder(output + "/Materials");
            off = new Material(material) { name = material.name + "_Apagado" };
            off.DisableKeyword("_EMISSION");
            off.SetColor("_EmissionColor", Color.black);
            off.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            AssetDatabase.CreateAsset(off, path);
            return off;
        }

        // Blender exige nombres únicos en todo el archivo: desde el segundo auto las piezas llegan como «Seat_Driver.001».
        public static Transform Part(GameObject root, string name)
            => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name || t.name.StartsWith(name + ".", StringComparison.Ordinal))
               ?? throw new InvalidOperationException($"{root.name}: falta la pieza {name} en el modelo del auto.");

        private static Transform Optional(GameObject root, string name)
            => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name || t.name.StartsWith(name + ".", StringComparison.Ordinal));

        public static Renderer[] PaintRenderers(GameObject root, string id)
            => FixedLivery.Contains(id) ? Array.Empty<Renderer>() : WithMaterial(root.transform, "Alarma_Paint_");

        public static Renderer[] WithMaterial(Transform root, string prefix)
            => root.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterial != null && r.sharedMaterial.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

        // Paleta editable en Party/Data: colores de pintura y de las personas dentro de los autos.
        private static CarPalette CarColors()
        {
            var palette = AssetDatabase.LoadAssetAtPath<CarPalette>(Palette);
            if (palette != null) return palette;
            palette = ScriptableObject.CreateInstance<CarPalette>();
            Color[] Hex(params string[] values) => values.Select(v => ColorUtility.TryParseHtmlString("#" + v, out Color c) ? c : Color.white).ToArray();
            palette.Configure(Hex("D9534A", "2F9C8F", "4F5D6B", "A33B32", "ECECE6", "2D5FD0", "1E252C", "C9D2D6", "E6BB55", "579267", "8E5BB0", "F08A3C", "3E6FB0", "6B4F3A"));
            AssetDatabase.CreateAsset(palette, Palette);
            return palette;
        }

        public static Bounds Bounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        internal static void Configure(string path, bool collider, bool useSourceMaterialNames = false, bool normalMaps = false, bool readable = false)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path) ?? throw new InvalidOperationException("No se importó " + path);
            // Los modelos con relieves de textura necesitan tangentes. El suelo las calcula al proyectar sus UV.
            var tangents = normalMaps ? ModelImporterTangents.CalculateMikk : ModelImporterTangents.None;
            bool ready = !importer.importAnimation && importer.importTangents == tangents && importer.addCollider == collider
                && !importer.importCameras && !importer.importLights && Mathf.Approximately(importer.globalScale, 1f);
            bool materialsReady = importer.materialName == ModelImporterMaterialName.BasedOnMaterialName
                && importer.materialLocation == ModelImporterMaterialLocation.InPrefab
                && importer.materialImportMode == ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            if (readable && !importer.isReadable) ready = false;
            if (ready && (!useSourceMaterialNames || materialsReady)) return;
            if (readable) importer.isReadable = true;
            importer.importAnimation = false; importer.importTangents = tangents; importer.addCollider = collider;
            importer.importCameras = false; importer.importLights = false; importer.globalScale = 1f;
            if (useSourceMaterialNames && !materialsReady)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            }
            importer.SaveAndReimport();
        }

        private static GameObject MakePrefab(KitPiece piece, string modelPath, Material[] lamps, string output)
        {
            var root = new GameObject(piece.id);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
                model.transform.SetParent(root.transform, false);
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                var bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                // El kit sale de Blender con el ancho en X y el fondo en Z: si no coincide, los ejes cambiaron y la ciudad quedaría girada.
                if (piece.group == "building" && (Mathf.Abs(bounds.size.x - piece.width) > .3f || Mathf.Abs(bounds.size.z - piece.depth) > .3f))
                    throw new InvalidOperationException($"{piece.id}: medidas {bounds.size} distintas de kit.json ({piece.width} × {piece.depth}).");
                AddCollider(root, piece, bounds);
                if (piece.kind == "signal") AddLamps(root, lamps);
                return PrefabUtility.SaveAsPrefabAsset(root, output + "/Prefabs/" + piece.id + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // Ópticas circulares y viseras sobre el frente del cabezal.
        private static void AddLamps(GameObject root, Material[] lamps)
        {
            var details = AssetDatabase.LoadAssetAtPath<GameObject>(City25Paths.Details + "/SignalFaces.fbx");
            var assembly = (GameObject)PrefabUtility.InstantiatePrefab(details, root.transform);
            foreach (var renderer in assembly.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            var red = Part(assembly, "Lens_Red").GetComponent<Renderer>();
            var yellow = Part(assembly, "Lens_Yellow").GetComponent<Renderer>();
            var green = Part(assembly, "Lens_Green").GetComponent<Renderer>();
            red.sharedMaterial = yellow.sharedMaterial = green.sharedMaterial = lamps[0];
            root.AddComponent<TrafficLightHead>().ConfigureLamps(red, yellow, green, lamps[0], lamps[1], lamps[2], lamps[3]);
        }

        // Apagada, roja, amarilla y verde; sin iluminación para que brillen de día.
        private static Material[] LampMaterials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? throw new InvalidOperationException("No se encontró URP/Unlit.");
            var colors = new[] { ("Off", new Color(.1f, .1f, .11f)), ("Red", new Color(1f, .12f, .08f)), ("Yellow", new Color(1f, .72f, .08f)), ("Green", new Color(.15f, 1f, .4f)) };
            return colors.Select(c =>
            {
                string path = City25Paths.Kit + "/Materials/Signal_Lamp_" + c.Item1 + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(shader) { name = "Signal_Lamp_" + c.Item1 }; AssetDatabase.CreateAsset(m, path); }
                m.shader = shader; m.enableInstancing = true; m.SetColor("_BaseColor", c.Item2); EditorUtility.SetDirty(m);
                return m;
            }).ToArray();
        }

        private static void AddCollider(GameObject root, KitPiece piece, Bounds bounds)
        {
            switch (piece.kind)
            {
                case "tree":
                    var trunk = root.AddComponent<CapsuleCollider>(); trunk.center = new Vector3(0f, 2f, 0f); trunk.radius = .35f; trunk.height = 4f;
                    break;
                case "lamp":
                case "signal":
                    // El poste está detrás del centro; el brazo cuelga hacia +Z sobre la calzada.
                    var pole = root.AddComponent<BoxCollider>(); pole.center = new Vector3(0f, bounds.size.y / 2f, bounds.min.z + .15f); pole.size = new Vector3(.3f, bounds.size.y, .3f);
                    break;
                case "playground":
                case "basketballcourt":
                    break; // se puede caminar por encima
                case "busstop":
                case "kiosk":
                case "billboard":
                case "yard":
                case "yardsign":
                case "gasstation":
                case "parking":
                case "forklift":
                case "junk":
                    // Colisión con la forma real: se entra bajo el techo de la parada y de la gasolinera, por el portón
                    // del antejardín, entre los pilares de un cartel o entre las islas de surtidores.
                    foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true)) filter.gameObject.AddComponent<MeshCollider>();
                    break;
                case "stopsign":
                case "yieldsign":
                case "speedsign":
                    var post = root.AddComponent<BoxCollider>(); post.center = new Vector3(bounds.center.x, bounds.size.y / 2f, bounds.center.z); post.size = new Vector3(.15f, bounds.size.y, .15f);
                    break;
                case "bollards":
                    foreach (float x in new[] { -1.2f, 0f, 1.2f })
                    {
                        var bollard = root.AddComponent<BoxCollider>(); bollard.center = new Vector3(bounds.center.x + x, bounds.size.y / 2f, bounds.center.z); bollard.size = new Vector3(.2f, bounds.size.y, .2f);
                    }
                    break;
                default:
                    var box = root.AddComponent<BoxCollider>(); box.center = bounds.center; box.size = bounds.size;
                    break;
            }
        }
    }
}
