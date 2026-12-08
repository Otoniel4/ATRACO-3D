using System;
using Alarma.AI.CityLife;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.Police.Editor
{
    internal sealed class PoliceHumanoidPoses
    {
        private const int Samples = 41;
        private readonly Transform frame, pelvis, spine;
        private readonly Limb leftArm, rightArm, leftLeg, rightLeg;
        private readonly Pose leftFoot, rightFoot;
        private readonly float rightSide;
        // Ejes del cuerpo medidos en el esqueleto (cadera → cabeza y hombro izquierdo → derecho), no los del objeto del
        // Animator: en algunos uniformes ese objeto viene girado y «adelante» apuntaba a un costado (brazos cruzados).
        private readonly Vector3 bodyRight, bodyUp, bodyForward;

        private PoliceHumanoidPoses(Animator animator)
        {
            frame = animator.transform;
            Transform Bone(HumanBodyBones name) => animator.GetBoneTransform(name)
                ?? throw new InvalidOperationException($"{animator.name}: falta {name} en el uniforme.");

            pelvis = Bone(HumanBodyBones.Hips);
            spine = Bone(HumanBodyBones.Spine);
            leftArm = new Limb(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand));
            rightArm = new Limb(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand));
            leftLeg = new Limb(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot));
            rightLeg = new Limb(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot));
            leftFoot = new Pose(leftLeg.End.position, leftLeg.End.rotation);
            rightFoot = new Pose(rightLeg.End.position, rightLeg.End.rotation);
            bodyUp = (Bone(HumanBodyBones.Head).position - pelvis.position).normalized;
            bodyRight = Vector3.ProjectOnPlane(rightArm.Start.position - leftArm.Start.position, bodyUp).normalized;
            bodyForward = Vector3.Cross(bodyRight, bodyUp);
            rightSide = Mathf.Sign(Vector3.Dot(rightArm.Start.position - leftArm.Start.position, bodyRight));
        }

        internal static CivilianLocomotion.Clip[] Bake(Animator animator, CivilianLocomotion movement)
        {
            movement.SampleIdle();
            var rig = new PoliceHumanoidPoses(animator);
            var poses = new CivilianLocomotion.Clip[Enum.GetValues(typeof(PolicePose)).Length];
            foreach (PolicePose action in new[] { PolicePose.Apuntar, PolicePose.Golpear, PolicePose.ApuntarAbajo,
                         PolicePose.LevantarseEspalda, PolicePose.LevantarseBoca, PolicePose.BajarAuto, PolicePose.BajarAutoDerecha })
            {
                var hips = new Vector3[Samples];
                var rotations = new Quaternion[Samples * movement.BoneCount];
                for (int i = 0; i < Samples; i++)
                {
                    movement.SampleIdle();
                    float t = (float)i / (Samples - 1);
                    rig.Sample(action, t);
                    rig.Validate(action);
                    movement.ReadPose(rotations, i * movement.BoneCount, out hips[i]);
                }
                poses[(int)action] = new CivilianLocomotion.Clip(1f, 1f, rotations, hips);
            }
            movement.SampleIdle();
            return poses;
        }

        private void Sample(PolicePose action, float phase)
        {
            switch (action)
            {
                case PolicePose.Apuntar:
                    // Como la lámina de referencia de Alain: el brazo derecho estirado al frente a la altura del hombro, apenas
                    // flexionado y un poco hacia el centro, con la mano empuñando de canto (palma hacia adentro, nudillos
                    // arriba); el brazo izquierdo queda relajado al costado.
                    Stance(.02f, 3f);
                    Aim(bodyForward);
                    break;
                case PolicePose.Golpear:
                    // Puñetazo de derecha: guardia arriba, carga el puño junto al hombro girando el torso atrás, lo lanza
                    // a la cara del sospechoso (contacto en CloseContact) girando el torso adelante y vuelve.
                    float guard = Ease(0f, .16f, phase) * (1f - Ease(.78f, 1f, phase));
                    float load = Ease(.08f, PoliceSettings.CloseContact * .62f, phase);
                    float strike = phase < PoliceSettings.CloseContact
                        ? Ease(PoliceSettings.CloseContact * .62f, PoliceSettings.CloseContact, phase)
                        : 1f - Ease(PoliceSettings.CloseContact + .08f, .9f, phase);
                    Stance(.03f * guard, 4f * guard + 9f * strike);
                    spine.rotation = Quaternion.AngleAxis(rightSide * (14f * load * (1f - strike) - 20f * strike), bodyUp) * spine.rotation;
                    Vector3 chamber = new Vector3(.12f, -.02f, .22f), punch = new Vector3(-.16f, .06f, .97f);
                    Reach(leftArm, new Vector3(-.18f, .04f, .42f), -rightSide, guard);
                    Reach(rightArm, Vector3.Lerp(chamber, punch, strike), rightSide, guard);
                    break;
                case PolicePose.BajarAuto:
                case PolicePose.BajarAutoDerecha:
                    // Como se baja una persona de un auto (estudios de ergonomía de salida del vehículo): sentado y
                    // agachado bajo el techo gira hacia la puerta y saca la pierna (0–0,55, el desplazamiento lo hace
                    // DisembarkState); se toma del marco con la mano del lado del frente del auto y empuja con la otra en
                    // el asiento; se levanta inclinado hacia adelante (0,55–0,85) y suelta el marco al quedar de pie.
                    float sit = 1f - Ease(.55f, .85f, phase);
                    float grab = Ease(.12f, .3f, phase) * (1f - Ease(.78f, .95f, phase));
                    float push = 1f - Ease(.6f, .8f, phase);
                    float rise = Mathf.Sin(Ease(.5f, .92f, phase) * Mathf.PI);
                    Stance(.42f * sit, 8f * sit + 22f * rise);
                    var (frameArm, seatArm) = action == PolicePose.BajarAuto ? (rightArm, leftArm) : (leftArm, rightArm);
                    float frameSide = action == PolicePose.BajarAuto ? rightSide : -rightSide;
                    Reach(frameArm, new Vector3(.45f, .5f, .2f), frameSide, grab);     // marco de la puerta, arriba
                    Reach(seatArm, new Vector3(.25f, -.82f, .05f), -frameSide, push);  // empuja en el asiento
                    break;
                case PolicePose.ApuntarAbajo:
                    // Apunta al sospechoso tendido a ~2,8 m: el mismo brazo estirado de «Apuntar», bajado unos 25° desde el
                    // hombro (no la mano doblada a la altura de la cadera) y el torso apenas inclinado.
                    Stance(.03f, 6f);
                    Aim((bodyForward * .9f - bodyUp * .42f).normalized);
                    break;
                default:
                    float support = 1f - Ease(.12f, .94f, phase);
                    Stance(.49f * support, (action == PolicePose.LevantarseBoca ? 44f : 32f) * support);
                    Hands(new Vector3(.09f, -.85f, .42f), new Vector3(.09f, -.83f, .43f), support);
                    break;
            }
        }

        private void Hands(Vector3 left, Vector3 right, float weight)
        {
            Reach(leftArm, left, -rightSide, weight);
            Reach(rightArm, right, rightSide, weight);
        }

        // Brazo derecho estirado hacia «direction» (95 % de su largo, el codo apenas flexionado), 5° hacia el centro del cuerpo,
        // y la mano girada para empuñar la pistola: los dedos hacia adelante y algo abajo (rodean la empuñadura) y la palma
        // hacia adentro. PoliceSidearm después apunta el cañón al blanco exacto desde esa mano.
        private void Aim(Vector3 direction)
        {
            Vector3 outward = bodyRight * rightSide;
            Vector3 reach = Quaternion.AngleAxis(-5f * rightSide, bodyUp) * direction;
            rightArm.Solve(rightArm.Start.position + reach * (rightArm.Length * .95f), outward - bodyUp * .78f, 1f);
            Vector3 fingers = (direction - bodyUp * .35f).normalized;
            Vector3 palmFacing = Vector3.ProjectOnPlane(-outward, fingers).normalized;
            var palm = RigBones.PalmPose(rightArm.End, false); // Z hacia las puntas de los dedos, Y saliendo de la palma
            rightArm.End.rotation = Quaternion.LookRotation(fingers, palmFacing) * Quaternion.Inverse(palm.rotation) * rightArm.End.rotation;
        }

        // Lleva la mano a un punto medido desde el hombro (x hacia afuera, y arriba, z adelante; en largos de brazo).
        private void Reach(Limb arm, Vector3 target, float side, float weight)
        {
            Vector3 outward = bodyRight * side;
            arm.Solve(arm.Start.position + arm.Length * (outward * target.x + bodyUp * target.y + bodyForward * target.z),
                outward - bodyUp * .78f, weight);
        }

        private void Stance(float drop, float lean)
        {
            pelvis.position -= (bodyUp + .17f * bodyForward) * drop;
            leftLeg.Solve(leftFoot.position, bodyForward, 1f);
            rightLeg.Solve(rightFoot.position, bodyForward, 1f);
            leftLeg.End.rotation = leftFoot.rotation;
            rightLeg.End.rotation = rightFoot.rotation;
            spine.rotation = Quaternion.AngleAxis(lean, bodyRight) * spine.rotation;
        }

        private void Validate(PolicePose action)
        {
            if (!leftArm.PreservesLength || !rightArm.PreservesLength || !leftLeg.PreservesLength || !rightLeg.PreservesLength ||
                Vector3.Distance(leftLeg.End.position, leftFoot.position) > .025f ||
                Vector3.Distance(rightLeg.End.position, rightFoot.position) > .025f)
                throw new InvalidOperationException($"{frame.name}: revisa las articulaciones de {action}.");
        }

        private static float Ease(float from, float to, float phase) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, phase));

        private readonly struct Limb
        {
            internal readonly Transform Start, End;
            private readonly Transform middle;
            private readonly float upper, lower;
            internal float Length => upper + lower;
            internal bool PreservesLength => Mathf.Abs(Vector3.Distance(Start.position, middle.position) - upper) < .002f &&
                                             Mathf.Abs(Vector3.Distance(middle.position, End.position) - lower) < .002f;

            internal Limb(Transform start, Transform joint, Transform end)
            {
                Start = start;
                middle = joint;
                End = end;
                upper = Vector3.Distance(start.position, joint.position);
                lower = Vector3.Distance(joint.position, end.position);
            }

            internal void Solve(Vector3 point, Vector3 bend, float weight) => TwoBoneIk.Solve(Start, middle, End, point, bend, weight);
        }
    }
}
