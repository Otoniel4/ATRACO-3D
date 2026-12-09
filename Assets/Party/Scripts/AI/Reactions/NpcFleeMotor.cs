using System.Collections.Generic;
using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.AI.Pathing;

namespace Alarma.AI.Reactions
{
    public interface INpcMotionConstraint
    {
        bool AllowsMotion(Vector3 position, Quaternion rotation);
    }

    // Mueve a un NPC sin NavMesh (doble de reacción, guardia, policía), caminando o corriendo. No va en línea recta:
    // pide un camino a GridPathfinder, que rodea muebles, paredes y autos, y lo sigue punto por punto pegado al suelo.
    // Tres formas de moverse: hacia un punto (MoveTowards), alejándose de una amenaza (MoveAwayFrom: elige un lugar
    // lejos al que sí se pueda llegar) y hasta la salida de un local para después alejarse (MoveThrough).
    // Si no hay camino queda quieto y lo avisa con «Blocked»: quien lo usa decide qué hacer (un civil se agacha).
    // Acelera y frena en vez de arrancar de golpe. Con «PushesDoors» (guardias y policías apurados) no se detiene a
    // abrir con la mano: empuja la hoja al pasar y la puerta se abre sola.
    // No atraviesa a otros NPC con este motor: espera detrás del que va delante en su misma dirección (fila en la
    // puerta), esquiva por la derecha al que viene de frente, rodea al que está quieto y se separa si quedan encimados.
    public sealed class NpcFleeMotor : MonoBehaviour
    {
        private enum Mode { Idle, Seek, Flee, Exit }

        private const float TurnSpeed = 360f, ArriveDistance = .3f, FleeStep = 12f, Acceleration = 7f;
        private static readonly Collider[] Ahead = new Collider[16];
        private const float SeekRepath = .6f, FleeRepath = 2.5f, BlockedRetry = 1.5f, RetargetDistance = 1f;
        private const float PersonalGap = .22f, CrowdReach = 2.2f, SidestepSpeed = 1.6f;
        private static readonly List<NpcFleeMotor> Crowd = new List<NpcFleeMotor>();
        private static readonly float[] Fan = { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 165f }; // hacia dónde probar al huir
        [SerializeField, Tooltip("El suelo que se pisa: todo menos personajes (29, 30) e interfaz (31).")]
        private LayerMask ground = ~((1 << 29) | (1 << 30) | (1 << 31));
        private readonly List<Vector3> path = new List<Vector3>();
        private Mode mode;
        private Vector3 target, pathTarget, exit, avoid;
        private float speed, current, seekTolerance = .9f, nextSearch, maxExitPath, avoidRadius, nextPush;
        private int step;
        private NpcDoorPassage passage;
        private float bodyRadius, bodyHeight;
        private INpcMotionConstraint collision;
        private bool contactBlocked;

        public bool Moving => speed > 0f && mode != Mode.Idle;
        // Pasa por las puertas empujándolas, sin el gesto de abrir con la mano (persecuciones).
        public bool PushesDoors { get; set; }
        // Velocidad real de este cuadro, en m/s (sube y baja de a poco).
        public float CurrentSpeed => Moving ? current : 0f;
        // Todavía va hacia la salida del local que le dieron.
        public bool OnRoute => mode == Mode.Exit;
        // No encontró por dónde ir (encerrado, la salida tapada o demasiado lejos): está quieto.
        public bool Blocked => pathBlocked || contactBlocked;
        // Por qué está frenado, para el registro de la consola (sin camino, el cuerpo choca con algo o la pose no cabe).
        public string BlockReason { get; private set; } = "";
        private bool pathBlocked;

        private void Awake()
        {
            collision = GetComponent<INpcMotionConstraint>();
            var body = GetComponent<CapsuleCollider>();
            bodyRadius = body != null ? body.radius : .28f;
            // Misma altura con la que GridPathfinder planea los caminos: si no, un camino que pasa bajo una viga o un
            // dintel (planeado para 1,73 m) lo frena después por la cabeza de un guardia más alto.
            bodyHeight = Mathf.Min(body != null ? body.center.y + body.height * .5f : 1.73f, 1.73f);
            passage = new NpcDoorPassage(transform, bodyRadius);
        }

        internal bool AllowsPose(Vector3 position, Quaternion rotation)
            => collision == null || collision.AllowsMotion(position, rotation);

        // Va hacia «point» rodeando lo que haya (quien lo llama decide cuándo llegó).
        // «tolerance»: a qué distancia del punto el camino ya cuenta como llegado (una persecución pide poca, para no
        // terminar del otro lado de una pared delgada).
        public void MoveTowards(Vector3 point, float metersPerSecond, float tolerance = .9f)
        {
            if (mode != Mode.Seek) { mode = Mode.Seek; Restart(); }
            target = point; speed = Mathf.Max(0f, metersPerSecond); seekTolerance = tolerance;
        }

        // Se aleja de «point». Si está yendo a la salida de un local, primero termina de salir.
        public void MoveAwayFrom(Vector3 point, float metersPerSecond)
        {
            if (mode != Mode.Flee && mode != Mode.Exit) { mode = Mode.Flee; Restart(); }
            target = point; speed = Mathf.Max(0f, metersPerSecond);
        }

        // Va hasta el final de «points» (la acera frente a la puerta de un local) y después se aleja de «thenAwayFrom».
        // No sale si el camino mide más de «maxPath» metros o pasa a menos de «clearance» de la amenaza: queda Blocked.
        public void MoveThrough(Vector3[] points, Vector3 thenAwayFrom, float metersPerSecond, float maxPath = float.PositiveInfinity, float clearance = 0f)
        {
            mode = Mode.Exit; Restart();
            exit = points[points.Length - 1]; target = thenAwayFrom; speed = Mathf.Max(0f, metersPerSecond);
            maxExitPath = maxPath; avoid = thenAwayFrom; avoidRadius = clearance;
        }

        // Mientras tenga uno, mira hacia él aunque se mueva hacia otro lado (retroceder del golpe, pelear de frente).
        public Transform FaceTarget { get; set; }

        public void Stop() { mode = Mode.Idle; speed = current = 0f; path.Clear(); passage?.Cancel(); pathBlocked = contactBlocked = false; }

        private void Restart() { path.Clear(); step = 0; nextSearch = 0f; pathBlocked = contactBlocked = false; }

        private void Update()
        {
            if (!Moving) return;
            if (NeedsPath() && Time.time >= nextSearch && GridPathfinder.Ready) Search();
            if (step >= path.Count) { passage.Cancel(); return; }
            Vector3 to = path[step] - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude <= ArriveDistance * ArriveDistance)
            {
                contactBlocked = false;
                if (++step >= path.Count && mode == Mode.Exit) { mode = Mode.Flee; Restart(); } // ya salió: ahora se aleja
                return;
            }
            Vector3 heading = to.normalized;
            // Gira antes de acelerar: con el blanco a un costado o atrás avanza despacio mientras se da vuelta.
            float aligned = FaceTarget ? 1f : Mathf.Clamp01(Vector3.Dot(transform.forward, heading) * .5f + .5f);
            float room = Crowding(heading, out Vector3 sidestep);
            current = Mathf.MoveTowards(current, speed * Mathf.Lerp(.35f, 1f, aligned), Acceleration * Time.deltaTime);
            current = Mathf.Min(current, speed * room); // frena en seco detrás de otro, sin chocarlo
            if (PushesDoors) { passage.Cancel(); PushDoors(heading); }
            else passage.Prepare(heading * speed, to.magnitude + ArriveDistance);
            Vector3 look = passage.Active ? passage.Direction : heading;
            if (FaceTarget)
            {
                Vector3 toTarget = FaceTarget.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > .01f) look = toTarget;
            }
            Quaternion facing = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), TurnSpeed * Time.deltaTime);
            Vector3 next = transform.position + heading * Mathf.Min(current * Time.deltaTime, to.magnitude);
            Vector3 shifted = next + Vector3.ClampMagnitude(sidestep, 1f) * (SidestepSpeed * Time.deltaTime);
            if (sidestep != Vector3.zero && GridPathfinder.CanStep(transform.position, shifted, bodyRadius, bodyHeight, PushesDoors)) next = shifted;
            if (Physics.Raycast(next + Vector3.up, Vector3.down, out var floor, 2.5f, ground, QueryTriggerInteraction.Ignore)) next.y = floor.point.y;
            // Algo se puso en el camino después de calcularlo (un auto, otro mueble): no lo atraviesa, busca de nuevo.
            bool bodyFits = GridPathfinder.CanStep(transform.position, next, bodyRadius, bodyHeight, PushesDoors);
            if (!bodyFits || !AllowsPose(next, facing))
            {
                BlockReason = bodyFits ? "la pose no cabe" : "el cuerpo choca con " + Obstacle(next);
                if (AllowsPose(transform.position, facing)) transform.rotation = facing;
                // Conserva el camino durante la apertura. Si la hoja no cede, vuelve a buscar una salida.
                contactBlocked = !passage.Active && (bodyFits || passage.TimedOut);
                if (passage.Active) return;
                path.Clear(); step = 0; nextSearch = Time.time + .2f;
                return;
            }
            contactBlocked = false;
            transform.SetPositionAndRotation(next, facing);
        }

        // Las hojas de puerta que tiene justo delante se abren hacia el otro lado (como al empujarlas con el hombro).
        private void PushDoors(Vector3 heading)
        {
            if (Time.time < nextPush) return;
            nextPush = Time.time + .15f;
            Vector3 front = transform.position + heading * (bodyRadius + .45f);
            int count = Physics.OverlapCapsuleNonAlloc(front + Vector3.up * .5f, front + Vector3.up * 1.5f, bodyRadius + .2f, Ahead, ground,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var door = PassageDoors.FromLeaf(Ahead[i]);
                Ahead[i] = null;
                if (door == null) continue;
                door.RequestPassage(transform.position);
                door.KeepClearFor(transform.position);
            }
        }

        // Tiene camino y lo sigue (aunque ahora espere en una fila): los de atrás hacen fila; si no, lo rodean.
        private bool Travelling => Moving && !Blocked && step < path.Count;

        // Paso corto y derecho hacia «point» hasta quedar a «keep» metros, sin cambiar la pose (al tirar un golpe).
        // No rodea nada: si choca con algo, se queda donde está.
        public void Lunge(Vector3 point, float keep, float metersPerSecond)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            float room = to.magnitude - keep;
            if (room <= .01f) return;
            Vector3 next = transform.position + to.normalized * Mathf.Min(room, metersPerSecond * Time.deltaTime);
            if (Physics.Raycast(next + Vector3.up, Vector3.down, out var floor, 2.5f, ground, QueryTriggerInteraction.Ignore)) next.y = floor.point.y;
            if (GridPathfinder.CanStep(transform.position, next, bodyRadius, bodyHeight, PushesDoors) && AllowsPose(next, transform.rotation))
                transform.position = next;
        }

        // Cuánto de su velocidad puede usar (0–1) según quién tiene cerca, y hacia dónde apartarse.
        private float Crowding(Vector3 heading, out Vector3 sidestep)
        {
            sidestep = Vector3.zero;
            float room = 1f;
            Vector3 here = transform.position;
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            foreach (var other in Crowd)
            {
                if (other == this) continue;
                Vector3 gap = other.transform.position - here;
                if (Mathf.Abs(gap.y) > 1f) continue;
                gap.y = 0f;
                float personal = bodyRadius + other.bodyRadius + PersonalGap;
                float distance = gap.magnitude;
                if (distance > personal * CrowdReach) continue;
                Vector3 toward = distance > .001f ? gap / distance : -heading;
                if (distance < personal) sidestep -= toward * ((personal - distance) / personal); // encimados: se separan
                if (Vector3.Dot(heading, toward) < .55f) continue; // no lo tiene delante
                if (!other.Travelling) { sidestep += (Vector3.Dot(right, toward) > 0f ? -right : right); room = Mathf.Min(room, .5f); continue; }
                if (Vector3.Dot(other.transform.forward, -toward) > .3f) { sidestep += right * .6f; continue; } // viene de frente
                room = Mathf.Min(room, Mathf.InverseLerp(personal, personal * CrowdReach, distance)); // fila
            }
            sidestep.y = 0f;
            return room;
        }

        private void LateUpdate() { if (Moving && passage.Active) passage.Animate(); }
        private void OnEnable() => Crowd.Add(this);
        private void OnDisable() { Crowd.Remove(this); passage?.Cancel(); }

        // Nombre de lo primero que toca el cuerpo en «feet» (para el registro).
        private string Obstacle(Vector3 feet)
        {
            var hits = Physics.OverlapCapsule(feet + Vector3.up * (bodyRadius + .22f), feet + Vector3.up * (bodyHeight - bodyRadius), bodyRadius,
                ground, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                if (hit.transform != transform && !hit.transform.IsChildOf(transform)) return hit.transform.parent != null ? hit.transform.parent.name + "/" + hit.name : hit.name;
            return "algo que se movió";
        }

        private bool NeedsPath()
        {
            if (step >= path.Count) return true; // sin camino o ya lo terminó
            if (mode == Mode.Seek) return (target - pathTarget).sqrMagnitude > RetargetDistance * RetargetDistance; // el blanco se movió
            return false;
        }

        private void Search()
        {
            bool found = mode == Mode.Seek ? GridPathfinder.TryFind(transform.position, target, path, seekTolerance)
                       : mode == Mode.Exit ? FindExit()
                       : FindAway();
            // Si con poca tolerancia no hay camino (el punto cae dentro de un mueble), se conforma con acercarse.
            if (!found && mode == Mode.Seek && seekTolerance < .9f) found = GridPathfinder.TryFind(transform.position, target, path);
            step = found && path.Count > 1 ? 1 : 0; // el primer punto es donde ya está
            if (!found) path.Clear();
            pathTarget = target;
            pathBlocked = !found;
            if (!found) BlockReason = "sin camino hasta el destino";
            nextSearch = Time.time + (found ? (mode == Mode.Seek ? SeekRepath : FleeRepath) : BlockedRetry) + Random.value * .2f;
        }

        private bool FindExit()
        {
            if (!GridPathfinder.TryFind(transform.position, exit, path, 1.2f)) return false;
            if (GridPathfinder.Length(path) > maxExitPath) return false; // está al fondo: no llega
            foreach (var point in path)
            {
                Vector3 gap = point - avoid;
                gap.y = 0f;
                if (gap.sqrMagnitude < avoidRadius * avoidRadius) return false; // la amenaza le tapa la salida
            }
            return true;
        }

        // Un lugar a FleeStep metros, primero derecho en contra de la amenaza y si no en abanico, al que se pueda llegar.
        private bool FindAway()
        {
            Vector3 away = transform.position - target;
            away.y = 0f;
            away = away.sqrMagnitude > .01f ? away.normalized : transform.forward;
            foreach (float angle in Fan)
            {
                Vector3 goal = transform.position + Quaternion.AngleAxis(angle, Vector3.up) * away * FleeStep;
                if (GridPathfinder.Standable(goal) && GridPathfinder.TryFind(transform.position, goal, path, 1.5f, FleeStep * 2f)) return true;
            }
            return false;
        }
    }
}
