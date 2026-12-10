using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Settings;
using Alarma.Core.Events;
using Alarma.Core.Sets;
using Alarma.Core.Sensing;

namespace Alarma.Police
{
    // Central de policía: decide cuántos agentes van según el nivel de búsqueda (estrellas, WantedLevelChannel) y publica
    // las fases de la respuesta. Con patrullas en la escena, todos llegan en auto (dos por patrulla): primero las que ya
    // circulan cerca por la ciudad y, si faltan, otras que salen a PatrolStartDistance. Solo si ninguna encuentra camino
    // durante NoRouteSeconds llegan a pie, fuera de la vista. Cada estrella más (o cada agente caído) suma agentes hasta
    // MaxOfficers. Cuando todos se retiran, la búsqueda termina (cero estrellas) y las patrullas se van.
    // Cada agente y patrulla en servicio se anota en el radar (minimapa y mapa). Con red, la central vive solo en el host.
    public sealed class PoliceDispatcher : MonoBehaviour
    {
        private const int WorldMask = ~((1 << 29) | (1 << 30) | (1 << 31));
        private const int Tries = 16;
        private const float NoRouteSeconds = 8f;
        // Cada cuánto, con la persecución caliente (algún agente lo ve), repone los agentes que faltan (muertos o retirados).
        private const float TopUpSeconds = 4f;
        private float nextTopUp;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private PoliceResponseChannel response;
        [SerializeField] private WantedLevelChannel wanted;
        [SerializeField] private PoliceSettings settings;
        [SerializeField] private PoliceOfficerPool pool;
        [SerializeField] private PolicePatrolTransport transport;
        [SerializeField] private RadarContactSet radar;
        private readonly List<PoliceOfficer> active = new List<PoliceOfficer>();
        private readonly HashSet<PoliceOfficer> fallen = new HashSet<PoliceOfficer>(); // muertos que todavía no volvieron a la reserva
        private Vector3 scene;
        private float countdown = -1f;
        private int shown;
        private int awaiting, enRoute; // agentes que faltan llegar en patrulla y asientos ya despachados
        private bool announcedScene, closed; // closed: hubo un arresto y los agentes que quedan solo se retiran
        private float nextDispatch, noRouteSince;
        private int serial;
        private DifficultySelection difficulty;
        private Notoriety notoriety;

        public void Configure(CrimeReportChannel crimeReports, PoliceResponseChannel responseChannel, WantedLevelChannel wantedLevel,
            PoliceSettings policeSettings, PoliceOfficerPool officerPool, RadarContactSet radarContacts)
        {
            reports = crimeReports; response = responseChannel; wanted = wantedLevel; settings = policeSettings; pool = officerPool; radar = radarContacts;
        }

        // Dificultad: cuántos agentes vienen, cuánto tarda la central en despacharlos y cuánto dura la voz de alto.
        public void UseDifficulty(DifficultySelection selection) => difficulty = selection;

        // Notoriedad de la banda: con cada atraco exitoso vienen más agentes y la central despacha antes.
        public void UseNotoriety(Notoriety bandNotoriety) => notoriety = bandNotoriety;

        private float DispatchDelay => Mathf.Max(0f, (difficulty != null ? difficulty.PoliceDelaySeconds : 0f) - (notoriety != null ? notoriety.FasterDispatchSeconds : 0f));

        private int OfficersWanted => settings.OfficersFor(Stars) <= 0 ? 0
            : Mathf.Max(1, Mathf.RoundToInt(settings.OfficersFor(Stars) * (difficulty != null ? difficulty.OfficerScale : 1f) * (notoriety != null ? notoriety.OfficerScale : 1f)));

        public void UseTransport(PolicePatrolTransport patrols)
        {
            transport = patrols;
            transport.UseRadar(radar);
            transport.CountOnFoot(() => Alive);
        }

        private void OnEnable()
        {
            if (reports != null) reports.Raised += OnReport;
            if (wanted != null) wanted.Changed += OnStars;
            if (transport != null) transport.Spotted += OnSpotted;
        }

        private void OnDisable()
        {
            if (reports != null) reports.Raised -= OnReport;
            if (wanted != null) wanted.Changed -= OnStars;
            if (transport != null) transport.Spotted -= OnSpotted;
        }

        private int Stars => wanted != null ? wanted.Stars : 0;

        private int Alive
        {
            get
            {
                int alive = 0;
                foreach (var officer in active) if (!officer.Dead) alive++;
                return alive;
            }
        }

        // Último lugar conocido de la amenaza (la denuncia o donde lo vieron por última vez).
        public Vector3 Scene => scene;

        // Algún agente en servicio ve ahora al sospechoso.
        public bool AnyOfficerSees(out Vector3 at)
        {
            foreach (var officer in active)
                if (!officer.Dead && officer.SuspectVisible && officer.Suspect != null) { at = officer.Suspect.transform.position; return true; }
            at = default;
            return false;
        }

        // Algún agente está a «range» metros de un punto (y, si se pide, lo ve sin paredes en medio).
        public bool AnyOfficerNear(Vector3 point, float range, bool needSight)
        {
            foreach (var officer in active)
            {
                if (officer.Dead || officer.Stunned || officer.DistanceTo(point) > range) continue;
                if (!needSight || SightLine.Clear(officer.transform.position + Vector3.up * 1.6f, point + Vector3.up * 1.2f, WorldMask)) return true;
            }
            return false;
        }

        // Lo vieron ahí: los refuerzos van a ese punto y los agentes que no lo ven lo buscan ahí.
        public void Track(Vector3 at)
        {
            scene = at;
            transport?.Retarget(at);
            foreach (var officer in active) officer.Report(at);
        }

        // Dónde está la amenaza: los agentes en la zona van ahí (las estrellas las sube WantedTracker).
        private void OnReport(CrimeReport report)
        {
            scene = report.Position;
            foreach (var officer in active) officer.Report(scene);
        }

        // Una patrulla que circulaba vio al sospechoso: ese es el lugar nuevo.
        private void OnSpotted(Vector3 position)
        {
            scene = position;
            transport?.Retarget(position);
            foreach (var officer in active) officer.Report(scene);
        }

        private void OnStars(int stars)
        {
            // Dos agentes por patrulla: tantas como pide el nivel, contando las de ronda que se suman al verlo.
            if (transport != null) transport.Pursue(stars > 0, Mathf.CeilToInt(Mathf.Min(settings.MaxOfficers, OfficersWanted) / (float)PolicePatrolCrew.Seats), stars,
                settings.OfficersOnMap(stars));
            if (stars == 0) { EndSearch(); return; }
            closed = false; // delito nuevo: se abre otro caso
            if (active.Count == 0 && awaiting == 0 && countdown < 0f) { shown = int.MaxValue; announcedScene = false; }
            Replenish();
        }

        // Completa los agentes que pide el nivel actual: vivos más los que vienen.
        private void Replenish()
        {
            int alive = 0;
            foreach (var officer in active) if (!officer.Dead) alive++;
            int missing = Mathf.Min(settings.MaxOfficers, OfficersWanted) - alive - awaiting;
            if (missing <= 0) return;
            if (transport != null) { Await(missing); return; }
            if (active.Count == 0 && countdown < 0f) { countdown = settings.ResponseSeconds + DispatchDelay; return; } // sin patrullas: llegan a pie
            for (int i = 0; i < missing; i++) SpawnOfficer(SpawnPoint(), serial++);
        }

        // Pide «officers» agentes más en patrulla.
        private void Await(int officers)
        {
            if (awaiting == 0) { nextDispatch = Time.time + DispatchDelay; noRouteSince = -1f; }
            awaiting += officers;
            countdown = Mathf.Max(countdown, 0f);
        }

        private void Update()
        {
            // Mientras lo vean, si escasean agentes llegan más (los que pide el nivel); si se esconde y nadie lo ve, no se
            // reponen y la búsqueda puede terminar: así se escapa.
            if (Stars > 0 && !closed && Time.time >= nextTopUp)
            {
                nextTopUp = Time.time + TopUpSeconds;
                if (AnyOfficerSees(out Vector3 seen)) { scene = seen; Replenish(); }
                // Nadie en pie y nadie en camino (los mataron o la patrulla no pudo salir): vuelven a mandar al último lugar.
                else if (Alive == 0 && awaiting == 0) Replenish();
            }
            if (transport != null)
            {
                // Mientras haya búsqueda, también bajan los agentes de patrullas que frenaron por su cuenta al verlo.
                if (countdown >= 0f || Stars > 0) UpdatePatrols();
                return;
            }
            if (countdown < 0f) return;
            countdown -= Time.deltaTime;
            int seconds = Mathf.CeilToInt(countdown);
            if (seconds != shown && seconds > 0) { shown = seconds; Announce(PoliceResponsePhase.OnTheWay, seconds); }
            if (countdown > 0f) return;
            countdown = -1f;
            int officers = Mathf.Min(settings.MaxOfficers, OfficersWanted);
            for (int i = 0; i < officers; i++) SpawnOfficer(SpawnPoint(), serial++);
            Arrived();
        }

        private void UpdatePatrols()
        {
            // Despacha autos hasta cubrir a los que faltan (dos agentes por auto).
            // Con el tope de patrullas del nivel cubierto, cancela el pedido que sobra (no es «sin camino»: no llegan agentes a
            // pie de más). Si lo siguen viendo, la reposición pide otra vez cuando haya lugar.
            if (awaiting > enRoute && transport.Full) { awaiting = enRoute; noRouteSince = -1f; }
            else if (awaiting > enRoute && Time.time >= nextDispatch)
            {
                int crew = Mathf.Min(PolicePatrolCrew.Seats, awaiting - enRoute);
                if (transport.TryDispatch(scene, PatrolStart(), serial, crew, out int seats))
                {
                    serial += seats;
                    enRoute += seats;
                    noRouteSince = -1f;
                    nextDispatch = Time.time + .6f;
                }
                else
                {
                    if (noRouteSince < 0f) noRouteSince = Time.time;
                    nextDispatch = Time.time + .5f;
                    // Ninguna calle lleva hasta el lugar: los que no tienen auto llegan a pie, fuera de la vista.
                    if (Time.time - noRouteSince > NoRouteSeconds)
                    {
                        Debug.LogWarning($"[Policía] Sin camino para la patrulla en {NoRouteSeconds} s: llegan a pie.");
                        for (; awaiting > enRoute; awaiting--) { SpawnOfficer(SpawnPoint(), serial++); Arrived(); }
                    }
                }
            }
            while (transport.TryUnload(out Pose seat, out Vector3 exit, out int appearance, out bool dispatched))
            {
                SpawnFromCar(seat, exit, appearance);
                if (dispatched)
                {
                    awaiting = Mathf.Max(0, awaiting - 1);
                    enRoute = Mathf.Max(0, enRoute - 1);
                }
                Arrived();
            }
            if (awaiting == 0) countdown = -1f;
            if (announcedScene || awaiting == 0) return;
            int seconds = transport.EstimatedSeconds;
            if (seconds == shown || seconds == 0) return;
            shown = seconds;
            Announce(PoliceResponsePhase.OnTheWay, seconds);
        }

        private void Arrived()
        {
            if (announcedScene) return;
            announcedScene = true;
            Announce(PoliceResponsePhase.OnScene);
        }

        // Un agente baja de su patrulla: sale del asiento por la puerta y después va al lugar.
        private void SpawnFromCar(Pose seat, Vector3 exit, int appearance)
        {
            var officer = Take(exit, appearance);
            officer.DispatchFromCar(scene, seat, exit);
        }

        private void SpawnOfficer(Vector3 spot, int appearance) => Take(spot, appearance).Dispatch(scene);

        private PoliceOfficer Take(Vector3 spot, int appearance)
        {
            Vector3 toScene = scene - spot;
            toScene.y = 0f;
            var officer = pool.Get(spot, toScene.sqrMagnitude > .01f ? Quaternion.LookRotation(toScene) : Quaternion.identity, appearance);
            officer.Finished += OnFinished;
            officer.Killed += OnKilled;
            officer.Arrested += OnArrested;
            officer.Warned += OnWarned;
            // Con 3 estrellas o más dan menos tiempo tras el «¡Alto!»: la búsqueda se pone intensa.
            officer.WarnScale = (difficulty != null ? difficulty.WarnScale : 1f) * (Stars >= 3 ? .6f : 1f);
            officer.CaseOpen = true;
            active.Add(officer);
            if (radar != null) radar.Add(officer.transform, RadarContactKind.Officer);
            return officer;
        }

        private void OnFinished(PoliceOfficer officer)
        {
            officer.Finished -= OnFinished;
            officer.Killed -= OnKilled;
            officer.Arrested -= OnArrested;
            officer.Warned -= OnWarned;
            active.Remove(officer);
            if (radar != null) radar.Remove(officer.transform);
            pool.Release(officer);
            // Un caído no termina la búsqueda: si era el último, la central manda otros.
            if (fallen.Remove(officer) && !closed && Stars > 0) { Replenish(); if (awaiting > 0 || active.Count > 0) return; }
            if (active.Count > 0 || countdown >= 0f || awaiting > 0 || closed) return;
            // Se retiraron todos: termina la búsqueda y las patrullas se van.
            Announce(PoliceResponsePhase.Withdrawn);
            if (wanted != null) wanted.Clear();
            if (transport != null) transport.Recall();
        }

        // Sin estrellas (el sospechoso escapó o se retiraron todos): nadie más viene, los que quedan se retiran sin
        // perseguir y las patrullas vuelven a su ronda.
        private void EndSearch()
        {
            bool anyone = active.Count > 0 || awaiting > 0;
            awaiting = enRoute = 0;
            countdown = -1f;
            foreach (var officer in active) StandDown(officer);
            if (transport != null) transport.Recall();
            if (anyone && !closed) Announce(PoliceResponsePhase.Withdrawn);
        }

        // Se retira sin perseguir: deja de marcarse en el mapa (ya no lo busca).
        private void StandDown(PoliceOfficer officer)
        {
            officer.StandDown();
            if (radar != null) radar.Remove(officer.transform);
        }

        // Un arresto cierra el caso si ya no queda nadie buscado: las estrellas vuelven a cero, no sale ningún auto más, los
        // agentes se retiran sin perseguir (StandDown) y las alertas de los locales vuelven a la calma (Withdrawn).
        private void OnArrested(PoliceOfficer officer)
        {
            if (officer.AnyoneAtLarge) return;
            closed = true;
            awaiting = enRoute = 0;
            countdown = -1f;
            foreach (var other in active) if (other != officer) StandDown(other);
            if (radar != null) radar.Remove(officer.transform);
            if (wanted != null) wanted.CloseCase();
            if (transport != null) transport.Recall();
            Announce(PoliceResponsePhase.Withdrawn);
        }

        // Un agente muerto: llegan otros adonde cayó (que es donde está el agresor). Las estrellas no suben solas por esto:
        // lo decide WantedTracker según cuánta violencia viene haciendo el sospechoso.
        private void OnKilled(PoliceOfficer officer)
        {
            scene = officer.transform.position;
            fallen.Add(officer);
            if (radar != null) radar.Remove(officer.transform); // caído ya no se marca
            foreach (var other in active) if (other != officer && !other.Dead) other.Report(scene);
            if (!closed && Stars > 0) Replenish();
        }

        // De dónde sale la patrulla nueva: un punto al azar a PatrolStartDistance del lugar (la ruta toma la calle más cercana).
        private Vector3 PatrolStart() => scene + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * settings.PatrolStartDistance;

        // Un agente da la voz de alto: se avisa en pantalla una vez cada tanto aunque griten varios.
        private void OnWarned(PoliceOfficer officer)
        {
            if (Time.time < nextWarning) return;
            nextWarning = Time.time + WarningCooldown;
            Announce(PoliceResponsePhase.Warning);
        }

        private const float WarningCooldown = 8f;
        private float nextWarning;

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
