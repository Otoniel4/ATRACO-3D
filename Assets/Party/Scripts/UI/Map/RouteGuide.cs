using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;

namespace Alarma.UI.Map
{
    // Guía al destino marcado en el mapa: recalcula el recorrido cada poco desde donde está el jugador (si toma otra calle,
    // la línea se corrige sola) y quita el destino al llegar.
    public sealed class RouteGuide : MonoBehaviour
    {
        [SerializeField] private RouteChannel route;
        [SerializeField, Tooltip("Implementa IRoutePlanner (RoadRoutePlanner).")] private MonoBehaviour plannerSource;
        [SerializeField] private Transform tracked;
        [SerializeField, Min(.2f), Tooltip("Cada cuántos segundos se recalcula el recorrido.")] private float replanSeconds = .75f;
        [SerializeField, Min(5f), Tooltip("A cuántos metros del destino se da por llegado.")] private float arriveDistance = 18f;
        private IRoutePlanner planner;
        private readonly List<Vector3> buffer = new List<Vector3>();
        private float nextPlan;

        public void Configure(RouteChannel channel, MonoBehaviour routePlanner, Transform subject)
        {
            route = channel;
            plannerSource = routePlanner;
            tracked = subject;
        }

        private void Awake() => planner = plannerSource as IRoutePlanner;

        private void OnEnable() { if (route != null) route.DestinationChanged += PlanSoon; }

        private void OnDisable() { if (route != null) route.DestinationChanged -= PlanSoon; }

        private void PlanSoon() => nextPlan = 0;

        private void Update()
        {
            if (route == null || !route.Active || planner == null || tracked == null) return;
            Vector3 delta = route.Destination - tracked.position;
            delta.y = 0;
            if (delta.magnitude <= arriveDistance) { route.Clear(); return; }
            if (Time.unscaledTime < nextPlan) return;
            nextPlan = Time.unscaledTime + replanSeconds;
            if (planner.TryPlan(tracked.position, route.Destination, buffer)) route.SetPath(buffer);
        }
    }
}
