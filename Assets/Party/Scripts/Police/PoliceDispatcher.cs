using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Events;

namespace Alarma.Police
{
    // Central de policía: recibe denuncias, coordina el despliegue y publica las fases de la respuesta.
    // Si la escena tiene patrulleros, los agentes salen de la reserva cuando su auto llega.
    // Por cada agente muerto llegan refuerzos a pie (PoliceSettings: cuántos, cuándo y el máximo vivo a la vez).
    // Con red, la central vive solo en el host.
    public sealed class PoliceDispatcher : MonoBehaviour
    {
        private const int WorldMask = ~((1 << 29) | (1 << 30) | (1 << 31));
        private const int Tries = 16;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private PoliceResponseChannel response;
        [SerializeField] private PoliceSettings settings;
        [SerializeField] private PoliceOfficerPool pool;
        [SerializeField] private PolicePatrolTransport transport;
        private readonly List<PoliceOfficer> active = new List<PoliceOfficer>();
        private Vector3 scene;
        private float countdown = -1f;
        private int shown;
        private int patrolsSent, disembarked, onFoot;
        private float nextDispatch, dispatchDeadline;
        private int reinforcements, serial;
        private float reinforcementAt;

        public void Configure(CrimeReportChannel crimeReports, PoliceResponseChannel responseChannel, PoliceSettings policeSettings, PoliceOfficerPool officerPool)
        {
            reports = crimeReports; response = responseChannel; settings = policeSettings; pool = officerPool;
        }

        public void UseTransport(PolicePatrolTransport patrols) => transport = patrols;

        private void OnEnable() { if (reports != null) reports.Raised += OnReport; }
        private void OnDisable() { if (reports != null) reports.Raised -= OnReport; }

        private void OnReport(CrimeReport report)
        {
            scene = report.Position;
            if (active.Count > 0) { foreach (var officer in active) officer.Report(scene); return; } // ya están en la zona
            if (countdown >= 0f) return; // ya vienen
            countdown = settings.ResponseSeconds;
            shown = int.MaxValue;
            patrolsSent = disembarked = onFoot = 0;
            nextDispatch = Time.time;
            dispatchDeadline = Time.time + countdown;
        }

        private void Update()
        {
            UpdateReinforcements();
            if (countdown < 0f) return;
            if (transport != null) { UpdatePatrols(); return; }
            countdown -= Time.deltaTime;
            int seconds = Mathf.CeilToInt(countdown);
            if (seconds != shown && seconds > 0) { shown = seconds; Announce(PoliceResponsePhase.OnTheWay, seconds); }
            if (countdown > 0f) return;
            countdown = -1f;
            Deploy();
        }

        private void UpdatePatrols()
        {
            if (patrolsSent + onFoot < settings.Officers && Time.time >= nextDispatch)
            {
                if (transport.TryDispatch(scene, patrolsSent))
                {
                    patrolsSent++;
                    nextDispatch = Time.time + 2f;
                }
                else if (Time.time >= dispatchDeadline)
                {
                    bool first = disembarked + onFoot == 0;
                    while (patrolsSent + onFoot < settings.Officers)
                    {
                        SpawnOfficer(SpawnPoint(), patrolsSent + onFoot);
                        onFoot++;
                    }
                    if (first) Announce(PoliceResponsePhase.OnScene);
                }
                else nextDispatch = Time.time + 1f;
            }
            if (transport.TryUnload(out Vector3 exit, out int appearance))
            {
                SpawnOfficer(exit, appearance);
                if (++disembarked + onFoot == 1) Announce(PoliceResponsePhase.OnScene);
            }
            if (disembarked + onFoot >= settings.Officers)
            {
                countdown = -1f;
                return;
            }
            if (disembarked + onFoot > 0) return;
            int seconds = patrolsSent == 0 ? Mathf.Max(0, Mathf.CeilToInt(dispatchDeadline - Time.time)) : transport.EstimatedSeconds;
            if (seconds == shown) return;
            shown = seconds;
            Announce(PoliceResponsePhase.OnTheWay, seconds);
        }

        private void Deploy()
        {
            for (int i = 0; i < settings.Officers; i++)
                SpawnOfficer(SpawnPoint(), i);
            Announce(PoliceResponsePhase.OnScene);
        }

        private void SpawnOfficer(Vector3 spot, int appearance)
        {
            Vector3 toScene = scene - spot;
            toScene.y = 0f;
            var officer = pool.Get(spot, toScene.sqrMagnitude > .01f ? Quaternion.LookRotation(toScene) : Quaternion.identity, appearance);
            officer.Finished += OnFinished;
            officer.Killed += OnKilled;
            active.Add(officer);
            officer.Dispatch(scene);
        }

        private void OnFinished(PoliceOfficer officer)
        {
            officer.Finished -= OnFinished;
            officer.Killed -= OnKilled;
            active.Remove(officer);
            pool.Release(officer);
            if (active.Count == 0 && countdown < 0f && reinforcements == 0) Announce(PoliceResponsePhase.Withdrawn);
        }

        // Un agente muerto: los refuerzos van adonde cayó, que es donde está el tirador.
        private void OnKilled(PoliceOfficer officer)
        {
            scene = officer.transform.position;
            foreach (var other in active) if (other != officer && !other.Dead) other.Report(scene);
            if (reinforcements == 0) reinforcementAt = Time.time + settings.ReinforcementSeconds;
            reinforcements += settings.ReinforcementsPerKill;
        }

        // Llegan todos juntos, fuera de la vista del lugar, sin pasar del máximo de agentes vivos.
        private void UpdateReinforcements()
        {
            if (reinforcements == 0 || Time.time < reinforcementAt) return;
            int alive = 0;
            foreach (var officer in active) if (!officer.Dead) alive++;
            int room = Mathf.Max(0, settings.MaxOfficers - alive);
            for (int i = 0; i < Mathf.Min(room, reinforcements); i++)
                SpawnOfficer(SpawnPoint(), settings.Officers + serial++);
            reinforcements = 0;
        }

        private void Announce(PoliceResponsePhase phase, int seconds = 0) { if (response != null) response.Raise(phase, seconds); }

        // Un punto en la calle alrededor del lugar: a nivel del suelo (un techo o un toldo no sirve), con espacio para una
        // persona y, si se puede, sin vista directa al lugar.
        private Vector3 SpawnPoint()
        {
            Vector3 fallback = scene;
            float start = Random.value * 360f;
            for (int i = 0; i < Tries; i++)
            {
                float distance = Random.Range(settings.SpawnDistance.x, settings.SpawnDistance.y);
                Vector3 around = scene + Quaternion.Euler(0f, start + i * (360f / Tries), 0f) * Vector3.forward * distance;
                if (!Physics.Raycast(around + Vector3.up * 40f, Vector3.down, out var ground, 60f, WorldMask, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(ground.point.y - scene.y) > 1.2f) continue;
                Vector3 foot = ground.point;
                if (Physics.CheckCapsule(foot + Vector3.up * .5f, foot + Vector3.up * 1.5f, .35f, WorldMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Linecast(foot + Vector3.up * 1.5f, scene + Vector3.up * 1.5f, WorldMask, QueryTriggerInteraction.Ignore)) return foot;
                fallback = foot;
            }
            return fallback;
        }
    }
}
