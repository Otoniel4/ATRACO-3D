using System;
using System.Collections.Generic;
using Alarma.AI.CityLife;
using Alarma.AI.Reactions;
using Alarma.AI.Security;
using UnityEditor;
using UnityEngine;

namespace Alarma.AI.Editor
{
    internal static class NativeNpcGestures
    {
        private const int Samples = 25;
        private const float Cycle = 2.1f;

        internal static NativeReactionLibrary Create(Animator avatar, CivilianLocomotion motion, string path)
        {
            motion.SampleIdle();
            using var ground = new SkinGround(avatar);
            var rig = new GestureRig(avatar);
            var poses = new CivilianLocomotion.Clip[Enum.GetValues(typeof(ReactionPose)).Length];
            foreach (ReactionPose pose in Enum.GetValues(typeof(ReactionPose)))
            {
                if (pose is ReactionPose.Quieto or ReactionPose.Caminar or ReactionPose.Correr) continue;
                // Pelea: clips reales (UAL) muestreados sobre este cuerpo, no gestos armados a mano.
                if (UalFightClips.Handles(pose)) { poses[(int)pose] = UalFightClips.Bake(pose, avatar, motion); continue; }
                string label = pose.ToString();
                bool kneeling = pose is ReactionPose.Arrodillarse or ReactionPose.Rendido or ReactionPose.Amarrado;
                float duration = pose switch
                {
                    ReactionPose.Arrodillarse => PleaAnimation.DescentSeconds,
                    ReactionPose.Rendido => PleaAnimation.LoopSeconds,
                    ReactionPose.Sorprendido => .7f,
                    _ => Cycle
                };
                int samples = kneeling ? Mathf.CeilToInt(30f * duration) + 1 : Samples;
                var keys = new Quaternion[samples * motion.BoneCount];
                var hips = new Vector3[samples];
                for (int sample = 0; sample < samples; sample++)
                {
                    motion.SampleIdle();
                    rig.Pose(pose, sample / (float)(samples - 1));
                    if (kneeling) rig.AlignToGround(ground);
                    rig.Validate(label, sample, keepFeetPlanted: !kneeling);
                    motion.ReadPose(keys, sample * motion.BoneCount, out hips[sample]);
                }
                poses[(int)pose] = new CivilianLocomotion.Clip(duration, 1f, keys, hips);
            }
            motion.SampleIdle();
            var library = ScriptableObject.CreateInstance<NativeReactionLibrary>();
            library.Configure(poses);
            AssetDatabase.CreateAsset(library, path);
            return library;
        }

        // «clearance» corrige cada muestra contra el tronco vestido antes de guardarla: las poses ya salen sin brazos
        // dentro del chaleco, y en juego el mismo componente cubre caminar y correr.
        // «handle» es el mango de la porra colgada en el cinturón y «baton» la porra de la mano derecha: desenfundar lleva
        // el agarre al mango, la saca hacia arriba y la trae adelante; enfundar es el mismo recorrido al revés.
        internal static CivilianLocomotion.Clip[] CreateGuard(Animator avatar, CivilianLocomotion motion, float contactAt,
            ArmBodyClearance clearance, Transform handle, Transform baton)
        {
            motion.SampleIdle();
            Vector3 handlePoint = handle.position;
            var rig = new GestureRig(avatar);
            var poses = new CivilianLocomotion.Clip[Enum.GetValues(typeof(GuardPose)).Length];
            foreach (GuardPose pose in new[] { GuardPose.Quieto, GuardPose.Golpear, GuardPose.LevantarseEspalda, GuardPose.LevantarseBoca,
                         GuardPose.Desenfundar, GuardPose.Enfundar })
            {
                string label = pose.ToString();
                var rotations = new Quaternion[Samples * motion.BoneCount];
                var hips = new Vector3[Samples];
                for (int i = 0; i < Samples; i++)
                {
                    motion.SampleIdle();
                    float phase = i / (float)(Samples - 1);
                    switch (pose)
                    {
                        case GuardPose.Quieto: rig.RestOnBelt(clearance); break;
                        case GuardPose.Golpear: rig.SwingBaton(phase, contactAt); break;
                        case GuardPose.Desenfundar: rig.DrawBaton(phase, handlePoint, baton); break;
                        case GuardPose.Enfundar: rig.DrawBaton(1f - phase, handlePoint, baton); break;
                        default:
                            rig.Pose(pose == GuardPose.LevantarseBoca ? ReactionPose.LevantarseBoca : ReactionPose.LevantarseEspalda, phase);
                            break;
                    }
                    clearance.Resolve();
                    rig.Validate(label, i);
                    motion.ReadPose(rotations, i * motion.BoneCount, out hips[i]);
                }
                poses[(int)pose] = new CivilianLocomotion.Clip(1f, 1f, rotations, hips);
            }
            motion.SampleIdle();
            return poses;
        }

        private sealed class GestureRig
        {
            private readonly Transform frame, pelvis, spine, head;
            private readonly Limb leftArm, rightArm, leftLeg, rightLeg;
            private readonly Pose leftFoot, rightFoot;
            private readonly float legLength;

            internal GestureRig(Animator avatar)
            {
                frame = avatar.transform;
                Transform Bone(HumanBodyBones bone) => avatar.GetBoneTransform(bone)
                    ?? throw new InvalidOperationException($"{avatar.name}: falta {bone} para animar reacciones.");
                pelvis = Bone(HumanBodyBones.Hips);
                spine = Bone(HumanBodyBones.Spine);
                head = Bone(HumanBodyBones.Head);
                leftArm = new Limb(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand));
                rightArm = new Limb(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand));
                leftLeg = new Limb(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot));
                rightLeg = new Limb(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot));
                leftFoot = new Pose(leftLeg.End.position, leftLeg.End.rotation);
                rightFoot = new Pose(rightLeg.End.position, rightLeg.End.rotation);
                legLength = (leftLeg.Reach + rightLeg.Reach) * .5f;
            }

            internal void Validate(string pose, int sample, bool keepFeetPlanted = true)
            {
                bool feetShifted = keepFeetPlanted && (Vector3.Distance(leftLeg.End.position, leftFoot.position) > .018f ||
                    Vector3.Distance(rightLeg.End.position, rightFoot.position) > .018f);
                if (!leftArm.HasOriginalLengths || !rightArm.HasOriginalLengths ||
                    !leftLeg.HasOriginalLengths || !rightLeg.HasOriginalLengths || feetShifted)
                    throw new InvalidOperationException($"{frame.name}: apoyo o longitud inválida en {pose}, muestra {sample}.");
            }

            // Guardia en su puesto: manos apoyadas en el cinturón, a los lados de la hebilla, con los codos abiertos. Con
            // un chaleco de este volumen las manos juntas delante obligaban a cruzar el antebrazo por su borde; así el
            // brazo baja por fuera del chaleco. La palma se coloca sobre la superficie medida del cinturón y lo que aún
            // roce lo corrige ArmBodyClearance.
            internal void RestOnBelt(ArmBodyClearance clearance)
            {
                float side = Mathf.Sign(Vector3.Dot(rightArm.Start.position - leftArm.Start.position, frame.right));
                var across = frame.right * side;
                Hold(leftArm, -across, true);
                Hold(rightArm, across, false);

                void Hold(Limb arm, Vector3 outward, bool left)
                {
                    // La muñeca queda sobre el cinturón; los dedos bajan hacia la hebilla, la palma mira al cuerpo.
                    var onBelt = pelvis.position + outward * .12f + frame.forward * .05f + frame.up * .085f;
                    arm.Aim(clearance.OutsideOf(onBelt, .035f), outward - frame.forward * .3f);
                    var palm = RigBones.PalmPose(arm.End, left);
                    var fingers = (-frame.up * .85f - outward * .35f).normalized;
                    var turn = Quaternion.LookRotation(fingers, -frame.forward) * Quaternion.Inverse(palm.rotation);
                    Orient(arm, turn);
                }
            }

            // Desenfundar con la mano derecha desde el aro del costado derecho: la mano baja al mango, toma la porra en
            // GuardBody.GrabAt (con la vara hacia abajo, igual que colgada), la saca hacia arriba y la trae adelante, baja
            // y apuntando un poco al frente, lista para correr. «baton» es la porra de la mano: su eje «up» es la vara.
            internal void DrawBaton(float phase, Vector3 handle, Transform baton)
            {
                float side = Mathf.Sign(Vector3.Dot(rightArm.Start.position - leftArm.Start.position, frame.right));
                var outward = frame.right * side;
                var grip = baton.parent;
                Vector3 rest = rightArm.End.position;
                Vector3 restShaft = baton.up;
                Vector3 reach = handle + (rightArm.End.position - grip.position); // la muñeca donde el agarre queda en el mango
                Vector3 pulled = reach + frame.up * .16f + outward * .02f;
                Vector3 ready = rightArm.Start.position + frame.forward * .26f - frame.up * .36f + outward * .06f;
                Vector3 hanging = -frame.up, held = (frame.forward * .45f - frame.up * .85f + outward * .28f).normalized;
                const float Pulled = .66f;
                float grab = GuardBody.GrabAt;
                Vector3 wrist, shaft;
                if (phase < grab)
                {
                    float s = Mathf.SmoothStep(0f, 1f, phase / grab);
                    wrist = Vector3.Lerp(rest, reach, s) + outward * (.05f * Mathf.Sin(Mathf.PI * s));
                    shaft = Vector3.Slerp(restShaft, hanging, s);
                }
                else if (phase < Pulled)
                {
                    wrist = Vector3.Lerp(reach, pulled, Mathf.SmoothStep(0f, 1f, (phase - grab) / (Pulled - grab)));
                    shaft = hanging;
                }
                else
                {
                    float s = Mathf.SmoothStep(0f, 1f, (phase - Pulled) / (1f - Pulled));
                    wrist = Vector3.Lerp(pulled, ready, s) + outward * (.04f * Mathf.Sin(Mathf.PI * s));
                    shaft = Vector3.Slerp(hanging, held, s);
                }
                rightArm.Aim(wrist, outward - frame.forward * .3f);
                // Girar la porra pide más que una pose de manos: el antebrazo gira casi todo y la muñeca se inclina un poco más.
                Orient(rightArm, Quaternion.FromToRotation(baton.up, shaft), 110f, 65f);
            }

            // Lleva la mano a la orientación «delta» (rotación en el mundo) sin estrangular la muñeca: el giro sobre el eje
            // del antebrazo lo hace el antebrazo entero (como al girar la palma), y la muñeca solo se inclina un poco. El
            // rig no tiene huesos de giro: girar solo la mano retorcía la piel y pellizcaba la manga.
            private static void Orient(Limb arm, Quaternion delta, float twistLimit = 75f, float swingLimit = 45f)
            {
                Vector3 axis = (arm.End.position - arm.Middle.position).normalized;
                var part = Vector3.Project(new Vector3(delta.x, delta.y, delta.z), axis);
                var twist = new Quaternion(part.x, part.y, part.z, delta.w);
                float size = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
                twist = size < 1e-5f ? Quaternion.identity : new Quaternion(twist.x / size, twist.y / size, twist.z / size, twist.w / size);
                var swing = delta * Quaternion.Inverse(twist);
                arm.Middle.rotation = Quaternion.RotateTowards(Quaternion.identity, twist, twistLimit) * arm.Middle.rotation;
                arm.End.rotation = Quaternion.RotateTowards(Quaternion.identity, swing, swingLimit) * arm.End.rotation;
            }

            // Porrazo de arriba hacia abajo: sube la porra por encima del hombro con el torso girado atrás, la baja en
            // diagonal hasta la altura del pecho del blanco (el contacto, en «contactAt»), sigue de largo cruzando el cuerpo
            // y vuelve a la guardia. La mano izquierda se adelanta para equilibrar.
            internal void SwingBaton(float phase, float contactAt)
            {
                float windEnd = contactAt * .6f, follow = Mathf.Min(.95f, contactAt + .14f);
                var guard = new Vector3(.14f, -.82f, .23f);
                var raised = new Vector3(.30f, .80f, -.08f);
                var contact = new Vector3(.02f, -.10f, .72f); // codo algo doblado: pega de cerca
                var through = new Vector3(-.12f, -.50f, .50f);
                Vector3 hand;
                float twist, lean, t;
                if (phase < windEnd)
                {
                    t = Mathf.SmoothStep(0f, 1f, phase / windEnd);
                    hand = Vector3.Lerp(guard, raised, t); twist = 20f * t; lean = -6f * t;
                }
                else if (phase < contactAt)
                {
                    t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(windEnd, contactAt, phase));
                    hand = Vector3.Lerp(raised, contact, t) + Vector3.up * (.14f * Mathf.Sin(t * Mathf.PI)); // en arco, no en línea recta
                    twist = Mathf.Lerp(20f, -24f, t); lean = Mathf.Lerp(-6f, 12f, t);
                }
                else if (phase < follow)
                {
                    t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(contactAt, follow, phase));
                    hand = Vector3.Lerp(contact, through, t); twist = Mathf.Lerp(-24f, -30f, t); lean = Mathf.Lerp(12f, 15f, t);
                }
                else
                {
                    t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(follow, 1f, phase));
                    hand = Vector3.Lerp(through, guard, t); twist = Mathf.Lerp(-30f, 0f, t); lean = Mathf.Lerp(15f, 0f, t);
                }
                spine.rotation = Quaternion.AngleAxis(twist, frame.up) * Quaternion.AngleAxis(lean, frame.right) * spine.rotation;
                head.rotation = Quaternion.AngleAxis(-twist * .6f, frame.up) * Quaternion.AngleAxis(-lean * .5f, frame.right) * head.rotation;
                Arm(rightArm, 1, hand, true);
                float brace = Mathf.Clamp01(1f - Mathf.Abs(phase - contactAt) / .35f);
                Arm(leftArm, -1, new Vector3(.19f, -.68f + .22f * brace, .39f + .12f * brace), false);
            }

            internal void Pose(ReactionPose pose, float phase)
            {
                float breath = Mathf.Sin(phase * 2f * Mathf.PI);
                switch (pose)
                {
                    case ReactionPose.Suplicar:
                        Stance(.41f, 29f + breath * 2f);
                        Arm(leftArm, -1, new Vector3(.07f, .38f, .48f + breath * .02f), true);
                        Arm(rightArm, 1, new Vector3(.09f, .49f, .43f + breath * .02f), true);
                        break;
                    case ReactionPose.Arrodillarse:
                        Kneel(phase);
                        Plead(0f, Ease(.02f, .67f, phase));
                        break;
                    case ReactionPose.Rendido:
                        Kneel(1f);
                        Plead(phase, 1f);
                        break;
                    case ReactionPose.Amarrado:
                        Kneel(1f);
                        Stance(0f, 11f + breath);
                        Arm(leftArm, -1, new Vector3(-.13f, -.59f, -.39f), false);
                        Arm(rightArm, 1, new Vector3(-.13f, -.61f, -.41f), false);
                        break;
                    case ReactionPose.Sorprendido:
                        float recoil = 1f - Mathf.SmoothStep(0f, .65f, phase);
                        Stance(.074f * recoil, -5.5f * recoil);
                        head.rotation = Quaternion.AngleAxis(7f * recoil, frame.right) * head.rotation;
                        Arm(leftArm, -1, new Vector3(.10f, -.66f + .28f * recoil, .22f + .14f * recoil), false);
                        Arm(rightArm, 1, new Vector3(-.09f, -.64f + .46f * recoil, .24f + .15f * recoil), true);
                        break;
                    case ReactionPose.Grabar:
                    case ReactionPose.GrabarAgachado:
                        bool hidden = pose == ReactionPose.GrabarAgachado;
                        Stance(hidden ? .38f : .035f, (hidden ? 25f : 6f) + breath);
                        Arm(leftArm, -1, new Vector3(.08f, -.75f, .20f), false);
                        break;
                    case ReactionPose.Llamar:
                        Stance(.035f, 3f + breath * 1.5f);
                        Arm(leftArm, -1, new Vector3(.10f, -.75f, .22f), false);
                        break;
                    case ReactionPose.LevantarseEspalda:
                    case ReactionPose.LevantarseBoca:
                        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .90f, phase));
                        if (rise >= .999f) break;
                        float support = 1f - rise;
                        float lean = pose == ReactionPose.LevantarseBoca ? 44f : 32f;
                        Stance(.53f * support, lean * support);
                        Arm(leftArm, -1, new Vector3(.06f, -.86f + .10f * rise, .42f * support), false);
                        Arm(rightArm, 1, new Vector3(.09f, -.80f, .53f * support), false);
                        break;
                }
            }

            internal void AlignToGround(SkinGround ground) =>
                pelvis.position += frame.up * (ground.StandingHeight - ground.MeasureHeight());

            private void Kneel(float phase)
            {
                if (phase <= 0f) return;
                Vector3 up = frame.up, front = frame.forward, right = frame.right;
                float down = Ease(.05f, .88f, phase);
                float firstStep = Ease(.11f, .68f, phase);
                float secondStep = Ease(.37f, .98f, phase);
                float transfer = Ease(.12f, .40f, phase) * (1f - Ease(.53f, .95f, phase));
                Vector3 settledHips = pelvis.position - legLength * (.48f * up + .12f * front);
                pelvis.position = Vector3.Lerp(pelvis.position, settledHips, down)
                    - legLength * transfer * (.045f * right + .04f * front);
                SetLeg(rightLeg, rightFoot, right, firstStep);
                SetLeg(leftLeg, leftFoot, -right, secondStep);

                void SetLeg(Limb leg, Pose shoe, Vector3 outward, float step)
                {
                    Vector3 thigh = (-up + .16f * front + .055f * outward).normalized;
                    Vector3 shin = (-front + .14f * up + .035f * outward).normalized;
                    Vector3 ankleAtRest = leg.Start.position + thigh * leg.UpperLength + shin * leg.LowerLength;
                    Vector3 ankle = Vector3.Lerp(shoe.position, ankleAtRest, step)
                        + up * (Mathf.Sin(Mathf.PI * step) * .09f * legLength);
                    leg.Aim(ankle, Vector3.Lerp(front, thigh, step));
                    leg.End.rotation = Quaternion.AngleAxis(137f * step, right) * shoe.rotation;
                }
            }

            private void Plead(float phase, float weight)
            {
                if (weight <= 0f) return;
                float breath = Mathf.Sin(phase * 2f * Mathf.PI);
                float request = PleaAnimation.Gesture(phase);
                Stance(0f, (7f + 5f * request + 1.2f * breath) * weight);
                head.rotation = Quaternion.AngleAxis((-5f + 4f * request - 1.1f * breath) * weight, frame.right)
                    * Quaternion.AngleAxis(2.2f * breath * weight, frame.up) * head.rotation;
                SetArm(leftArm, -1f, -.015f);
                SetArm(rightArm, 1f, .025f);

                void SetArm(Limb arm, float side, float asymmetry)
                {
                    Vector3 up = frame.up, front = frame.forward, outward = frame.right * side;
                    Vector3 target = arm.Start.position + arm.Reach * ((-.13f - .06f * request) * outward
                        + (-.37f + .10f * request + asymmetry + .015f * breath) * up
                        + (.51f + .11f * request) * front);
                    Quaternion rest = arm.End.rotation;
                    arm.Aim(Vector3.Lerp(arm.End.position, target, weight), .45f * outward - up - .16f * front);
                    var palm = RigBones.PalmPose(arm.End, side < 0f);
                    Vector3 forearm = arm.End.position - arm.Middle.position;
                    Vector3 fingers = Vector3.RotateTowards(forearm.normalized, (.68f * up + front - .18f * outward).normalized, .53f, 0f);
                    Vector3 normal = .65f * up - outward * (.46f + .28f * request) + .32f * front;
                    Quaternion hand = Quaternion.LookRotation(fingers, normal) * Quaternion.Inverse(palm.rotation) * arm.End.rotation;
                    arm.End.rotation = Quaternion.Slerp(rest, hand, weight);
                }
            }

            private static float Ease(float start, float end, float phase) =>
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, phase));

            private void Stance(float depth, float lean)
            {
                if (depth > .001f)
                {
                    pelvis.position -= legLength * depth * (frame.up + .19f * frame.forward);
                    leftLeg.Aim(leftFoot.position, frame.forward);
                    rightLeg.Aim(rightFoot.position, frame.forward);
                    leftLeg.End.rotation = leftFoot.rotation;
                    rightLeg.End.rotation = rightFoot.rotation;
                }
                spine.rotation = Quaternion.AngleAxis(lean, frame.right) * spine.rotation;
                head.rotation = Quaternion.AngleAxis(-lean * .58f, frame.right) * head.rotation;
            }

            private void Arm(Limb arm, int side, Vector3 offset, bool raised)
            {
                Vector3 outward = frame.right * side;
                Vector3 point = arm.Start.position + arm.Reach * (outward * offset.x + frame.up * offset.y + frame.forward * offset.z);
                arm.Aim(point, outward + frame.up * -.72f - frame.forward * .18f);
                var palm = RigBones.PalmPose(arm.End, side < 0);
                Vector3 along = arm.End.position - arm.Middle.position;
                Vector3 fingers = Vector3.RotateTowards(along, raised ? frame.up : frame.up * -.75f + frame.forward * .3f,
                    .72f, 0f);
                Vector3 facing = raised ? frame.forward : -outward;
                Quaternion target = Quaternion.LookRotation(fingers, facing) * Quaternion.Inverse(palm.rotation) * arm.End.rotation;
                arm.End.rotation = Quaternion.RotateTowards(arm.End.rotation, target, 72f);
            }
        }

        private sealed class SkinGround : IDisposable
        {
            private readonly Transform frame;
            private readonly SkinnedMeshRenderer[] renderers;
            private readonly Mesh mesh = new Mesh();
            private readonly List<Vector3> vertices = new List<Vector3>();

            internal float StandingHeight { get; }

            internal SkinGround(Animator avatar)
            {
                frame = avatar.transform;
                renderers = avatar.GetComponentsInChildren<SkinnedMeshRenderer>();
                StandingHeight = MeasureHeight();
            }

            internal float MeasureHeight()
            {
                float min = float.PositiveInfinity;
                Vector3 up = frame.up;
                foreach (var renderer in renderers)
                {
                    renderer.BakeMesh(mesh);
                    mesh.GetVertices(vertices);
                    Matrix4x4 toWorld = renderer.localToWorldMatrix;
                    foreach (Vector3 vertex in vertices)
                        min = Mathf.Min(min, Vector3.Dot(up, toWorld.MultiplyPoint3x4(vertex)));
                }
                if (float.IsPositiveInfinity(min))
                    throw new InvalidOperationException($"{frame.name}: falta geometría para ajustar el apoyo de las rodillas.");
                return min;
            }

            public void Dispose() => UnityEngine.Object.DestroyImmediate(mesh);
        }

        private readonly struct Limb
        {
            internal readonly Transform Start, Middle, End;
            private readonly float upper, lower;
            internal float UpperLength => upper;
            internal float LowerLength => lower;
            internal float Reach => upper + lower;
            internal bool HasOriginalLengths => Mathf.Abs(Vector3.Distance(Start.position, Middle.position) - upper) < .002f
                && Mathf.Abs(Vector3.Distance(Middle.position, End.position) - lower) < .002f;

            internal Limb(Transform start, Transform middle, Transform end)
            {
                Start = start; Middle = middle; End = end;
                upper = Vector3.Distance(start.position, middle.position);
                lower = Vector3.Distance(middle.position, end.position);
            }

            internal void Aim(Vector3 point, Vector3 bend)
            {
                Vector3 delta = point - Start.position;
                if (delta.sqrMagnitude < .000001f) return;
                Vector3 axis = delta.normalized;
                Vector3 pole = Vector3.ProjectOnPlane(bend, axis).normalized;
                if (pole.sqrMagnitude < .001f)
                    pole = Vector3.ProjectOnPlane(Middle.position - Start.position, axis).normalized;
                float length = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .001f, Reach - .001f);
                float along = (upper * upper - lower * lower + length * length) / (2f * length);
                Vector3 elbow = Start.position + axis * along + pole * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
                Start.rotation = Quaternion.FromToRotation(Middle.position - Start.position, elbow - Start.position) * Start.rotation;
                Vector3 target = Start.position + axis * length;
                Middle.rotation = Quaternion.FromToRotation(End.position - Middle.position, target - Middle.position) * Middle.rotation;
            }
        }
    }
}
