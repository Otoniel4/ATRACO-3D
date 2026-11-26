using System;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class City25RetailWork
    {
        public static void Install(Transform shop, Transform room, ShopActivity activity, PedestrianActor employee, string role)
        {
            string fixtureName = role switch
            {
                "recepcion" => "ReceptionTop",
                "asesor" or "gerente" => "Prop_OfficeDesk",
                "reponedor" => "RestockCart",
                "carnicero" or "panadera" => "DeliCase",
                _ => null,
            };
            var fixture = FindFixture(shop, employee.transform.position, fixtureName);
            if (role == "reponedor" && fixture == null)
                fixture = FindFixture(shop, employee.transform.position, "RestockCrate");
            var work = City25Staff.AddWork(employee, activity, fixture != null ? fixture.transform : null,
                role == "probadores" ? 2.5f : 3.4f);
            if (role == "reponedor")
            {
                InstallRestock(room, employee, activity, work, fixture);
            }
            else if (role is "asesor" or "gerente" or "recepcion")
            {
                Vector3 desired = employee.transform.position + employee.transform.forward * .66f + employee.transform.right * .15f;
                if (Surface(fixture, desired, .10f, out var desktop)) City25Office.Install(employee.gameObject, room, desktop);
            }
        }

        private static Collider FindFixture(Transform shop, Vector3 position, string prefix)
        {
            if (prefix == null) return null;
            return shop.GetComponentsInChildren<Collider>().Where(fixture => fixture.enabled
                    && fixture.name.StartsWith(prefix, StringComparison.Ordinal)
                    && (fixture.bounds.ClosestPoint(position) - position).sqrMagnitude < 2.25f)
                .OrderBy(fixture => (fixture.bounds.ClosestPoint(position) - position).sqrMagnitude).FirstOrDefault();
        }

        private static bool Surface(Collider fixture, Vector3 desired, float margin, out Vector3 support)
        {
            support = default;
            if (fixture == null) return false;
            Bounds bounds = fixture.bounds;
            Vector3 origin = new Vector3(Mathf.Clamp(desired.x, bounds.min.x + margin, bounds.max.x - margin),
                bounds.max.y + .05f, Mathf.Clamp(desired.z, bounds.min.z + margin, bounds.max.z - margin));
            if (!fixture.Raycast(new Ray(origin, Vector3.down), out var hit, .22f) || hit.normal.y < .92f) return false;
            support = hit.point + Vector3.up * .004f;
            return true;
        }

        private static void InstallRestock(Transform room, PedestrianActor employee, ShopActivity activity, StaffWork work, Collider fixture)
        {
            var definition = activity.Tasks.Products.FirstOrDefault(product => product.Id == "Cereal" && product.Hand != null)
                ?? activity.Tasks.Products.FirstOrDefault(product => product.Id == "LataCola" && product.Hand != null);
            if (definition?.Model == null || fixture == null) return;
            Vector3 feet = employee.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(fixture.bounds.center - feet, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) return;
            Quaternion facing = Quaternion.LookRotation(forward);
            Vector3 right = facing * Vector3.right;
            if (!Surface(fixture, feet + forward * .59f + right * .10f, .07f, out var home)) return;
            var prop = UnityEngine.Object.Instantiate(definition.Model, home - facing * definition.Support,
                facing * definition.Model.transform.localRotation, room);
            prop.name = "Producto de reposición · " + definition.DisplayName;
            employee.transform.rotation = facing;
            var motion = employee.gameObject.AddComponent<RestaurantToolWork>();
            var hand = employee.ConfigureReach();
            var start = Contact(room, home + Vector3.up * .18f - forward * .12f);
            var end = Contact(room, start.position + right * .12f);
            motion.Configure(hand, prop.transform, start, end, definition.RightGrip, definition.Fingers,
                definition.PalmNormal, definition.Hand.Angles, false);
            motion.ConfigureStockItem(definition);
            work.ConfigureStock(motion);
        }

        private static Transform Contact(Transform room, Vector3 position)
        {
            var point = new GameObject("Revisión de producto").transform;
            point.SetParent(room, false);
            point.position = position;
            return point;
        }
    }
}
