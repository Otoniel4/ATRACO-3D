#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Traffic
{
    internal sealed class TrafficReview
    {
        private const float Radius = 105f;
        private readonly RoadNetwork roads;
        private readonly Transform observer;
        private readonly Collider[] overlaps = new Collider[24];
        private HashSet<(int, int)> previousContacts = new HashSet<(int, int)>();
        private HashSet<(int, int)> contacts = new HashSet<(int, int)>();

        internal TrafficReview(RoadNetwork roads, Transform observer)
        {
            this.roads = roads;
            this.observer = observer;
        }

        internal bool Observes(Vector3 point) => observer != null && (observer.position - point).sqrMagnitude <= Radius * Radius;

        internal void Cleared(TrafficCar car, int link, SignalLight entryLight)
        {
            Vector3 point = roads.Point(link, roads.PointCount(link) - 1);
            if (!Observes(point)) return;
            Log(car, link, point, $"llegó al carril de salida, fase al entrar {entryLight}");
        }

        internal void Delayed(TrafficCar car, int link, float seconds)
        {
            Vector3 point = roads.Point(link, roads.PointCount(link) - 1);
            if (!Observes(point)) return;
            Log(car, link, point, $"detenido {seconds:F1} s en verde cerca de la línea");
        }

        internal void CheckContacts(List<TrafficCar> cars)
        {
            Physics.SyncTransforms();
            foreach (var car in cars)
            {
                if (!Observes(car.transform.position)) continue;
                var box = car.GetComponent<BoxCollider>();
                Transform pose = box.transform;
                int count = Physics.OverlapBoxNonAlloc(pose.TransformPoint(box.center),
                    Vector3.Scale(box.size * .5f, pose.lossyScale), overlaps, pose.rotation, 1 << 28, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    Collider other = overlaps[i];
                    if (other.transform.IsChildOf(pose)) continue;
                    int a = box.GetInstanceID(), b = other.GetInstanceID();
                    var pair = a < b ? (a, b) : (b, a);
                    if (contacts.Contains(pair)) continue;
                    if (!Physics.ComputePenetration(box, pose.position, pose.rotation, other, other.transform.position,
                        other.transform.rotation, out _, out float depth) || depth < .025f) continue;
                    contacts.Add(pair);
                    if (previousContacts.Contains(pair)) continue;
                    Vector3 p = pose.position;
                    Debug.LogWarning($"Tráfico | t={Time.time:F1} | ({p.x:F0}, {p.z:F0}) | carrocerías solapadas "
                        + $"{depth:F3} m: {car.GetInstanceID()} y {other.name} {b}", car);
                }
            }
            (contacts, previousContacts) = (previousContacts, contacts);
            contacts.Clear();
        }

        private void Log(TrafficCar car, int link, Vector3 point, string result) => Debug.Log(
            $"Tráfico | t={Time.time:F1} | semáforo {roads.Signal(link)}, eje {roads.Axis(link)}, carril {link} "
            + $"({point.x:F0}, {point.z:F0}) | auto {car.GetInstanceID()} | {result}", car);
    }
}
#endif
