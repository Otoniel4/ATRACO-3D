using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.AI.CityLife.Editor;

namespace Alarma.City.Editor
{
    // Personal de los locales: coloca a cada empleado en su puesto (de pie o sentado) y lo viste con el uniforme del local.
    // Los cajeros que atienden las cajas («caja» y «cajero») los crea City25Shops; aquí solo reciben su uniforme.
    internal sealed class City25Staff
    {
        public const string CashierRole = "caja";
        // Cajeros de las cajas extra (supermercado, banco): los crea City25Shops con su caja, fila y mostrador.
        public const string LaneCashierRole = "cajero";
        private readonly Dictionary<string, UniformModel> slots;
        private readonly Dictionary<string, Material> uniforms;
        private readonly Dictionary<string, float[]> kitchenGrips;
        private readonly Dictionary<string, City25RestaurantWork.MotionTrack> kitchenMotion;
        private readonly CityBusinessUniforms businessUniforms;

        private City25Staff(Dictionary<string, UniformModel> wardrobe, Dictionary<string, Material> materials,
            Dictionary<string, float[]> grips, CityBusinessUniforms businessUniforms)
        {
            slots = wardrobe;
            uniforms = materials;
            kitchenGrips = grips;
            kitchenMotion = City25RestaurantWork.LoadMotion();
            this.businessUniforms = businessUniforms;
        }

        public static City25Staff Load(IEnumerable<ShopLayout> layouts, CityBusinessUniforms businessUniforms)
        {
            var data = JsonUtility.FromJson<UniformSlots>(File.ReadAllText(City25Paths.Cast + "/staff_uniform_slots.json"));
            var names = new HashSet<string>(layouts.SelectMany(l => l.staff ?? Array.Empty<StaffPost>())
                .SelectMany(p => new[] { p.top, p.bottom }).Where(n => !string.IsNullOrEmpty(n)), StringComparer.OrdinalIgnoreCase);
            var materials = names.Count == 0 ? new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
                : FlatMaterialLibrary.Create(City25Paths.Kit, City25Paths.ColorManifests, names);
            var missing = names.Where(n => !materials.ContainsKey(n)).ToArray();
            if (missing.Length > 0) throw new InvalidOperationException("Faltan colores de uniforme en shop_materials.json: " + string.Join(", ", missing));
            return new City25Staff(data.models.ToDictionary(m => m.model), materials, City25RestaurantWork.LoadGrips(), businessUniforms);
        }

        // Empleados del local salvo el cajero. Devuelve cuántos colocó.
        public int Place(Transform shop, Transform root, ShopLayout layout, PedestrianActor[] civilians, int index)
        {
            int placed = 0;
            var activity = root.GetComponent<ShopActivity>();
            Physics.SyncTransforms();
            for (int k = 0; k < layout.staff.Length; k++)
            {
                var post = layout.staff[k];
                if (post.role == CashierRole || post.role == LaneCashierRole) continue;
                var prefab = civilians[CastIndex(civilians.Length, index, k)];
                var person = UnityEngine.Object.Instantiate(prefab, root);
                person.name = Capitalized(post.role) + "_" + prefab.name;
                person.enabled = false;
                person.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
                foreach (var t in person.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("ShoppingBag_", StringComparison.Ordinal)) t.gameObject.SetActive(false);
                Quaternion facing = shop.rotation * Quaternion.Euler(0f, post.yaw, 0f);
                person.transform.SetPositionAndRotation(shop.TransformPoint(new Vector3(post.x, .1f, post.z)), facing);
                if (post.pose == "seat") Sit(person.gameObject, root, shop.TransformPoint(new Vector3(post.x, post.seat, post.z)), facing);
                else if (post.pose != "stand") throw new InvalidOperationException($"{shop.name}: pose de empleado desconocida «{post.pose}».");
                DressPost(person.gameObject, prefab.name, post, layout.kind);
                if (layout.kind == "comida")
                {
                    var work = City25RestaurantWork.Place(shop, root, person, post.role, kitchenGrips, kitchenMotion);
                    activity.ConfigureFoodPost(post.role, work);
                }
                else City25RetailWork.Install(shop, root, activity, person, post.role);
                placed++;
            }
            return placed;
        }

        internal static int CastIndex(int count, int location, int post) => (location * 7 + 4 + post) % count;

        public static StaffWork AddWork(PedestrianActor person, ShopActivity shop, Transform focus = null, float radius = 3.2f)
        {
            var animator = person.GetComponentInChildren<Animator>();
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head)
                : person.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Head");
            var work = person.gameObject.AddComponent<StaffWork>();
            work.Configure(shop, head, focus, radius);
            return work;
        }

        // Uniforme del cajero si el local lo define.
        public void DressCashier(GameObject cashier, string model, ShopLayout layout)
        {
            var post = layout.staff.FirstOrDefault(p => p.role == CashierRole);
            if (post == null) return;
            DressPost(cashier, model, post, layout.kind);
        }

        // Uniforme de un puesto concreto (cajeros de las cajas extra).
        public void DressPost(GameObject person, string model, StaffPost post, string business)
        {
            if (businessUniforms.Dress(person, business, post.role)) return;
            DressLegacy(person, model, post);
            if (business == "comida") City25RestaurantWork.Dress(person, post.role);
        }
        public string[] ShirtSlots() => slots.Values.SelectMany(model => model.top).Distinct().ToArray();

        private void DressLegacy(GameObject person, string model, StaffPost post)
        {
            // El modelo importado tiene piel y ropa en un solo atlas.
            var avatar = person.GetComponentInChildren<Animator>(true);
            if (avatar && avatar.isHuman) return;
            if (!slots.TryGetValue(model, out var garments)) throw new InvalidOperationException("Sin prendas clasificadas para " + model);
            foreach (var renderer in person.GetComponentsInChildren<Renderer>(true))
            {
                var shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string name = shared[i].name;
                    if (garments.top.Contains(name)) { shared[i] = uniforms[post.top]; changed = true; }
                    else if (garments.bottom.Contains(name)) { shared[i] = uniforms[post.bottom]; changed = true; }
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        // Pose fija sentada en la silla del puesto: sin Animator, con la misma regla de huesos que los conductores.
        private static void Sit(GameObject person, Transform root, Vector3 seatPoint, Quaternion facing)
        {
            person.GetComponentInChildren<Animator>().enabled = false;
            var seat = new GameObject("Asiento").transform;
            seat.SetParent(root, false);
            seat.SetPositionAndRotation(seatPoint, facing);
            try { SeatedPose.Apply(person.transform, seat, seat, true); }
            finally { UnityEngine.Object.DestroyImmediate(seat.gameObject); }
            foreach (var skin in person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skin.localBounds = new Bounds(skin.localBounds.center, skin.localBounds.size + Vector3.one);
        }

        private static string Capitalized(string role) => string.IsNullOrEmpty(role) ? "Empleado" : char.ToUpperInvariant(role[0]) + role.Substring(1);
    }
}
