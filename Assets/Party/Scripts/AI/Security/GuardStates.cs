using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.AI.Security
{
    // Patrón State: cada estado del guardia es una clase con lo que hace al entrar, en cada cuadro y al salir, y decide
    // a cuál pasar. «Watches»: en ese estado atiende lo que ve y oye para salir a enfrentar a alguien.
    public abstract class GuardState
    {
        public virtual bool Watches => false;
        public virtual void Enter(SecurityGuard guard) { }
        public abstract void Tick(SecurityGuard guard, float dt);
        public virtual void Exit(SecurityGuard guard) { }
    }

    // En su puesto, mirando a los lados (SentryLook), con la porra enfundada.
    public sealed class PostState : GuardState
    {
        public override bool Watches => true;

        public override void Enter(SecurityGuard guard)
        {
            guard.Motor.Stop();
            guard.Body.DrawBaton(false);
            guard.Body.Show(GuardPose.Quieto);
            if (guard.Sentry != null) guard.Sentry.enabled = true;
            guard.Calm(); // de vuelta en el puesto, olvida la provocación
        }

        public override void Tick(SecurityGuard guard, float dt) { }

        public override void Exit(SecurityGuard guard) { if (guard.Sentry != null) guard.Sentry.enabled = false; }
    }

    // Antes de correr: quieto y mirando al sospechoso, saca la porra del cinturón con la mano derecha.
    public sealed class GuardDrawState : GuardState
    {
        private float time;

        public override void Enter(SecurityGuard guard)
        {
            guard.Motor.Stop();
            guard.Body.Show(GuardPose.Desenfundar);
        }

        public override void Tick(SecurityGuard guard, float dt)
        {
            if (guard.Suspect != null) guard.Face(guard.Suspect.transform.position, dt);
            time += dt / guard.Settings.DrawSeconds;
            if (time < 1f) return;
            guard.Change(guard.SuspectActive ? new GuardChaseState() : new GuardHolsterState());
        }
    }

    // Terminó la persecución: guarda la porra en el cinturón y recién después camina de vuelta.
    public sealed class GuardHolsterState : GuardState
    {
        private float time;

        public override void Enter(SecurityGuard guard)
        {
            guard.Motor.Stop();
            guard.Body.Show(GuardPose.Enfundar);
        }

        public override void Tick(SecurityGuard guard, float dt)
        {
            time += dt / guard.Settings.HolsterSeconds;
            if (time >= 1f) guard.Change(new ReturnState());
        }
    }

    // Corre con la porra en la mano hacia el sospechoso, empujando las puertas al pasar; a distancia de golpe, golpea.
    // Va adonde lo vio por última vez: si el sospechoso se esconde, llega a ese lugar, mira alrededor y, si no vuelve a
    // verlo en unos segundos, regresa. También regresa si se rinde, lo arrestan o se aleja del local, o si en varios
    // segundos no logra avanzar (lo deja escrito en la consola con el motivo).
    public sealed class GuardChaseState : GuardState
    {
        private const float StuckWindow = 4f, StuckDistance = .5f, LoseSight = 5f, Reached = .8f, CalmDown = 2f;
        private Vector3 lastSeen, checkFrom;
        private float unseen, checkAt, calm;

        public override void Enter(SecurityGuard guard)
        {
            guard.Body.Show(GuardPose.Correr); // ya con la porra en la mano
            guard.Motor.PushesDoors = true;
            if (guard.Suspect != null) lastSeen = guard.Suspect.transform.position;
            checkFrom = guard.transform.position;
            checkAt = Time.time + StuckWindow;
        }

        public override void Exit(SecurityGuard guard) => guard.Motor.PushesDoors = false;

        public override void Tick(SecurityGuard guard, float dt)
        {
            if (!guard.SuspectActive) { guard.Change(new GuardHolsterState()); return; }
            // Solo lo vio sospechoso y ya guardó el arma (o soltó la bolsa): lo deja ir.
            calm = !guard.Provoked && !Suspicious.Looks(guard.Suspect) ? calm + dt : 0f;
            if (calm > CalmDown) { guard.Change(new GuardHolsterState()); return; }
            if (guard.SeesSuspect()) { lastSeen = guard.Suspect.transform.position; unseen = 0f; }
            else if ((unseen += dt) > LoseSight) { guard.Change(new GuardHolsterState()); return; } // lo perdió
            if (guard.CanStrike(guard.Settings.StrikeDistance)) { guard.Change(new StrikeState()); return; }

            if (unseen > 0f && guard.DistanceTo(lastSeen) < Reached)
            {
                // Llegó adonde lo vio: se queda girando para buscarlo.
                guard.Motor.Stop();
                guard.SetFacing(guard.transform.rotation * Quaternion.Euler(0f, 120f * dt, 0f));
                checkFrom = guard.transform.position; checkAt = Time.time + StuckWindow;
                return;
            }
            guard.Motor.MoveTowards(lastSeen, guard.Settings.RunSpeed, .35f);
            if (Time.time < checkAt) return;
            float moved = Vector3.Distance(guard.transform.position, checkFrom);
            checkFrom = guard.transform.position; checkAt = Time.time + StuckWindow;
            if (moved >= StuckDistance) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[Guardias] {guard.name} deja de perseguir: no avanza ({guard.Motor.BlockReason}) | en {guard.transform.position:F1}, sospechoso a {guard.DistanceTo(lastSeen):F1} m", guard);
#endif
            guard.Change(new GuardHolsterState()); // no hay camino: vuelve a cuidar la puerta
        }
    }

    // Un golpe de porra: levanta, baja y, si el blanco sigue al alcance en el momento justo, le quita vida y lo empuja.
    public sealed class StrikeState : GuardState
    {
        private float time;
        private bool landed;

        public override void Enter(SecurityGuard guard)
        {
            guard.Motor.Stop();
            guard.Body.Show(GuardPose.Golpear);
        }

        public override void Tick(SecurityGuard guard, float dt)
        {
            var settings = guard.Settings;
            if (guard.Suspect != null)
            {
                guard.Face(guard.Suspect.transform.position, dt);
                // Se arrima mientras levanta la porra: pega de cerca, no desde lejos.
                if (!landed) guard.Motor.Lunge(guard.Suspect.transform.position, settings.StrikeContact, settings.WalkSpeed * 1.5f);
            }
            time += dt / Mathf.Max(.3f, settings.StrikeSeconds);
            if (!landed && time >= Mathf.Clamp(settings.HitAt, .18f, .82f))
            {
                landed = true;
                if (guard.CanStrike(settings.StrikeReach))
                {
                    Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.Punch, guard.transform.position + guard.transform.forward * .8f + Vector3.up * 1.3f);
                    guard.Victim?.TakeDamage(settings.Damage, guard.gameObject);
                    guard.Knockable?.Knock(guard.transform.forward * settings.PushSpeed);
                }
            }
            if (time >= 1f) guard.Change(new GuardChaseState());
        }
    }

    // Murió de un disparo: cae con física, el cuerpo queda unos segundos y desaparece; un rato después llega un guardia
    // nuevo a su puesto (el mismo objeto, de pie y con su estado inicial).
    public sealed class GuardDeadState : GuardState
    {
        private readonly Vector3 from;
        private float left;
        private bool vanished;

        public GuardDeadState(Vector3 shotFrom) => from = shotFrom;

        public override void Enter(SecurityGuard guard)
        {
            var settings = guard.Settings;
            guard.Motor.Stop();
            guard.Body.DrawBaton(false);
            if (guard.Sentry != null) guard.Sentry.enabled = false;
            Vector3 push = guard.transform.position - from;
            push.y = 0f;
            push = push.sqrMagnitude > .001f ? push.normalized : -guard.transform.forward;
            guard.Ragdoll.Fall((push + Vector3.up * .15f) * settings.HitImpulse, guard.transform.position + Vector3.up * 1.2f);
            left = Random.Range(settings.CorpseSeconds.x, settings.CorpseSeconds.y);
        }

        public override void Tick(SecurityGuard guard, float dt)
        {
            left -= dt;
            if (left > 0f) return;
            if (!vanished)
            {
                vanished = true;
                left = guard.Settings.RespawnSeconds;
                guard.Vanish();
                return;
            }
            guard.Reappear();
            guard.Change(new PostState());
        }
    }

    // Camina de vuelta a su puesto; atento por si vuelve a ver u oír algo.
    public sealed class ReturnState : GuardState
    {
        private const float Arrived = .6f, GiveUp = 5f;
        private float blocked;

        public override bool Watches => true;

        public override void Enter(SecurityGuard guard)
        {
            guard.Body.DrawBaton(false);
            guard.Body.Show(GuardPose.Caminar);
        }

        public override void Tick(SecurityGuard guard, float dt)
        {
            if (guard.DistanceTo(guard.Post) > Arrived)
            {
                guard.Motor.MoveTowards(guard.Post, guard.Settings.WalkSpeed);
                blocked = guard.Motor.Blocked ? blocked + dt : 0f;
                if (blocked > GiveUp) guard.Change(new PostState()); // no puede volver: vigila desde donde quedó
                return;
            }
            guard.Motor.Stop();
            guard.SetFacing(guard.PostFacing);
            guard.Change(new PostState());
        }
    }

    // Aturdido por una granada aturdidora o un táser: cae, queda unos segundos en el piso y se levanta con su clip; si el
    // sospechoso sigue cerca vuelve a enfrentarlo, si no regresa a su puesto.
    public sealed class GuardStunnedState : GuardState
    {
        private readonly Vector3 from;
        private float left;
        private bool rising;

        public GuardStunnedState(Vector3 source, float seconds) { from = source; left = seconds; }

        public override void Enter(SecurityGuard guard)
        {
            guard.Motor.Stop();
            guard.Body.DrawBaton(false);
            if (guard.Sentry != null) guard.Sentry.enabled = false;
            Vector3 push = guard.transform.position - from;
            push.y = 0f;
            push = push.sqrMagnitude > .001f ? push.normalized : -guard.transform.forward;
            guard.Ragdoll.Fall((push + Vector3.up * .2f) * guard.Settings.HitImpulse * .3f, guard.transform.position + Vector3.up * 1.2f);
        }

        public override void Tick(SecurityGuard guard, float dt)
        {
            left -= dt;
            if (left > 0f) return;
            if (!rising)
            {
                rising = true;
                left = guard.Settings.GetUpSeconds;
                guard.Body.Resume(guard.Ragdoll.BeginGetUp() ? GuardPose.LevantarseEspalda : GuardPose.LevantarseBoca);
                return;
            }
            if (guard.Sentry != null) guard.Sentry.enabled = true;
            guard.Change(guard.SuspectActive ? new GuardDrawState() : (GuardState)new ReturnState());
        }
    }
}

namespace Alarma.AI.Security
{
    // Le apuntan con un arma: se queda quieto, guarda la porra y levanta las manos mirando a quien le apunta. Mientras le
    // sigan apuntando no se mueve; cuando dejan de hacerlo cuenta ComplianceSeconds (según la dificultad) y vuelve a
    // enfrentar al sospechoso, o a su puesto si ya no hay nadie. Con bridas se lo puede amarrar mientras está rendido.
    public sealed class GuardComplyState : GuardState
    {
        private float grace;

        public override void Enter(SecurityGuard guard)
        {
            guard.Motor.Stop();
            guard.Body.DrawBaton(false);
            guard.Body.Show(GuardPose.Quieto);
            guard.Hands.Show(GuardHands.Raised);
            if (guard.Sentry != null) guard.Sentry.enabled = false;
            grace = guard.ComplianceSeconds;
        }

        public override void Tick(SecurityGuard guard, float dt)
        {
            if (guard.Suspect != null) guard.Face(guard.Suspect.transform.position, dt);
            if (guard.Aimed) { grace = guard.ComplianceSeconds; return; }
            grace -= dt;
            if (grace > 0f) return;
            guard.Change(guard.SuspectActive && guard.SeesSuspect() ? new GuardDrawState() : (GuardState)new ReturnState());
        }

        public override void Exit(SecurityGuard guard) => guard.Hands.Show(GuardHands.Free);
    }

    // Amarrado con bridas: manos atrás, quieto en el lugar. Pasado un buen rato logra soltarse y vuelve a su puesto.
    public sealed class GuardTiedState : GuardState
    {
        private float left;

        public GuardTiedState(float seconds) => left = seconds;

        public override void Enter(SecurityGuard guard)
        {
            guard.Motor.Stop();
            guard.Body.DrawBaton(false);
            guard.Body.Show(GuardPose.Quieto);
            guard.Hands.Show(GuardHands.Tied);
            if (guard.Sentry != null) guard.Sentry.enabled = false;
        }

        public override void Tick(SecurityGuard guard, float dt)
        {
            left -= dt;
            if (left <= 0f) guard.Change(new ReturnState());
        }

        public override void Exit(SecurityGuard guard) => guard.Hands.Show(GuardHands.Free);
    }
}
