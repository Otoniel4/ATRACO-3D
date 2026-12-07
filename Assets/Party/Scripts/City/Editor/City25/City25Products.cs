using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.CityLife.Editor;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Importación repetible: conserva GUID y asigna materiales URP a los modelos aprobados.
    internal static class City25Products
    {
        private const string Root = "Assets/Party/Art/Props/ShopObjects";
        internal const string RetailCatalogPath = Root + "/retail_catalog.json";
        [Serializable] private sealed class Catalog { public Entry[] items; public Finish[] materials; public RestaurantMenu[] menus; }
        [Serializable] internal sealed class RestaurantMenu
        {
            public string name, subtitle, accent;
            public string[] products;
        }
        [Serializable] private sealed class Entry
        {
            public string id, shop, label, gripFrom;
            public Vector3 support, right, left, fingers, normal, leftFingers, leftNormal;
            public float curl;
            public bool twoHands, tryOn;
        }
        [Serializable] private sealed class Finish { public string name; public Color color; public float metallic, roughness; }
        internal const string HandPoses = "Assets/Party/Art/Characters/Animations/hand_poses.json";
        [Serializable] private sealed class HandCatalog { public Grip[] poses; public GripUse[] objects; }
        [Serializable] private sealed class Grip
        {
            public string id;
            public float[] thumb, index, middle, ring, pinky;
            public bool authoredContact, palmSupport, verifyGrip, surfaceGrip;
            public float thumbLift;
            public Vector3 beltPalm;
        }
        [Serializable] private sealed class GripUse { public string id, pose; }

        public static ShopProductDefinition[] Load(string business)
        {
            var catalog = ReadCatalog("catalog");
            CreateFinishes(catalog);
            var hands = LoadHandPoses(out _);
            var products = catalog.items.Where(e => e.shop == business).Select(e => Prepare(e, catalog, hands));
            if (!(business is "supermercado" or "minimarket" or "joyeria")) return products.ToArray();
            string family = business == "joyeria" ? "joyeria" : "mercaderia";
            var retail = ReadCatalog("retail_catalog");
            CreateFinishes(retail);
            return products.Concat(retail.items.Where(e => e.shop == family).Select(e => Prepare(e, retail, hands))).ToArray();
        }

        public static (RestaurantMenu[] Menus, ShopProductDefinition[] Products) LoadRestaurantMenus()
        {
            var food = ReadCatalog("restaurant_menus");
            CreateFinishes(food);
            var hands = LoadHandPoses(out _);
            var products = food.items.Select(entry => Prepare(entry, food, hands)).ToList();
            var original = ReadCatalog("catalog");
            CreateFinishes(original);
            var pizza = Prepare(original.items.Single(entry => entry.id == "Pizza"), original, hands);
            pizza.DisplayName = "Pizza familiar";
            EditorUtility.SetDirty(pizza);
            products.Add(pizza);
            return (food.menus, products.ToArray());
        }

        private static Catalog ReadCatalog(string name)
        {
            var source = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/" + name + ".json");
            if (source == null) throw new InvalidOperationException("Falta el catálogo de objetos " + name + ".");
            return JsonUtility.FromJson<Catalog>(source.text);
        }

        private static void CreateFinishes(Catalog catalog)
        {
            EnsureFolder(Root + "/Materials"); EnsureFolder(Root + "/Definitions");
            foreach (var finish in catalog.materials)
            {
                string path = Root + "/Materials/" + finish.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetColor("_BaseColor", finish.color);
                material.SetFloat("_Metallic", finish.metallic);
                material.SetFloat("_Smoothness", 1f - finish.roughness);
                EditorUtility.SetDirty(material);
            }
        }

        // Un asset por pose (ShopObjects/HandPoses) y, por objeto, la pose que le toca. Sin el archivo, los objetos
        // quedan con el cierre parejo de siempre.
        internal static Dictionary<string, HandPose> LoadHandPoses(out Dictionary<string, HandPose> poses)
        {
            var uses = new Dictionary<string, HandPose>();
            poses = new Dictionary<string, HandPose>();
            var source = AssetDatabase.LoadAssetAtPath<TextAsset>(HandPoses);
            if (source == null) { Debug.LogWarning("Falta " + HandPoses + ": las manos usan el cierre parejo."); return uses; }
            var data = JsonUtility.FromJson<HandCatalog>(source.text);
            EnsureFolder(Root + "/HandPoses");
            foreach (var grip in data.poses)
            {
                string path = Root + "/HandPoses/" + grip.id + ".asset";
                var pose = AssetDatabase.LoadAssetAtPath<HandPose>(path);
                if (pose == null) { pose = ScriptableObject.CreateInstance<HandPose>(); AssetDatabase.CreateAsset(pose, path); }
                pose.Id = grip.id;
                pose.AuthoredContact = grip.authoredContact;
                pose.PalmSupport = grip.palmSupport;
                pose.VerifyGrip = grip.verifyGrip;
                pose.SurfaceGrip = grip.surfaceGrip;
                pose.ThumbLift = grip.thumbLift;
                pose.BeltPalm = grip.beltPalm;
                pose.Thumb = Angles(grip.thumb); pose.Index = Angles(grip.index); pose.Middle = Angles(grip.middle);
                pose.Ring = Angles(grip.ring); pose.Pinky = Angles(grip.pinky);
                EditorUtility.SetDirty(pose);
                poses[grip.id] = pose;
            }
            foreach (var use in data.objects)
                if (poses.TryGetValue(use.pose, out var pose)) uses[use.id] = pose;
            return uses;
        }

        private static Vector3 Angles(float[] joints)
        {
            if (joints == null || joints.Length != HandPose.Joints) throw new InvalidOperationException("Cada dedo de una pose de mano lleva " + HandPose.Joints + " ángulos.");
            return new Vector3(joints[0], joints[1], joints[2]);
        }

        private static ShopProductDefinition Prepare(Entry entry, Catalog catalog, System.Collections.Generic.Dictionary<string, HandPose> hands)
        {
            string modelPath = Root + "/" + entry.id + ".fbx";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Falta el modelo " + modelPath);
            // Blender exporta estos FBX en centímetros con el objeto a escala 100: sin la escala del archivo, una botella
            // de 25 cm mide 25 m en Unity.
            bool changed = importer.importAnimation || importer.addCollider || !importer.useFileScale || !Mathf.Approximately(importer.globalScale, 1f);
            importer.importAnimation = false; importer.addCollider = false; importer.useFileScale = true; importer.globalScale = 1f;
            var mappings = importer.GetExternalObjectMap();
            foreach (var finish in catalog.materials)
            {
                var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), finish.name);
                var material = PackageFinish(entry.id, finish.name)
                    ?? AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + finish.name + ".mat");
                if (!mappings.TryGetValue(key, out var previous) || previous != material)
                { importer.AddRemap(key, material); changed = true; }
            }
            if (changed) importer.SaveAndReimport();
            string path = Root + "/Definitions/" + entry.id + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<ShopProductDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ShopProductDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }
            definition.Id = entry.id; definition.Business = entry.shop;
            definition.DisplayName = string.IsNullOrWhiteSpace(entry.label) ? entry.id : entry.label;
            definition.Model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            definition.Support = entry.support; definition.RightGrip = entry.right; definition.LeftGrip = entry.left;
            definition.Fingers = entry.fingers; definition.PalmNormal = entry.normal;
            definition.LeftFingers = entry.leftFingers; definition.LeftNormal = entry.leftNormal;
            definition.FingerCurl = entry.curl; definition.TwoHands = entry.twoHands; definition.CanTryOn = entry.tryOn;
            string grip = string.IsNullOrEmpty(entry.gripFrom) ? entry.id : entry.gripFrom;
            definition.Hand = hands.TryGetValue(grip, out var hand) ? hand : null;
            CalibrateImportedAnchors(definition);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        private static Material PackageFinish(string product, string source)
        {
            string folder = Root + "/Materials";
            if (product == "LataCola" && source == "R44_red")
                return City25MarketFinishes.Finish(folder, "Cola aluminio lacado", new Color(.68f, .065f, .04f), .34f, .57f, 4);
            if (product == "Aceite" && source == "R44_green")
                return City25MarketFinishes.Finish(folder, "Aceite botella oliva", new Color(.24f, .36f, .08f), .06f, .58f, 1);
            if (product == "Aceite" && source == "R44_cream")
                return City25MarketFinishes.Finish(folder, "Aceite papel impreso", new Color(.91f, .82f, .56f), 0f, .28f, 3);
            if (product == "Cereal" && source == "R44_blue")
                return City25MarketFinishes.Finish(folder, "Cereal cartón impreso", new Color(.10f, .25f, .56f), 0f, .23f, 0);
            if (product == "Cereal" && source == "R44_cream")
                return City25MarketFinishes.Finish(folder, "Cereal etiqueta", new Color(.94f, .85f, .64f), 0f, .20f, 3);
            return null;
        }

        // Lee el FBX ya importado: no supone que Blender y Unity conservan el signo del eje lateral.
        private static void CalibrateImportedAnchors(ShopProductDefinition definition)
        {
            var root = definition.Model.transform;
            var anchors = root.GetComponentsInChildren<Transform>(true);
            Vector3 Read(string name)
            {
                var matches = anchors.Where(t => BlenderAssetNames.Matches(t.name, name)).ToArray();
                if (matches.Length != 1) throw new InvalidOperationException(definition.Id + ": se esperaba un marcador " + name +
                    ", encontrados " + matches.Length + ". Nombres: " + string.Join(", ", anchors.Select(t => t.name)));
                var anchor = matches[0];
                return root.localRotation * Vector3.Scale(root.InverseTransformPoint(anchor.position), root.lossyScale);
            }
            definition.Support = Read("Support");
            definition.RightGrip = Read("Grip_R");
            definition.LeftGrip = Read("Grip_L");
            float side = Mathf.Sign(definition.RightGrip.x - definition.LeftGrip.x);
            definition.PalmNormal = new Vector3(definition.PalmNormal.x * side, definition.PalmNormal.y, definition.PalmNormal.z);
            definition.LeftNormal = new Vector3(definition.LeftNormal.x * side, definition.LeftNormal.y, definition.LeftNormal.z);
            if (anchors.Any(t => BlenderAssetNames.Matches(t.name, "GripNormal_R")))
            {
                definition.Fingers = (Read("GripForward_R") - definition.RightGrip).normalized;
                definition.PalmNormal = (Read("GripNormal_R") - definition.RightGrip).normalized;
                definition.LeftFingers = (Read("GripForward_L") - definition.LeftGrip).normalized;
                definition.LeftNormal = (Read("GripNormal_L") - definition.LeftGrip).normalized;
            }
            if (definition.Id == "Vaso") definition.RightGrip = new Vector3(.033f * side, .07f, definition.Support.z);
            if (definition.Id == "LataCola")
            {
                definition.RightGrip.y = definition.Support.y + .058f;
                definition.LeftGrip.y = definition.RightGrip.y;
            }
            if (definition.Id == "Cereal")
            {
                // Sujetar los cantos, lejos de los sellos superior e inferior del cartón.
                definition.RightGrip.x = definition.Support.x + .0525f * side;
                definition.LeftGrip.x = definition.Support.x - .0525f * side;
            }
            if (definition.Hand?.SurfaceGrip == true)
            {
                bool scarf = definition.Id == "Chalina";
                float edge = scarf ? .036f : .039f;
                float height = scarf ? .006f : .005f;
                float palmTilt = scarf ? .33f : .35f;
                definition.RightGrip += new Vector3(-edge * side, height, 0f);
                definition.LeftGrip += new Vector3(edge * side, height, 0f);
                definition.Fingers.y = definition.LeftFingers.y = scarf ? .04f : .03f;
                definition.Fingers.Normalize();
                definition.LeftFingers.Normalize();
                definition.PalmNormal = new Vector3(Mathf.Sign(definition.PalmNormal.x) * palmTilt, .96f, definition.PalmNormal.z).normalized;
                definition.LeftNormal = new Vector3(Mathf.Sign(definition.LeftNormal.x) * palmTilt, .96f, definition.LeftNormal.z).normalized;
            }
            if (definition.Id == "Cinturon" && definition.Hand?.AuthoredContact == true)
            {
                // La pinza toma el borde del rollo por el lado opuesto al cierre metálico.
                definition.RightGrip = definition.LeftGrip = definition.Hand.BeltPalm;
                definition.Fingers = new Vector3(.33192f, -.22506f, .91606f);
                definition.PalmNormal = new Vector3(-.90045f, -.365f, .23659f);
            }
            if (definition.Business == "joyeria") definition.RightGrip = definition.Support - Vector3.up * .004f;
            if (definition.Hand?.PalmSupport == true)
            {
                // El apoyo es bajo la pieza, aunque el FBX tenga los ejes del agarre lateral original.
                definition.PalmNormal = Vector3.up;
                definition.Fingers = Vector3.forward;
                definition.RightGrip = definition.Support - Vector3.up * (definition.Id switch
                {
                    "BrocheAurora" => .010f,
                    "GemelosOnix" => .012f,
                    _ => .008f
                });
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static void BankDisplay(Transform parent, ShopProductDefinition[] products, Vector3 center)
        {
            foreach (var definition in products.Where(p => p.Id != "Sobre"))
            {
                var item = UnityEngine.Object.Instantiate(definition.Model, parent);
                item.name = "Objeto_" + definition.Id;
                item.transform.localPosition = center + new Vector3(definition.Id == "Lingote" ? -.55f : .55f, 0f, -.30f) - definition.Support;
                item.AddComponent<ShopProductInstance>().Definition = definition;
            }
        }
    }

    // Acabados propios del supermercado, compartidos por todas sus cajas.
    internal static class City25MarketFinishes
    {
        public static void Apply(GameObject market, string output)
        {
            string folder = output + "/MarketFinishes";
            FlatMaterialLibrary.EnsureFolder(folder);
            var rubber = Finish(folder, "Caucho", new Color(.16f, .19f, .19f), 0f, .22f, 0);
            var steel = Finish(folder, "Acero", new Color(.57f, .63f, .65f), .52f, .43f, 1);
            var wood = Finish(folder, "Madera", new Color(.52f, .33f, .19f), 0f, .29f, 2);
            var reader = Finish(folder, "Lector", new Color(.12f, .47f, .54f), .12f, .68f, 3);
            foreach (var renderer in market.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = renderer.gameObject.name;
                Material finish = name.StartsWith("LaneBelt", StringComparison.Ordinal) ? rubber
                    : name.StartsWith("LaneScanner", StringComparison.Ordinal) ? reader
                    : name.StartsWith("LaneCounter", StringComparison.Ordinal) || name.StartsWith("LaneBagging", StringComparison.Ordinal) ? steel
                    : name.StartsWith("ProduceTable", StringComparison.Ordinal) || name.StartsWith("ProduceCrate", StringComparison.Ordinal) ? wood
                    : null;
                if (finish != null) renderer.sharedMaterial = finish;
            }
        }

        public static void MarkHandlingArea(Transform workspace, string output)
        {
            var deposit = Finish(output + "/MarketFinishes", "Guía depósito", new Color(.84f, .55f, .18f), 0f, .28f, 0);
            var pickup = Finish(output + "/MarketFinishes", "Guía recogida", new Color(.25f, .66f, .49f), 0f, .28f, 0);
            Vector3 drop = workspace.position + workspace.right * .055f + workspace.forward * CounterExchange.SupermarketDepositDepth;
            Vector3 collect = workspace.position - workspace.right * .14f + workspace.forward * .055f;
            Mark(workspace, drop, deposit);
            Mark(workspace, collect, pickup);
        }

        private static void Mark(Transform workspace, Vector3 point, Material finish)
        {
            var guide = GameObject.CreatePrimitive(PrimitiveType.Cube);
            guide.name = finish.name;
            UnityEngine.Object.DestroyImmediate(guide.GetComponent<Collider>());
            guide.transform.SetParent(workspace, false);
            guide.transform.SetPositionAndRotation(point - Vector3.up * .002f, workspace.rotation);
            guide.transform.localScale = new Vector3(.14f, .003f, .14f);
            guide.GetComponent<MeshRenderer>().sharedMaterial = finish;
        }

        internal static Material Finish(string folder, string name, Color color, float metallic, float smoothness, int pattern)
        {
            string texturePath = folder + "/" + name + "_Color.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                const int size = 128;
                texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color[size * size];
                var random = new System.Random(720 + pattern);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float noise = (float)random.NextDouble() - .5f;
                        float stripe = Mathf.Sin(y * 2f * Mathf.PI / size * (pattern == 2 ? 9f : 32f));
                        float variation = pattern == 0 ? stripe * .035f + noise * .12f
                            : pattern == 1 ? stripe * .055f + noise * .035f
                            : pattern == 2 ? Mathf.Sin(y * Mathf.PI / 8f + Mathf.Sin(x * Mathf.PI / 32f)) * .09f + noise * .06f
                            : pattern == 4 ? (y < 13 || y > 115 ? .28f : stripe * .04f + noise * .04f)
                            : (x < 5 || y < 5 || x >= size - 5 || y >= size - 5) ? -.32f : stripe * .05f;
                        Color sample = color * (1f + variation);
                        sample.a = 1f;
                        pixels[y * size + x] = sample;
                    }
                texture.SetPixels(pixels);
                texture.Apply(true, true);
                AssetDatabase.CreateAsset(texture, texturePath);
            }
            string materialPath = folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
