using System;
using System.Linq;
using Alarma.City.Playtest;
using Alarma.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Camioneta negra del escondite: una SUV de cuatro puertas (conductor, acompañante y dos atrás) guardada en el
    // garaje, mirando a la calle para salir de frente. Es un auto libre: se entra con E. La persiana se abre sola
    // cuando llega o sale manejada.
    internal static class City25HideoutCar
    {
        private const string Model = "Car_SUV";
        private const string PalettePath = "Assets/Party/Data/Vehicles/CamionetaEscondite.asset";
        private const float PassengerShift = .3f;
        private static readonly Color Black = new Color(.07f, .075f, .085f);

        public static GameObject Place(GameObject hideout, string output)
        {
            var parts = hideout.GetComponentsInChildren<Transform>(true);
            Transform threshold = parts.Single(t => t.name == "Umbral_Auto");
            var back = hideout.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name.StartsWith("GarageBack", StringComparison.Ordinal))
                ?? throw new InvalidOperationException("El escondite no tiene la pared del fondo del garaje (GarageBack).");
            // Hacia adentro del garaje: perpendicular a los listones de la persiana, del lado de la pared del fondo.
            var slat = hideout.GetComponentsInChildren<MeshFilter>(true).First(f => f.name.StartsWith("GarageSlat", StringComparison.Ordinal));
            Vector3 size = slat.sharedMesh.bounds.size;
            Vector3 along = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
            Vector3 inward = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(slat.transform.TransformDirection(along), Vector3.up)).normalized;
            if (Vector3.Dot(back.transform.TransformPoint(back.sharedMesh.bounds.center) - threshold.position, inward) < 0f) inward = -inward;
            // Cara interior de la pared: la esquina de su malla más cercana al umbral.
            var bounds = back.sharedMesh.bounds;
            float depth = float.MaxValue;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3(corner & 1, (corner >> 1) & 1, (corner >> 2) & 1);
                Vector3 point = back.transform.TransformPoint(Vector3.Scale(local, bounds.size) + bounds.min);
                depth = Mathf.Min(depth, Vector3.Dot(point - threshold.position, inward));
            }
            var prefab = City25Kit.MakeParked(Model, Palette(), output, Model + "_Escondite");
            var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hideout.transform.parent);
            car.name = "Camioneta del escondite";
            // Entre la persiana y el fondo, con la trompa hacia la calle y corrida hacia el tabique: del lado del
            // conductor queda un pasillo de casi un metro para entrar a pie por la persiana y abrir la puerta.
            Vector3 center = threshold.position + inward * (depth * .5f);
            var partition = hideout.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name.StartsWith("GaragePartition", StringComparison.Ordinal));
            if (partition != null)
            {
                Vector3 side = Vector3.ProjectOnPlane(partition.transform.TransformPoint(partition.sharedMesh.bounds.center) - threshold.position, inward);
                center += Vector3.ProjectOnPlane(side, Vector3.up).normalized * PassengerShift;
            }
            car.transform.rotation = Quaternion.LookRotation(-inward, Vector3.up);
            var box = car.GetComponent<BoxCollider>();
            Vector3 offset = car.transform.TransformVector(new Vector3(box.center.x, 0f, box.center.z));
            car.transform.position = new Vector3(center.x, threshold.position.y, center.z) - offset;
            if (box.size.z > depth - .1f)
                Debug.LogWarning($"Alarma: la camioneta ({box.size.z:0.00} m) casi no cabe en el garaje ({depth:0.00} m).");
            // La persiana del garaje se abre sola para un auto manejado.
            var gate = hideout.GetComponents<ReviewSlidingDoor>().Single(d => d.Gateway == threshold);
            hideout.AddComponent<VehicleGateOpener>().Configure(gate, 6f);
            return car;
        }

        // Paleta de un solo color: negro (se puede cambiar en Party/Data/Vehicles).
        private static CarPalette Palette()
        {
            var palette = AssetDatabase.LoadAssetAtPath<CarPalette>(PalettePath);
            if (palette != null) return palette;
            palette = ScriptableObject.CreateInstance<CarPalette>();
            palette.Configure(new[] { Black });
            AssetDatabase.CreateAsset(palette, PalettePath);
            return palette;
        }
    }
}
