using System;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class City25Office
    {
        public const string ModelId = "OfficeConsole";

        public static void Install(GameObject employee, Transform room, Vector3 surface, ShopActivity shop = null, int lane = 0)
        {
            const string consolePath = City25Paths.Shops + "/" + ModelId + ".fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(consolePath)
                ?? throw new InvalidOperationException("Falta el teclado de trabajo " + consolePath);
            var console = (GameObject)PrefabUtility.InstantiatePrefab(model, room);
            console.name = "Teclado de trabajo · " + employee.name;
            console.transform.SetPositionAndRotation(surface, employee.transform.rotation);

            var grip = employee.GetComponentsInChildren<Transform>(true)
                .First(t => t.name.StartsWith("Grip_R6_", StringComparison.Ordinal));
            var hand = employee.GetComponent<PedestrianReach>() ?? employee.AddComponent<PedestrianReach>();
            hand.Configure(grip);
            var keys = Enumerable.Range(0, 3).Select(i => City25Kit.Part(console, "OfficeKey_" + i)).ToArray();
            employee.AddComponent<OfficeWork>().Configure(hand, keys, shop, lane);
        }
    }
}
