using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Police
{
    // Patrón State: cada estado del agente es una clase con lo que hace al entrar, en cada cuadro y al salir, y decide
    // a cuál pasar. Agregar un comportamiento (por ejemplo, pedir refuerzos) es una clase nueva: no se toca PoliceOfficer.
    public abstract class PoliceState
    {
        public virtual void Enter(PoliceOfficer officer) { }
        public abstract void Tick(PoliceOfficer officer, float dt);
        public virtual void Exit(PoliceOfficer officer) { }
    }

    // Baja de la patrulla como una persona real: sentado mirando al frente del auto gira sobre el asiento hacia la puerta
    // (0–0,3), saca la pierna y se acerca al borde de la puerta (0,3–0,55), se toma del marco y se para mientras sale
    // (0,55–0,9) y al final gira hacia el lugar. Lo mueve directo (no por el motor: dentro del auto no hay camino);
    // la pose (BajarAuto o BajarAutoDerecha, según el lado de la puerta) la pone PoliceAnimator. Después desenfunda y sale.
    public sealed class DisembarkState : PoliceState
    {
        private readonly Pose seat;
        private readonly Vector3 exit;
        private Vector3 outward, start, sill;
        private Quaternion seated, facingDoor;
        private float time;

        public DisembarkState(Pose seatPose, Vector3 exitPoint) { seat = seatPose; exit = exitPoint; }

        public override void Enter(PoliceOfficer officer)
        {
            officer.Motor.Stop();
            officer.Sidearm.Holster();
            outward = Vector3.ProjectOnPlane(exit - seat.position, Vector3.up);
            if (outward.sqrMagnitude < .001f) outward = seat.rotation * Vector3.right;
            outward.Normalize();
            Vector3 front = Vector3.ProjectOnPlane(seat.rotation * Vector3.forward, Vector3.up).normalized;
            start = seat.position + outward * .12f;
            sill = seat.position + outward * .55f;
            seated = Quaternion.LookRotation(front);
            facingDoor = Quaternion.LookRotation(outward);
            officer.transform.SetPositionAndRotation(start, seated);
            // Puerta a su izquierda (mirando al frente del auto): se toma del marco con la derecha.
            bool doorOnLeft = Vector3.Dot(outward, seat.rotation * Vector3.right) < 0f;
            officer.Body.Resume(doorOnLeft ? PolicePose.BajarAuto : PolicePose.BajarAutoDerecha);
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            time += dt / Mathf.Max(.3f, officer.Settings.ExitCarSeconds);
            Vector3 place = time < .55f
                ? Vector3.Lerp(start, sill, Ease(.3f, .55f, time))
                : Vector3.Lerp(sill, exit, Ease(.55f, .9f, time));
            officer.transform.position = place;
            if (time < .9f) officer.transform.rotation = Quaternion.Slerp(seated, facingDoor, Ease(0f, .3f, time));
            else officer.Face(officer.LastKnown, dt);
            if (time >= 1f) officer.Change(new ArriveState());
        }

        private static float Ease(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
    }

    // Corre al lugar de la denuncia con la pistola ya en la mano.
    public sealed class ArriveState : PoliceState
    {
        private const float ArriveDistance = 5f;

        public override void Enter(PoliceOfficer officer)
        {
            officer.Body.Show(PolicePose.Correr);
            officer.Sidearm.Draw();
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            officer.Sidearm.AimAt(officer.LastKnown + Vector3.up * 1.2f);
            if (officer.SuspectVisible) { officer.Change(new ChaseState()); return; }
            if (officer.DistanceTo(officer.LastKnown) < ArriveDistance) { officer.Change(new SearchState()); return; }
            officer.Motor.MoveTowards(officer.LastKnown, officer.Settings.RunSpeed);
        }
    }

    // Camina por los alrededores del último lugar conocido; si pasa el tiempo o ya no queda a quién buscar, se retira.
    public sealed class SearchState : PoliceState
    {
        private const float PointSeconds = 5f;
        private float left, nextPoint;
        private Vector3 point;

        public override void Enter(PoliceOfficer officer)
        {
            left = officer.Settings.SearchSeconds;
            nextPoint = 0f;
            officer.Body.Show(PolicePose.Caminar);
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            if (officer.SuspectVisible) { officer.Change(new ChaseState()); return; }
            left -= dt;
            nextPoint -= dt;
            if (!officer.AnyoneAtLarge || (left <= 0f && !officer.CaseOpen)) { officer.Change(new LeaveState()); return; }
            if (left <= 0f) left = officer.Settings.SearchSeconds; // con búsqueda activa, sigue revisando la zona
            if (nextPoint <= 0f || officer.DistanceTo(point) < 1f)
            {
                Vector2 offset = Random.insideUnitCircle * officer.Settings.SearchRadius;
                point = officer.LastKnown + new Vector3(offset.x, 0f, offset.y);
                nextPoint = PointSeconds;
            }
            officer.Motor.MoveTowards(point, officer.Settings.WalkSpeed);
        }
    }

    // Corre tras el sospechoso con la pistola en la mano: la primera vez que lo ve cerca le da la voz de alto
    // (ConfrontState); si está derribado o rendido va a encañonarlo; si es peligroso (armado o le disparó) y lo tiene a
    // tiro se detiene a apuntar; si lo tiene encima, lo golpea; si lo pierde de vista un rato, lo busca.
    public sealed class ChaseState : PoliceState
    {
        private float unseen;

        public override void Enter(PoliceOfficer officer)
        {
            officer.Body.Show(PolicePose.Correr);
            officer.Sidearm.Draw();
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            officer.Sidearm.AimAt(officer.AimPoint);
            if (!officer.SuspectAtLarge) { officer.Change(new SearchState()); return; }
            unseen = officer.SuspectVisible ? 0f : unseen + dt;
            if (unseen > officer.Settings.LoseSightSeconds) { officer.Change(new SearchState()); return; }
            float distance = officer.DistanceTo(officer.LastKnown);
            bool down = officer.Arrestable != null && officer.Arrestable.CanBeArrested;
            if (down && officer.SuspectVisible && distance <= officer.Settings.ArrestDistance + .4f) { officer.Change(new CoverState()); return; }
            if (!down && officer.SuspectVisible && !officer.HasWarned && !officer.SuspectDriving && distance <= officer.Settings.WarnRange) { officer.Change(new ConfrontState()); return; }
            if (officer.CloseTarget() != null) { officer.Change(new CloseControlState()); return; }
            if (!down && officer.SuspectVisible && distance <= officer.Settings.ShootRange && officer.MayShoot) { officer.Change(new AimState()); return; }
            if (down) { officer.Motor.MoveTowards(CoverSpot(officer), officer.Settings.RunSpeed, .5f); return; }
            officer.Motor.MoveTowards(officer.LastKnown, officer.Settings.RunSpeed);
        }

        // Al derribado no se le tiran todos encima: cada uno va a un punto del círculo a ArrestDistance, del lado por el
        // que llega, y así lo rodean.
        private static Vector3 CoverSpot(PoliceOfficer officer)
        {
            Vector3 from = officer.transform.position - officer.LastKnown;
            from.y = 0f;
            if (from.sqrMagnitude < .01f) from = officer.transform.forward;
            return officer.LastKnown + from.normalized * officer.Settings.ArrestDistance;
        }
    }

    // Voz de alto: se detiene, le apunta y grita «¡Alto, policía! ¡Manos arriba!» (la central lo avisa en pantalla). Le da
    // WarnSeconds para rendirse (X) sin disparar. Si se rinde va a encañonarlo; si saca el arma, dispara; si huye o se
    // termina el tiempo, lo persigue (y solo le dispara si es peligroso).
    public sealed class ConfrontState : PoliceState
    {
        private const float FleeMargin = 4f;
        private float left, startDistance;

        public override void Enter(PoliceOfficer officer)
        {
            officer.Motor.Stop();
            officer.Body.Show(PolicePose.Apuntar);
            officer.Sidearm.Draw();
            officer.Sidearm.AimAt(officer.AimPoint);
            officer.Warn();
            left = officer.Settings.WarnSeconds * officer.WarnScale;
            startDistance = officer.DistanceTo(officer.LastKnown);
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            if (!officer.SuspectAtLarge) { officer.Change(new SearchState()); return; }
            bool down = officer.Arrestable != null && officer.Arrestable.CanBeArrested;
            if (down) { officer.Change(new ChaseState()); return; } // se rindió: va a encañonarlo
            officer.Face(officer.LastKnown, dt);
            officer.Sidearm.AimAt(officer.AimPoint);
            if (officer.SuspectArmed && officer.SuspectVisible) { officer.Change(new AimState()); return; }
            left -= dt;
            bool fleeing = officer.DistanceTo(officer.LastKnown) > startDistance + FleeMargin || !officer.SuspectVisible;
            if (left <= 0f || fleeing) officer.Change(new ChaseState());
        }
    }

    // Quieto, con la pistola en la mano: apunta un momento y dispara a intervalos mientras lo vea de pie y a tiro.
    public sealed class AimState : PoliceState
    {
        private const float RangeSlack = 1.25f, UnseenLimit = 1f;
        private float wait, unseen;

        public override void Enter(PoliceOfficer officer)
        {
            officer.Motor.Stop();
            officer.Body.Show(PolicePose.Apuntar);
            officer.Sidearm.AimAt(officer.AimPoint);
            officer.Sidearm.Draw();
            wait = officer.Settings.AimSeconds;
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            if (!officer.SuspectAtLarge) { officer.Change(new SearchState()); return; }
            unseen = officer.SuspectVisible ? 0f : unseen + dt;
            bool down = officer.Arrestable != null && officer.Arrestable.CanBeArrested;
            if (down || !officer.MayShoot || unseen > UnseenLimit || officer.DistanceTo(officer.LastKnown) > officer.Settings.ShootRange * RangeSlack)
            {
                officer.Change(new ChaseState());
                return;
            }
            if (officer.CloseTarget() != null) { officer.Change(new CloseControlState()); return; }
            officer.Face(officer.LastKnown, dt);
            officer.Sidearm.AimAt(officer.AimPoint);
            wait -= dt;
            if (wait > 0f || !officer.SuspectVisible) return;
            officer.Sidearm.Fire(officer.gameObject, officer.Suspect);
            wait = officer.Settings.ShotInterval;
        }

    }

    // Cuerpo a cuerpo: guarda la pistola y le pega un puñetazo; si el golpe llega de frente, le quita vida.
    public sealed class CloseControlState : PoliceState
    {
        private GameObject target;
        private float time;
        private bool contacted;

        public override void Enter(PoliceOfficer officer)
        {
            target = officer.Suspect;
            officer.Motor.Stop();
            officer.Sidearm.Holster();
            officer.Body.Show(PolicePose.Golpear);
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            if (target == null || officer.Suspect != target || !officer.SuspectAtLarge)
            {
                officer.Change(new ChaseState());
                return;
            }
            officer.Face(target.transform.position, dt);
            // Se arrima antes del contacto: el puño llega al cuerpo.
            if (!contacted) officer.Motor.Lunge(target.transform.position, officer.Settings.CloseContactDistance, officer.Settings.RunSpeed * .5f);
            time += dt / Mathf.Max(.3f, officer.Settings.CloseSeconds);
            if (!contacted && time >= PoliceSettings.CloseContact)
            {
                contacted = true;
                Vector3 direction = target.transform.position - officer.transform.position;
                direction.y = 0f;
                var victim = Vector3.Dot(officer.transform.forward, direction.normalized) >= .7f ? officer.CloseTarget() : null;
                if (victim != null)
                {
                    Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.Punch, target.transform.position + Vector3.up * 1.3f);
                    victim.TakeDamage(officer.Settings.CloseDamage, officer.gameObject);
                    if (target.TryGetComponent<IKnockable>(out var knock)) knock.Knock(direction.normalized * officer.Settings.CloseKnock);
                }
            }
            if (time >= 1f) officer.Change(new ChaseState());
        }
    }

    // Rodea al derribado a ArrestDistance y le apunta al cuerpo en el piso. Después de ArrestSeconds encañonado, el
    // primero en cumplir el tiempo lo da por arrestado; todos lo siguen apuntando unos segundos y después se retiran.
    public sealed class CoverState : PoliceState
    {
        // Segundos de juego que siguen apuntando después del arresto: con la cámara lenta del arresto (×0,35) cubren el
        // título «TE HAN ARRESTADO» hasta que la pantalla se funde a negro.
        private const float HoldAfterArrest = 2.5f;
        private float left, hold = -1f;
        private Vector3 target;

        public override void Enter(PoliceOfficer officer)
        {
            officer.Motor.Stop();
            officer.Body.Show(PolicePose.ApuntarAbajo);
            target = officer.LastKnown + Vector3.up * .3f;
            officer.Sidearm.AimAt(target);
            officer.Sidearm.Draw();
            left = Mathf.Max(.3f, officer.Settings.ArrestSeconds);
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            bool down = officer.Arrestable != null && officer.Arrestable.CanBeArrested;
            if (!down && officer.SuspectAtLarge) { officer.Change(new ChaseState()); return; } // se levantó
            if (down && officer.Suspect != null) target = officer.Suspect.transform.position + Vector3.up * .3f;
            officer.Face(target, dt);
            officer.Sidearm.AimAt(target);
            if (!down)
            {
                // Ya arrestado (por él o por otro): lo sigue encañonando un momento y después se retira.
                if (hold < 0f) hold = HoldAfterArrest;
                hold -= dt;
                if (hold <= 0f) officer.Change(new LeaveState(caseClosed: true));
                return;
            }
            left -= dt;
            if (left > 0f) return;
            officer.ReportArrest();
        }
    }

    // Murió de un disparo: sale volando con física, el cuerpo queda unos segundos y vuelve a la reserva (Finish).
    // La central ya pidió refuerzos al enterarse de la muerte; este agente reaparecerá de pie en otro despliegue.
    public sealed class DeadState : PoliceState
    {
        private readonly Vector3 from;
        private float left;

        public DeadState(Vector3 shotFrom) => from = shotFrom;

        public override void Enter(PoliceOfficer officer)
        {
            var settings = officer.Settings;
            officer.Motor.Stop();
            officer.Sidearm.Holster();
            Vector3 push = officer.transform.position - from;
            push.y = 0f;
            push = push.sqrMagnitude > .001f ? push.normalized : -officer.transform.forward;
            officer.Ragdoll.Fall((push + Vector3.up * settings.HitLift) * settings.HitImpulse, officer.transform.position + Vector3.up * 1.2f);
            left = Random.Range(settings.CorpseSeconds.x, settings.CorpseSeconds.y);
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            left -= dt;
            if (left <= 0f) officer.Finish();
        }
    }

    // Se aleja caminando y avisa que terminó; si en el camino ve a alguien buscado, vuelve a perseguir. Con el caso
    // cerrado (hubo un arresto) ya no persigue a nadie: el que sale de la cárcel no vuelve a ser buscado.
    public sealed class LeaveState : PoliceState
    {
        private readonly bool caseClosed;
        private float left;

        public LeaveState(bool caseClosed = false) => this.caseClosed = caseClosed;

        public override void Enter(PoliceOfficer officer)
        {
            left = officer.Settings.LeaveSeconds;
            officer.Body.Show(PolicePose.Caminar);
            officer.Sidearm.Holster();
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            if (!caseClosed && officer.SuspectVisible && officer.SuspectAtLarge) { officer.Change(new ChaseState()); return; }
            officer.Motor.MoveAwayFrom(officer.LastKnown, officer.Settings.WalkSpeed);
            left -= dt;
            if (left <= 0f) officer.Finish();
        }
    }

    // Aturdido por una granada aturdidora o un táser: cae sin fuerza, queda unos segundos en el piso sin ver a nadie y
    // se levanta con su clip; después vuelve a perseguir (o a buscar si perdió al sospechoso). No muere ni pide refuerzos.
    public sealed class StunnedState : PoliceState
    {
        private readonly Vector3 from;
        private float left;
        private bool rising;

        public StunnedState(Vector3 source, float seconds) { from = source; left = seconds; }

        public override void Enter(PoliceOfficer officer)
        {
            officer.Motor.Stop();
            officer.Sidearm.Holster();
            Vector3 push = officer.transform.position - from;
            push.y = 0f;
            push = push.sqrMagnitude > .001f ? push.normalized : -officer.transform.forward;
            officer.Ragdoll.Fall((push + Vector3.up * .2f) * officer.Settings.HitImpulse * .25f, officer.transform.position + Vector3.up * 1.2f);
        }

        public override void Tick(PoliceOfficer officer, float dt)
        {
            left -= dt;
            if (left > 0f) return;
            if (!rising)
            {
                rising = true;
                left = officer.Settings.GetUpSeconds;
                officer.Body.Resume(officer.Ragdoll.BeginGetUp() ? PolicePose.LevantarseEspalda : PolicePose.LevantarseBoca);
                return;
            }
            officer.Change(officer.SuspectAtLarge ? new ChaseState() : (PoliceState)new SearchState());
        }
    }
}
