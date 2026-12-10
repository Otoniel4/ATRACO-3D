using System;
using System.Linq;
using Alarma.City.Playtest.Editor;
using Alarma.AI.CityLife;
using Alarma.Core.Editor;
using Alarma.Heist.Alert;
using Alarma.Heist.Vault;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Instala la bóveda en el Banco Central (build_bank_vault.py): reja con lector, puerta blindada, tres estantes de
    // botín y la tarjeta de acceso en el escritorio de la gerencia. El modelo viene en el marco del banco: se cuelga en
    // su origen, como las plantas altas.
    internal static class City25BankVault
    {
        internal const string ModelPath = City25Paths.Details + "/Boveda_Banco.fbx";
        private const string Key = "banco_boveda";
        // Grados de apertura en el eje vertical de Unity (la reja queda contra el muro; la puerta, hacia adentro).
        private const float GateAngle = 165f, DoorAngle = 100f;

        public static void Install(City25World.Result world)
        {
            var bank = world.Places.Where(p => p.data.place.kind == "banco").Select(p => p.instance.transform).SingleOrDefault();
            if (bank == null) return;
            var settings = LootAssets.Settings();
            var noise = EventAssets.Noise();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath)
                ?? throw new InvalidOperationException("Falta la bóveda del banco: " + ModelPath);
            var vault = (GameObject)PrefabUtility.InstantiatePrefab(model);
            vault.transform.SetParent(bank, false);
            var parts = vault.GetComponentsInChildren<Transform>(true);
            Transform Part(string name) => parts.FirstOrDefault(t => t.name == name) ?? throw new InvalidOperationException("La bóveda no trae " + name);

            // Muros, reja y puerta son sólidos; el botín y los detalles, no.
            foreach (var filter in vault.GetComponentsInChildren<MeshFilter>())
            {
                bool loose = filter.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("VaultLoot_", StringComparison.Ordinal)
                    || t.name.StartsWith("Panic", StringComparison.Ordinal) || t.name.StartsWith("AlarmBeacon", StringComparison.Ordinal));
                if (!loose && !filter.name.StartsWith("Detail_", StringComparison.Ordinal))
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }

            var gatePivot = Part("GatePivot");
            var led = Part("CardReaderLed").GetComponent<Renderer>();
            var reader = Part("CardReader");
            // Zona de [E] y del hackeo: cubre la reja y el lector, por delante de los barrotes.
            var gateHolder = new GameObject("Reja de la bóveda (lector)");
            gateHolder.transform.SetParent(vault.transform, false);
            var gateBounds = new Bounds(gatePivot.position, Vector3.zero);
            foreach (var r in gatePivot.GetComponentsInChildren<Renderer>()) gateBounds.Encapsulate(r.bounds);
            gateBounds.Encapsulate(reader.GetComponent<Renderer>().bounds);
            gateHolder.transform.position = gateBounds.center;
            var zone = gateHolder.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.size = LocalSize(gateHolder.transform, gateBounds.size + Vector3.one * .2f);
            var gate = gateHolder.AddComponent<KeycardGate>();
            gate.Configure(Key, gatePivot, GateAngle, led, zone);

            var doorPivot = Part("VaultDoorPivot");
            var door = doorPivot.gameObject.AddComponent<VaultDoor>();
            door.Configure(settings, noise, gate, doorPivot, DoorAngle);

            foreach (var (node, label) in new[] { ("VaultLoot_Back", "Fajos de billetes"), ("VaultLoot_Pallet", "Fajos de billetes"), ("VaultLoot_Left", "Lingotes de oro") })
            {
                var holder = Part(node);
                var pieces = holder.Cast<Transform>().Where(t => t.name.StartsWith("LootPiece", StringComparison.Ordinal)).ToArray();
                var bounds = new Bounds(pieces[0].GetComponentInChildren<Renderer>().bounds.center, Vector3.zero);
                foreach (var r in holder.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                var trigger = new GameObject("Estante de la bóveda (robable)");
                trigger.transform.SetParent(holder, false);
                trigger.transform.position = bounds.center;
                var box = trigger.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = LocalSize(trigger.transform, bounds.size + Vector3.one * .1f);
                holder.gameObject.AddComponent<VaultLoot>().Configure(settings, door, label, pieces);
            }

            // Luz fría dentro de la bóveda: el oro y los fajos se ven al abrir.
            var light = new GameObject("Luz de la bóveda").AddComponent<Light>();
            light.transform.SetParent(vault.transform, false);
            light.transform.position = Part("VaultCeiling").GetComponent<Renderer>().bounds.center + Vector3.down * .5f;
            light.type = LightType.Point;
            light.color = new Color(.85f, .92f, 1f);
            light.range = 4.5f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;

            OpenStaffDoors(bank);

            // Botón de pánico: los cuatro bajo el mostrador y la baliza se encienden juntos.
            var lamps = parts.Where(t => t.name.StartsWith("PanicLamp", StringComparison.Ordinal) || t.name.StartsWith("AlarmBeaconLamp", StringComparison.Ordinal))
                .Select(t => t.GetComponent<Renderer>()).Where(r => r != null).ToArray();
            vault.AddComponent<PanicButton>().Configure(EventAssets.Intimidations(), EventAssets.CrimeReports(), EventAssets.Wanted(), lamps, 14f);

            // Cámaras extra: zona del personal (reja y ventanillas) y dentro de la bóveda.
            var cameraModel = AssetDatabase.LoadAssetAtPath<GameObject>(City25Cameras.Model);
            foreach (var mount in parts.Where(t => t.name.StartsWith("CameraMount_", StringComparison.Ordinal)))
            {
                var look = mount.Cast<Transform>().First(t => t.name.StartsWith("Look", StringComparison.Ordinal)).position - mount.position;
                look.y = 0f;
                City25Cameras.Install(bank, mount.position, bank.InverseTransformDirection(look.normalized), cameraModel, City25Cameras.Settings());
            }
            PlaceCard(bank, Part("Detail_VaultSign").GetComponent<Renderer>().sharedMaterial);
            Physics.SyncTransforms();
        }

        // Las puertas «Solo personal» venían cerradas y el muro las tapaba: se vuelven puertas abatibles para llegar
        // detrás de las ventanillas, donde está la bóveda. El muro conserva la colisión a los lados y sobre el dintel.
        private static void OpenStaffDoors(Transform bank)
        {
            var renderers = bank.GetComponentsInChildren<MeshRenderer>(true);
            var walls = renderers.Where(r => r.name.StartsWith("StaffWall", StringComparison.Ordinal)).ToArray();
            foreach (var door in renderers.Where(r => r.name.StartsWith("StaffDoor", StringComparison.Ordinal)).ToArray())
            {
                Bounds leaf = door.bounds;
                var wall = walls.Where(w => w.bounds.Intersects(leaf)).OrderBy(w => (w.bounds.center - leaf.center).sqrMagnitude).FirstOrDefault();
                if (wall == null) throw new InvalidOperationException("La puerta del personal no tiene muro: " + door.name);
                Bounds solid = wall.bounds;
                int axis = solid.size.x >= solid.size.z ? 0 : 2;
                foreach (var collider in wall.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(collider);
                Block(bank, solid, axis, solid.min[axis], leaf.min[axis], solid.min.y, solid.max.y);
                Block(bank, solid, axis, leaf.max[axis], solid.max[axis], solid.min.y, solid.max.y);
                Block(bank, solid, axis, leaf.min[axis], leaf.max[axis], leaf.max.y, solid.max.y);

                // Bisagra en el canto más alejado del centro del banco, a media hoja.
                float center = bank.position[axis];
                float hingeAt = Mathf.Abs(leaf.max[axis] - center) > Mathf.Abs(leaf.min[axis] - center) ? leaf.max[axis] : leaf.min[axis];
                var hingePoint = leaf.center;
                hingePoint[axis] = hingeAt;
                hingePoint.y = leaf.min.y;
                var pivot = new GameObject("Bisagra " + door.name).transform;
                pivot.SetParent(bank, false);
                pivot.SetPositionAndRotation(hingePoint, bank.rotation);
                foreach (var collider in door.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(collider);
                // La hoja es parte del prefab del banco y no se puede mover de padre: se oculta y una copia gira con la bisagra.
                var swing = new GameObject(door.name);
                swing.transform.SetParent(pivot, false);
                swing.transform.SetPositionAndRotation(door.transform.position, door.transform.rotation);
                swing.transform.localScale = door.transform.lossyScale;
                swing.AddComponent<MeshFilter>().sharedMesh = door.GetComponent<MeshFilter>().sharedMesh;
                swing.AddComponent<MeshRenderer>().sharedMaterials = door.sharedMaterials;
                door.enabled = false;
                // Colisión de la hoja en los ejes de la bisagra (el banco está alineado a la grilla).
                var box = pivot.gameObject.AddComponent<BoxCollider>();
                box.center = pivot.InverseTransformPoint(leaf.center);
                box.size = LocalSize(pivot, leaf.size);
                var gateway = new GameObject("Umbral " + door.name).transform;
                gateway.SetParent(bank, false);
                gateway.position = new Vector3(leaf.center.x, leaf.min.y, leaf.center.z);
                bank.gameObject.AddComponent<ShopDoor>().Configure(pivot, null, gateway);
            }
        }

        // Tramo sólido del muro entre «from» y «to» sobre el eje del muro, de «bottom» a «top».
        private static void Block(Transform bank, Bounds wall, int axis, float from, float to, float bottom, float top)
        {
            if (to - from < .02f || top - bottom < .02f) return;
            var min = wall.min; var max = wall.max;
            min[axis] = from; max[axis] = to; min.y = bottom; max.y = top;
            var piece = new GameObject("Collision_StaffWall");
            piece.transform.SetParent(bank, false);
            piece.transform.SetPositionAndRotation((min + max) * .5f, bank.rotation);
            piece.AddComponent<BoxCollider>().size = LocalSize(piece.transform, max - min);
        }

        // Tamaño de una caja del mundo (AABB) en los ejes del objeto: el banco puede estar girado.
        private static Vector3 LocalSize(Transform frame, Vector3 world)
        {
            var local = frame.InverseTransformVector(world);
            return new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
        }

        // La tarjeta queda sobre el escritorio de la gerencia (el más alejado de la entrada por el costado de la oficina).
        private static void PlaceCard(Transform bank, Material material)
        {
            var office = bank.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.StartsWith("Prop_OfficeDesk", StringComparison.Ordinal) && r.gameObject.activeInHierarchy)
                .OrderByDescending(r => Mathf.Abs(bank.InverseTransformPoint(r.bounds.center).x) + bank.InverseTransformPoint(r.bounds.center).z * .01f)
                .FirstOrDefault() ?? throw new InvalidOperationException("El banco no tiene escritorio de gerencia para la tarjeta.");
            var top = office.bounds;
            var card = new GameObject("Tarjeta de acceso (robable)");
            card.transform.SetParent(bank, false);
            card.transform.SetPositionAndRotation(new Vector3(top.center.x, top.max.y + .004f, top.center.z), Quaternion.Euler(0f, bank.eulerAngles.y + 23f, 0f));
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Tarjeta";
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(card.transform, false);
            visual.transform.localScale = new Vector3(.086f, .004f, .054f);
            visual.GetComponent<Renderer>().sharedMaterial = material;
            var trigger = card.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, .04f, 0f);
            trigger.size = new Vector3(.3f, .12f, .25f);
            card.AddComponent<AccessCard>().Configure(Key, visual);
        }
    }
}
