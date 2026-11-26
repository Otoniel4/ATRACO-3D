using UnityEngine;
using UnityEngine.AI;
namespace Alarma.AI.CityLife
{
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class PedestrianMovement : MonoBehaviour,IPedestrianMotor
    {
        private CityTrafficController traffic;private int id;private bool registered;private Vector3 start,end,last;
        private Vector3 doorOffset;
        private CapsuleCollider capsule;
        private float stepProgress;
        private readonly RaycastHit[] approachHits = new RaycastHit[12];
        private readonly Collider[] approachOverlaps = new Collider[12];
        public float Speed{get;private set;}
        public bool AtStepEnd => (transform.position - end - doorOffset).sqrMagnitude < .0001f;
        public bool HasDoorOffset => doorOffset.sqrMagnitude > .000001f;
        internal Vector3 StepEnd => end + doorOffset;
        internal bool UsesTraffic(CityTrafficController controller) => registered && traffic == controller;
        public bool HasArrived=>registered && traffic.Arrived(id);
        public bool Place(int actorId,Vector3 position,CityTrafficController controller)
        {
            Suspend();GetComponent<NavMeshAgent>().enabled=false;id=actorId;traffic=controller;
            capsule = GetComponent<CapsuleCollider>();
            registered=traffic!=null && traffic.Register(id,this,position);return registered;
        }
        public void Snap(Vector3 point){transform.position=point;start=end=last=point;doorOffset=Vector3.zero;stepProgress=1f;Speed=0;}
        public void SetStep(Vector3 point)
        {
            // La reserva de la misma celda no devuelve los pies al centro mientras la mano empuja.
            if (HasDoorOffset && (point - end).sqrMagnitude < .0001f) { start = end; return; }
            start = transform.position;
            end = point;
            doorOffset = Vector3.zero;
            stepProgress = 0f;
        }
        internal bool WouldOverlap(Vector3 point,float fraction,float radius)
        {
            Vector3 next=Vector3.Lerp(start,end,Mathf.Clamp01(fraction))+doorOffset;if(Mathf.Abs(point.y-next.y)>1.8f)return false;point.y=next.y;
            float currentDistance = (transform.position-point).sqrMagnitude;
            float nextDistance = (next-point).sqrMagnitude;
            return nextDistance < radius * radius && nextDistance < currentDistance;
        }
        internal float NextProgress(float seconds, float deltaTime) => Mathf.Min(1f, stepProgress + deltaTime / seconds);

        internal void AdvanceStep(float progress, float deltaTime, bool blocked)
        {
            if (!blocked) stepProgress = progress;
            if (!AtStepEnd) transform.position = Vector3.Lerp(start, end, stepProgress) + doorOffset;
            else if (stepProgress >= 1f) transform.position = StepEnd;
            Vector3 movement=transform.position-last;
            movement.y = 0f;
            Speed=deltaTime>.00001f?movement.magnitude/deltaTime:0;last=transform.position;
            if(movement.sqrMagnitude>.000001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(movement),360f*deltaTime);
        }
        public bool MoveTo(CityPoint p)=>registered && traffic.Move(id,new Vector3(p.X,p.Y,p.Z));
        public void Pin(bool value){if(registered)traffic.Pin(id,value);}
        public void Face(Vector3 target){Vector3 d=target-transform.position;d.y=0;if(d.sqrMagnitude>.0001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(d),300f*Time.deltaTime);}
        private const float TorsoRadius = .14f, CounterHeight = 1.05f;

        // Verdadero si una cápsula entre esos dos puntos choca con algo ajeno al dar el paso o al quedar en el lugar nuevo.
        private bool Blocked(Vector3 lower, Vector3 upper, float radius, Vector3 step)
        {
            const int mask = ~(1 << 31);
            int hits = Physics.CapsuleCastNonAlloc(lower, upper, radius, step.normalized, approachHits,
                step.magnitude, mask, QueryTriggerInteraction.Ignore);
            if (hits == approachHits.Length) return true;
            for (int i = 0; i < hits; i++)
                if (approachHits[i].collider != null && !approachHits[i].collider.transform.IsChildOf(transform)) return true;
            int count = Physics.OverlapCapsuleNonAlloc(lower + step, upper + step, radius,
                approachOverlaps, mask, QueryTriggerInteraction.Ignore);
            if (count == approachOverlaps.Length) return true;
            for (int i = 0; i < count; i++)
                if (approachOverlaps[i] != null && !approachOverlaps[i].transform.IsChildOf(transform)) return true;
            return false;
        }

        public bool ApproachDoor(Vector3 stand)
        {
            if (!registered || !AtStepEnd || capsule == null || Time.deltaTime <= 0) return false;
            Vector3 wanted = stand - end;
            wanted.y = 0;
            // Una celda mide 50 cm. El ajuste conserva la reserva y comprueba todo el barrido físico.
            wanted = Vector3.ClampMagnitude(wanted, .48f);
            // A menos de 1,5 cm ya llegó: sin este margen, el vaivén del cuerpo en reposo lo hacía dar pasitos sin fin.
            if ((wanted - doorOffset).sqrMagnitude < .015f * .015f) return false;
            Vector3 step = Vector3.ClampMagnitude(wanted - doorOffset, .75f * Time.deltaTime);
            // Hasta la altura de un mostrador la persona se arrima con el ancho del torso (los pies quedan bajo el
            // tablero). De ahí para arriba cuenta la cápsula entera: frente a un mueble alto (una máquina, una pared)
            // el pecho y la cara no deben meterse en él.
            Vector3 feet = transform.TransformPoint(capsule.center) - Vector3.up * (capsule.height * .5f);
            float torso = Mathf.Min(capsule.radius, TorsoRadius), full = capsule.radius;
            Physics.SyncTransforms();
            if (Blocked(feet + Vector3.up * (torso + .025f), feet + Vector3.up * (CounterHeight - torso), torso, step)
                || Blocked(feet + Vector3.up * (CounterHeight + full), feet + Vector3.up * (capsule.height - full), full, step)) return false;
            doorOffset += step;
            start = end;
            transform.position = last = end + doorOffset;
            Speed = step.magnitude / Time.deltaTime;
            Physics.SyncTransforms();
            return true;
        }
        public void Stop(){if(registered)traffic.Stop(id);}
        public void Suspend(){if(registered)traffic.Release(id);registered=false;doorOffset=Vector3.zero;Speed=0;}
    }
}
