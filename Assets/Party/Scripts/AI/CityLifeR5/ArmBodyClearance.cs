using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Choque real entre los brazos y el tronco vestido (cuerpo, chaleco, cinturón y accesorios). El editor mide el
    // tronco una vez y lo guarda como un mapa de radios alrededor de la columna: para cada altura y ángulo, hasta dónde
    // llega la superficie. Cada cuadro, después de la animación, se recorre el brazo con esferas del grosor de la manga;
    // si alguna entra, primero se gira el codo hacia afuera sin mover la mano (las manos juntas siguen juntas) y, si no
    // basta, se abre el brazo entero. Vale para cualquier pose: quieto, caminar, correr o golpear.
    [DefaultExecutionOrder(200)] // después de quien escribe la pose (GuardBody / PoliceAnimator, 80)
    [DisallowMultipleComponent]
    public sealed class ArmBodyClearance : MonoBehaviour
    {
        private const float Cell = .015f;
        private const int Sectors = 96;
        private const float Margin = .008f;
        private const float Armpit = .15f; // por encima el brazo sale por la sisa y siempre toca el tronco
        private const int Passes = 16, HandPart = 2;
        private static readonly float[] Signs = { 1f, -1f };
        private const float UpperThickness = .046f, LowerThickness = .040f, HandThickness = .022f;

        [Serializable]
        private struct Arm
        {
            public Transform Upper, Lower, Hand, Tip;
            public Rigidbody Body; // con el ragdoll activo los huesos son de la física: no se tocan
        }

        [SerializeField] private Transform anchor;
        [SerializeField] private Vector3 axisInAnchor;
        [SerializeField] private Quaternion frameInAnchor = Quaternion.identity;
        [SerializeField] private float bottom;
        [SerializeField] private int rows;
        [SerializeField] private float[] radius = Array.Empty<float>();
        [SerializeField] private Arm left, right;
        private Vector3 origin;
        private Quaternion toShell = Quaternion.identity;

        // Mide el tronco con los puntos del mundo que da el editor (TorsoVertices.Gather).
        public void Configure(Animator avatar, IReadOnlyList<Vector3> torso)
        {
            if (torso == null || torso.Count == 0) throw new InvalidOperationException($"{avatar.name}: sin tronco para los choques de brazos.");
            Transform Bone(HumanBodyBones bone) => avatar.GetBoneTransform(bone)
                ?? throw new InvalidOperationException($"{avatar.name}: falta {bone} para los choques de brazos.");
            anchor = Bone(HumanBodyBones.Spine);
            var frame = avatar.transform;
            Vector3 hips = Bone(HumanBodyBones.Hips).position;
            Vector3 chest = (avatar.GetBoneTransform(HumanBodyBones.Chest) ?? anchor).position;
            axisInAnchor = anchor.InverseTransformPoint((hips + chest) * .5f);
            frameInAnchor = Quaternion.Inverse(anchor.rotation) * frame.rotation;
            left = MakeArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal);
            right = MakeArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal);

            Refresh();
            float low = float.MaxValue, high = float.MinValue;
            foreach (var point in torso) { float h = ToShell(point).y; low = Mathf.Min(low, h); high = Mathf.Max(high, h); }
            bottom = low;
            rows = Mathf.CeilToInt((high - low) / Cell) + 1;
            var raw = new float[rows * Sectors];
            foreach (var point in torso)
            {
                Locate(ToShell(point), out int row, out int sector, out float distance);
                raw[row * Sectors + sector] = Mathf.Max(raw[row * Sectors + sector], distance);
            }
            // La superficie viene muestreada cada centímetro, así que el mapa no se ensancha (eso hacía el tronco más gordo
            // que el chaleco real); solo una celda vacía toma el mayor de sus vecinas.
            radius = (float[])raw.Clone();
            for (int row = 0; row < rows; row++)
                for (int sector = 0; sector < Sectors; sector++)
                {
                    if (raw[row * Sectors + sector] > 0f) continue;
                    float value = 0f;
                    for (int r = Mathf.Max(0, row - 1); r <= Mathf.Min(rows - 1, row + 1); r++)
                        for (int k = -1; k <= 1; k++) value = Mathf.Max(value, raw[r * Sectors + (sector + k + Sectors) % Sectors]);
                    radius[row * Sectors + sector] = value;
                }

            Arm MakeArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, HumanBodyBones tip)
                => new Arm { Upper = Bone(upper), Lower = Bone(lower), Hand = Bone(hand), Tip = avatar.GetBoneTransform(tip) };
        }

        private void Awake()
        {
            left.Body = left.Upper != null ? left.Upper.GetComponent<Rigidbody>() : null;
            right.Body = right.Upper != null ? right.Upper.GetComponent<Rigidbody>() : null;
        }

        private void LateUpdate() => Resolve();

        // Corrige ambos brazos en la pose actual. El editor lo llama al hornear poses; en juego, cada cuadro.
        public void Resolve()
        {
            if (anchor == null || radius.Length == 0) return;
            Refresh();
            Resolve(left);
            Resolve(right);
        }

        // El punto llevado en horizontal, desde el eje del tronco, hasta «gap» por fuera de la superficie a esa altura.
        // Sirve para colocar las manos sobre el cuerpo vestido (por ejemplo, juntas delante del cinturón).
        public Vector3 OutsideOf(Vector3 world, float gap)
        {
            Refresh();
            Vector3 local = ToShell(world);
            if (local.y < bottom || local.y > bottom + rows * Cell) return world;
            Locate(local, out int row, out int sector, out float distance);
            Vector3 flat = new Vector3(local.x, 0f, local.z);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
            Vector3 placed = flat.normalized * (radius[row * Sectors + sector] + gap) + Vector3.up * local.y;
            return origin + toShell * placed;
        }

        // Cuánto entra el brazo más metido (con su grosor) en el tronco; negativo si ambos quedan fuera.
        public float Depth()
        {
            if (anchor == null || radius.Length == 0) return float.NegativeInfinity;
            Refresh();
            return Mathf.Max(Depth(left), Depth(right));
        }

        // Corrige según qué parte entra, en pasos cortos hasta que el brazo queda libre:
        //  - brazo o antebrazo: el codo gira alrededor de la línea hombro-muñeca, sin mover la mano (las manos juntas
        //    siguen juntas y el antebrazo pasa por delante del chaleco);
        //  - mano, o si girar el codo no mejora: la muñeca se aparta del tronco (IK de dos huesos);
        //  - si nada de eso alcanza, el brazo entero se abre unos grados.
        private void Resolve(Arm arm)
        {
            if (arm.Upper == null || (arm.Body != null && !arm.Body.isKinematic)) return;
            Quaternion hand = arm.Hand.rotation;
            for (int pass = 0; pass < Passes; pass++)
            {
                float depth = Depth(arm, out int part, out Vector3 at);
                if (depth <= 0f) break;
                if (part < HandPart && TurnElbow(arm, depth)) { arm.Hand.rotation = hand; continue; }
                if (part == HandPart || pass < Passes / 2)
                {
                    Vector3 away = toShell * new Vector3(at.x, 0f, at.z).normalized;
                    Reach(arm, arm.Hand.position + away * (depth + .004f));
                }
                else Open(arm, 3f);
                arm.Hand.rotation = hand; // la mano conserva su orientación en el mundo
            }
        }

        // Prueba giros del codo en ambos sentidos y aplica el que menos entra (el menor giro que deja libre el brazo);
        // false si ninguno mejora.
        private bool TurnElbow(Arm arm, float current)
        {
            Quaternion upper = arm.Upper.rotation, lower = arm.Lower.rotation;
            Vector3 shoulder = arm.Upper.position, wrist = arm.Hand.position;
            Vector3 line = (wrist - shoulder).normalized;
            Vector3 bent = arm.Lower.position - shoulder;
            float best = current, bestAngle = 0f;
            for (float angle = 10f; angle <= 120f && best > 0f; angle += 10f)
                foreach (float sign in Signs)
                {
                    Orbit(angle * sign);
                    float depth = Depth(arm, out _, out _);
                    if (depth < best - .001f) { best = depth; bestAngle = angle * sign; }
                    arm.Upper.rotation = upper;
                    arm.Lower.rotation = lower;
                }
            if (bestAngle == 0f) return false;
            Orbit(bestAngle);
            return true;

            void Orbit(float angle)
            {
                Vector3 elbow = shoulder + Quaternion.AngleAxis(angle, line) * bent;
                arm.Upper.rotation = Quaternion.FromToRotation(arm.Lower.position - shoulder, elbow - shoulder) * arm.Upper.rotation;
                arm.Lower.rotation = Quaternion.FromToRotation(arm.Hand.position - arm.Lower.position, wrist - arm.Lower.position) * arm.Lower.rotation;
            }
        }

        // Abre el brazo entero hacia el costado (alrededor del eje adelante del cuerpo).
        private void Open(Arm arm, float degrees)
        {
            Vector3 forward = toShell * Vector3.forward, shoulder = arm.Upper.position, bent = arm.Lower.position - shoulder;
            float sign = Flat(shoulder + Quaternion.AngleAxis(10f, forward) * bent) >= Flat(shoulder + Quaternion.AngleAxis(-10f, forward) * bent) ? 1f : -1f;
            arm.Upper.rotation = Quaternion.AngleAxis(degrees * sign, forward) * arm.Upper.rotation;
        }

        // IK de dos huesos: lleva la muñeca al punto manteniendo el plano en que está doblado el codo.
        private static void Reach(Arm arm, Vector3 point)
        {
            Vector3 shoulder = arm.Upper.position;
            float upper = Vector3.Distance(shoulder, arm.Lower.position), lower = Vector3.Distance(arm.Lower.position, arm.Hand.position);
            Vector3 delta = point - shoulder;
            if (delta.sqrMagnitude < 1e-6f) return;
            Vector3 axis = delta.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(arm.Lower.position - shoulder, axis);
            pole = pole.sqrMagnitude < 1e-6f ? Vector3.ProjectOnPlane(Vector3.down, axis).normalized : pole.normalized;
            float length = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
            float along = (upper * upper - lower * lower + length * length) / (2f * length);
            Vector3 elbow = shoulder + axis * along + pole * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            arm.Upper.rotation = Quaternion.FromToRotation(arm.Lower.position - shoulder, elbow - shoulder) * arm.Upper.rotation;
            Vector3 target = shoulder + axis * length;
            arm.Lower.rotation = Quaternion.FromToRotation(arm.Hand.position - arm.Lower.position, target - arm.Lower.position) * arm.Lower.rotation;
        }

        private float Flat(Vector3 world)
        {
            Vector3 local = ToShell(world);
            return local.x * local.x + local.z * local.z;
        }

        private float Depth(Arm arm) => Depth(arm, out _, out _);

        // Punto más metido del brazo: cuánto entra, en qué parte (0 brazo, 1 antebrazo, 2 mano) y dónde está.
        private float Depth(Arm arm, out int part, out Vector3 at)
        {
            part = 0;
            at = Vector3.zero;
            if (arm.Upper == null) return float.NegativeInfinity;
            float depth = float.NegativeInfinity;
            int worstPart = 0;
            Vector3 worst = Vector3.zero;
            float armpit = ToShell(arm.Upper.position).y - Armpit;
            Vector3 shoulder = arm.Upper.position, elbow = arm.Lower.position, wrist = arm.Hand.position;
            Vector3 fingers = arm.Tip != null ? arm.Tip.position + (arm.Tip.position - wrist) * .6f
                : wrist + (wrist - elbow).normalized * .14f;
            Span(shoulder, elbow, UpperThickness, 8, 0);
            Span(elbow, wrist, LowerThickness, 8, 1);
            Span(wrist, fingers, HandThickness, 5, HandPart);
            part = worstPart;
            at = worst;
            return depth;

            void Span(Vector3 a, Vector3 b, float thickness, int count, int piece)
            {
                for (int i = 0; i <= count; i++)
                {
                    Vector3 local = ToShell(Vector3.Lerp(a, b, i / (float)count));
                    if (local.y > armpit) continue;
                    float d = Penetration(local, thickness + Margin);
                    if (d <= depth) continue;
                    depth = d; worstPart = piece; worst = local;
                }
            }
        }

        private float Penetration(Vector3 local, float thickness)
        {
            if (local.y < bottom || local.y > bottom + rows * Cell) return float.NegativeInfinity;
            Locate(local, out int row, out int sector, out float distance);
            return radius[row * Sectors + sector] + thickness - distance;
        }

        private void Refresh()
        {
            origin = anchor.TransformPoint(axisInAnchor);
            toShell = anchor.rotation * frameInAnchor;
        }

        private Vector3 ToShell(Vector3 world) => Quaternion.Inverse(toShell) * (world - origin);

        private void Locate(Vector3 local, out int row, out int sector, out float distance)
        {
            distance = Mathf.Sqrt(local.x * local.x + local.z * local.z);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg + 180f;
            sector = Mathf.Clamp(Mathf.FloorToInt(angle / 360f * Sectors), 0, Sectors - 1);
            row = Mathf.Clamp(Mathf.FloorToInt((local.y - bottom) / Cell), 0, rows - 1);
        }
    }
}
