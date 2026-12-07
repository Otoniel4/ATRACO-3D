using System;
using System.Linq;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    internal sealed class DiningMealUse
    {
        private enum Phase { Rest, Reach, Lift, Taste, Return }
        private const float Contact = .024f;
        private readonly Transform meal;
        private readonly DiningOrderBody body;
        private readonly ShopProductDefinition food;
        private readonly Renderer[] pieces;
        private readonly Renderer[] allParts;
        private readonly Vector3 cupGrip;
        private readonly Bounds[] cupParts;
        private readonly Bounds[] gripBounds = new Bounds[1];
        private Phase phase;
        private Renderer portion;
        private Renderer[] bite;
        private Transform morsel;
        private DiningOrderBody morselBody;
        private float since, next, returnTilt;
        private Vector3 grip, rest, mouthGoal, goal, gripInMorsel;
        private Quaternion restRotation;
        private PedestrianReach hand;
        private Transform seat;
        private bool heldCup;
        private bool releasedMorsel;

        internal DiningMealUse(Transform meal, DiningOrderBody body, ShopProductDefinition food, Vector3 cupGrip)
        {
            this.meal = meal;
            this.body = body;
            this.food = food;
            this.cupGrip = cupGrip;
            if (Cup) cupParts = DiningOrderBody.VisiblePartBounds(meal);
            allParts = meal.GetComponentsInChildren<MeshRenderer>();
            pieces = allParts.Where(renderer => IsEdible(food.Id, renderer.name)).ToArray();
            next = Time.time + 1.6f;
        }

        private bool Cup => !food.TwoHands;
        internal bool OwnsCup => heldCup;
        internal bool Busy => phase != Phase.Rest;
        internal bool Tasted { get; private set; }

        internal void Aim(PedestrianReach reach, CommerceHandMotion motion, Transform chair, Vector3 mouth, bool finishing)
        {
            hand = reach;
            seat = chair;
            mouthGoal = mouth + chair.forward * (Cup ? .11f : .036f)
                + chair.right * (Cup ? .048f : .022f) - chair.up * (Cup ? .062f : .008f);
            if (phase == Phase.Rest && !finishing && Time.time >= next) StartBite();
            if (phase == Phase.Rest) { motion.Release(); return; }

            goal = phase switch
            {
                Phase.Lift => grip + chair.up * (Cup ? .115f : .082f),
                Phase.Taste => mouthGoal,
                Phase.Return => grip,
                _ => grip
            };
            if (Cup)
            {
                // Conserva el contacto en la faja al inclinar el vaso y al devolverlo a la mesa.
                Quaternion rotation = CupRotation;
                bool closing = heldCup || (reach.PurchaseGrip.position - grip).sqrMagnitude <= Contact * Contact;
                reach.SetObjectPose(chair.forward, CupNormal(rotation), closing ? food.FingerCurl : 0f,
                    closing ? food.Hand?.Angles : null, food.Id, verifyProductGrip: food.Hand?.VerifyGrip == true);
                Vector3? offset = heldCup ? -(rotation * cupGrip) : null;
                reach.SetPackageFrame(meal.position, rotation, offset, productParts: cupParts);
            }
            else
            {
                reach.SetObjectPose(chair.forward, -chair.right, phase == Phase.Reach ? .32f : .60f);
                ClipFingers(reach, morsel, bite);
            }
            reach.UseUprightPayment();
            motion.Follow(reach, goal, 1.30f, .10f);
        }

        private void StartBite()
        {
            rest = meal.position;
            restRotation = meal.rotation;
            if (Cup)
            {
                if (!body.SettledOnTable) return;
                grip = rest + restRotation * cupGrip;
            }
            else
            {
                portion = pieces.FirstOrDefault(piece => piece != null && piece.enabled && piece.gameObject.activeInHierarchy);
                if (portion == null) { next = float.PositiveInfinity; return; }
                bite = BiteParts(portion);
                Bounds bounds = GetBounds(bite);
                // Un contacto al costado del trozo evita que toda la palma entre en la pieza.
                Vector3 right = seat.right;
                float side = Mathf.Abs(right.x) * bounds.extents.x + Mathf.Abs(right.z) * bounds.extents.z;
                grip = bounds.center + right * (side + .010f) + Vector3.up * .014f;
            }
            Change(Phase.Reach);
        }

        internal void LateTick()
        {
            if (phase == Phase.Rest || hand == null) return;
            Vector3 palm = hand.PurchaseGrip.position;
            bool touches = (palm - goal).sqrMagnitude <= Contact * Contact;
            float elapsed = Time.time - since;

            if (phase == Phase.Reach)
            {
                if (Cup && food.Hand?.VerifyGrip == true)
                    touches &= hand.MatchesProductGrip(seat.forward, CupNormal(CupRotation), meal.position, CupRotation, cupParts, food.Id);
                if (!touches)
                {
                    if (elapsed > 2.2f) Rest();
                    return;
                }
                if (Cup) { body.LiftFromTable(); heldCup = true; }
                else HoldPortion();
                Change(Phase.Lift);
                return;
            }

            bool moved = MoveHeld(palm);
            if (phase == Phase.Lift && (touches && moved || elapsed > 1.35f))
                Change(Phase.Taste);
            else if (phase == Phase.Taste && elapsed >= .55f && touches && moved)
            {
                Tasted = true;
                if (Cup) Change(Phase.Return);
                else
                {
                    UnityEngine.Object.Destroy(morsel.gameObject);
                    morsel = null;
                    Rest();
                }
            }
            else if (phase == Phase.Taste && elapsed > 2.0f)
                Change(Phase.Return);
            else if (phase == Phase.Return && (touches && moved || elapsed > 2.8f))
                PutBack(touches && moved);
        }

        private void HoldPortion()
        {
            morsel = new GameObject("Bocado").transform;
            morsel.SetPositionAndRotation(portion.transform.position, portion.transform.rotation);
            // Se desplaza la misma pieza visible. Mientras está en la mano se conserva su relación con la palma.
            foreach (var part in bite) part.transform.SetParent(morsel, true);
            gripInMorsel = morsel.InverseTransformPoint(grip);
            morselBody = new DiningOrderBody(morsel.gameObject, hand.transform);
            releasedMorsel = false;
        }

        private bool MoveHeld(Vector3 palm)
        {
            if (Cup)
            {
                Quaternion rotation = CupRotation;
                return body.Move(palm - rotation * cupGrip, rotation, null);
            }
            if (morsel == null) return false;
            return morselBody.Move(palm - morsel.TransformVector(gripInMorsel), morsel.rotation, meal);
        }

        private Quaternion CupRotation => Quaternion.AngleAxis(-19f * SipTilt, seat.right) * restRotation;

        private Vector3 CupNormal(Quaternion rotation)
        {
            Vector3 lateral = Vector3.ProjectOnPlane(cupGrip, Vector3.up);
            return lateral.sqrMagnitude > .0001f ? -(rotation * lateral).normalized : -seat.right;
        }

        private float SipTilt => phase switch
        {
            Phase.Taste => CounterChoreography.Blend((Time.time - since) / .38f),
            Phase.Return => returnTilt * (1f - CounterChoreography.Blend((Time.time - since) / .28f)),
            _ => 0f
        };

        private void PutBack(bool atSupport)
        {
            if (Cup)
            {
                if (atSupport && !body.Move(rest + Vector3.up * .006f, restRotation, null) && Time.time - since < 2.65f) return;
                body.SupportOnTable();
                heldCup = false;
            }
            else if (morsel != null)
            {
                if (atSupport)
                {
                    foreach (var part in bite) part.transform.SetParent(meal, true);
                    UnityEngine.Object.Destroy(morsel.gameObject);
                    morsel = null;
                }
                else
                {
                    morselBody.SupportOnTable();
                    releasedMorsel = true;
                }
            }
            Rest();
        }

        internal void Clear()
        {
            if (morsel != null) UnityEngine.Object.Destroy(morsel.gameObject);
            morsel = null;
            heldCup = false;
            Rest();
        }

        private void Rest()
        {
            Change(Phase.Rest);
            next = releasedMorsel ? float.PositiveInfinity : Time.time + (Cup ? 5.5f : 3.2f);
        }

        private void Change(Phase state)
        {
            if (state == Phase.Return) returnTilt = SipTilt;
            phase = state;
            since = Time.time;
        }

        private Renderer[] BiteParts(Renderer seed)
        {
            if (food.Id is not ("DonaFresa" or "CajaDonas")) return new[] { seed };
            var origin = seed.bounds.center;
            return allParts.Where(part => part != null && (part == seed
                || (part.name.StartsWith("Glaseado", StringComparison.OrdinalIgnoreCase)
                    || part.name.StartsWith("Chispa", StringComparison.OrdinalIgnoreCase))
                && (Vector3.ProjectOnPlane(part.bounds.center - origin, Vector3.up)).sqrMagnitude < .058f * .058f)).ToArray();
        }

        private void ClipFingers(PedestrianReach reach, Transform holder, Renderer[] renderers)
        {
            if (renderers == null || renderers.Length == 0) return;
            Bounds world = GetBounds(renderers);
            Vector3 center = holder != null ? holder.position : world.center;
            gripBounds[0] = new Bounds(world.center - center, world.size);
            reach.SetPackageFrame(center, Quaternion.identity, productParts: gripBounds);
        }

        private static Bounds GetBounds(Renderer[] renderers)
        {
            Bounds result = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) result.Encapsulate(renderers[i].bounds);
            return result;
        }

        private static bool IsEdible(string id, string name)
        {
            string prefix = id switch
            {
                "ComboBandido" or "PapasCrocantes" => "PapaDorada",
                "CroissantPanic" => "CapaHojaldre",
                "DonaFresa" or "CajaDonas" => "Masa de dona",
                "TacosSirena" => "RellenoCarne",
                "PorcionFuga" => "Pepperoni",
                _ => string.Empty
            };
            return prefix.Length > 0 && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }
    }
}
