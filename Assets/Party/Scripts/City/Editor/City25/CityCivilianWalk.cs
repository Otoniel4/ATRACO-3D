using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Hornea la marcha y la carrera sobre el esqueleto importado. Una captura completa (Mixamo) solo se apoya en el suelo;
    // la marcha de biblioteca (UAL) además se endereza y se le rehace el balanceo de brazos.
    internal sealed class CityCivilianWalk
    {
        [Serializable]
        private sealed class Track
        {
            public int frameCount;
            // true: captura completa (Mixamo) que se respeta tal cual; false: marcha de biblioteca que se corrige.
            public bool capture;
            public float duration, stride, legLength;
            public Vector3[] axes, hipOffsets;
            public Quaternion[] rotations;
        }

        [Serializable]
        private sealed class Document
        {
            public int version;
            public string[] bones, children;
            public Track walk, sprint;
        }

        private readonly Document document;

        // Cuánto movimiento de la captura conserva el cuerpo al caminar (1 = todo). Valores bajos dejan el torso y los
        // brazos rígidos; estos dejan un balanceo natural sin que las manos atraviesen la cadera ni las mangas.
        private const float PelvisKeepNpc = .30f, PelvisKeepPlayer = .40f;
        private const float SpineKeepNpc = .55f, SpineKeepPlayer = .75f, SpineMinDegrees = -4f, SpineMaxDegrees = 6f;
        private const float ClavicleKeepNpc = .40f, ClavicleKeepPlayer = .50f;
        // Hombros que giran contra la pierna que avanza (grados con el paso más largo).
        private const float CounterYawNpc = -7f, CounterYawPlayer = -8f;
        // Balanceo de brazos: arco de la mano (fracción del largo del brazo) y codo flexionado.
        private const float ArmArcNpc = .28f, ArmArcPlayer = .30f, ArmSwingSoftness = .75f;

        internal CityCivilianWalk(string path)
        {
            document = JsonUtility.FromJson<Document>(File.ReadAllText(path));
            if (document?.version != 1 || document.bones == null || document.bones.Length < 50 ||
                document.children?.Length != document.bones.Length)
                throw new InvalidDataException("Falta el mapa Humanoid de la locomoción.");
            CheckTrack(document.walk, "marcha UAL");
            CheckTrack(document.sprint, "carrera Mixamo");
        }

        private void CheckTrack(Track track, string label)
        {
            int count = document.bones.Length;
            if (track == null || track.frameCount < 2 || !float.IsFinite(track.duration) || track.duration <= 0f ||
                !float.IsFinite(track.stride) || track.stride <= 0f || !float.IsFinite(track.legLength) || track.legLength <= .4f ||
                track.axes?.Length != count || track.hipOffsets?.Length != track.frameCount ||
                track.rotations?.Length != track.frameCount * count)
                throw new InvalidDataException($"El ciclo de {label} está incompleto.");
        }

        internal void Bind(GameObject visual, Animator avatar, SkinnedMeshRenderer skin, string assetPath,
            bool calibratePlayerWalk = false)
        {
            var frame = avatar.transform;
            var byName = document.bones.ToDictionary(name => name, name => avatar.GetBoneTransform(Enum.Parse<HumanBodyBones>(name)));
            foreach (var pair in byName)
                if (!pair.Value) throw new InvalidDataException($"{visual.name}: falta el hueso {pair.Key} para caminar.");
            int[] order = Enumerable.Range(0, document.bones.Length).OrderBy(i => Depth(byName[document.bones[i]])).ToArray();
            var bones = order.Select(i => byName[document.bones[i]]).ToArray();
            int count = bones.Length;
            var original = bones.Select(bone => (bone.position, bone.rotation)).ToArray();
            var slots = bones.Select((bone, i) => (bone, i)).ToDictionary(pair => pair.bone, pair => pair.i);
            int hip = slots[byName["Hips"]], head = slots[byName["Head"]];
            var feet = new[] { byName["LeftFoot"], byName["RightFoot"] };
            var toes = new[] { byName["LeftToes"], byName["RightToes"] };
            var knees = new[] { byName["LeftLowerLeg"], byName["RightLowerLeg"] };
            float legLength = (LegLength("Left") + LegLength("Right")) * .5f;
            Vector3 right = Vector3.ProjectOnPlane(byName["RightUpperArm"].position - byName["LeftUpperArm"].position, frame.up).normalized;
            Vector3 forward = Vector3.Cross(right, frame.up);
            var torso = new[]
            {
                bones[hip], byName["Spine"], byName["Chest"], byName["UpperChest"], byName["Neck"], bones[head]
            };
            var torsoRestPitch = new float[torso.Length - 1];
            for (int i = 0; i < torsoRestPitch.Length; i++)
                torsoRestPitch[i] = ForwardPitch(torso[i + 1].position - torso[i].position);

            var arms = new HumanoidIdleArms(avatar);
            arms.RelaxRaisedArms();
            if (!arms.IsRelaxed) throw new InvalidOperationException($"{visual.name}: brazos fuera de reposo.");
            float idleClearance = calibratePlayerWalk ? .015f : .027f;
            ClearIdleArm(byName["LeftUpperArm"], byName["LeftHand"], -right, idleClearance);
            ClearIdleArm(byName["RightUpperArm"], byName["RightHand"], right, idleClearance);
            var standing = bones.Select(bone => new Pose(bone.localPosition, bone.localRotation)).ToArray();
            var playerFeet = calibratePlayerWalk && !document.walk.capture ? new CityPlayerWalkFeet(avatar, frame.up, forward, right) : null;
            var idle = new CivilianLocomotion.Clip(1f, 1f, standing.Select(pose => pose.rotation).ToArray(),
                new[] { standing[hip].position });
            var baked = new Mesh();
            var vertices = new List<Vector3>();
            var set = ScriptableObject.CreateInstance<CivilianLocomotionClips>();
            try
            {
                float standingFloor = Floor();
                var walk = Bake(document.walk, standingFloor, false);
                var sprint = Bake(document.sprint, standingFloor, true);
                set.Configure(idle, walk, sprint);
                AssetDatabase.CreateAsset(set, assetPath);
                visual.AddComponent<CivilianLocomotion>().Configure(bones, hip, set);
                Debug.Log($"[Civiles Humanoid] {visual.name}: marcha y huida comprobadas en "
                    + $"{document.walk.frameCount + document.sprint.frameCount} muestras.");
            }
            finally
            {
                for (int i = 0; i < count; i++)
                    bones[i].SetLocalPositionAndRotation(standing[i].position, standing[i].rotation);
                UnityEngine.Object.DestroyImmediate(baked);
                if (!AssetDatabase.Contains(set)) UnityEngine.Object.DestroyImmediate(set);
            }

            CivilianLocomotion.Clip Bake(Track source, float standingFloor, bool running)
            {
                float legScale = legLength / source.legLength;
                string label = running ? "carrera" : "marcha";
                Vector3 sourceRight = Vector3.ProjectOnPlane(source.axes[Array.IndexOf(document.bones, "RightUpperArm")]
                    - source.axes[Array.IndexOf(document.bones, "LeftUpperArm")], Vector3.up);
                if (sourceRight.sqrMagnitude < .25f || right.sqrMagnitude < .99f)
                    throw new InvalidDataException($"{visual.name}: no se pudo orientar la {label}.");
                float yaw = Vector3.SignedAngle(sourceRight, frame.InverseTransformDirection(right), Vector3.up);
                Quaternion sourceFrame = frame.rotation * Quaternion.AngleAxis(yaw, Vector3.up);
                var inverse = Quaternion.Inverse(sourceFrame);
                var references = new Quaternion[count];
                for (int i = 0; i < count; i++)
                {
                    int index = order[i];
                    string child = document.children[index];
                    Quaternion align = string.IsNullOrEmpty(child) ? Quaternion.identity : Quaternion.FromToRotation(
                        original[slots[byName[child]]].position - original[i].position, sourceFrame * source.axes[index]);
                    references[i] = inverse * align * original[i].rotation;
                }
                var keys = new Quaternion[source.frameCount * count];
                var hips = new Vector3[source.frameCount];
                var toeHeights = new float[feet.Length, source.frameCount];
                var toeFacing = new float[feet.Length, source.frameCount];
                var stridePositions = new float[feet.Length, source.frameCount];
                var toeTravel = calibratePlayerWalk && !running && !source.capture ? new float[feet.Length, source.frameCount] : null;
                float lowest = float.PositiveInfinity;
                var headToRest = Quaternion.Inverse(original[head].rotation);
                float pitch = 0f;
                for (int sample = 0; sample < source.frameCount - 1; sample++)
                    pitch += Mathf.Asin(Mathf.Clamp(Vector3.Dot(PoseAt(sample, head) * headToRest * forward, frame.up), -1f, 1f))
                        * Mathf.Rad2Deg;
                float gazeCorrection = Mathf.Min(0f, pitch / (source.frameCount - 1) + 4f);
                for (int sample = 0; sample < source.frameCount; sample++)
                {
                    bones[hip].position = original[hip].position + sourceFrame * (source.hipOffsets[sample] * legScale);
                    for (int i = 0; i < count; i++) bones[i].rotation = PoseAt(sample, i);
                    if (gazeCorrection < -.01f)
                    {
                        Quaternion pose = bones[head].rotation;
                        bones[head].rotation = Quaternion.AngleAxis(gazeCorrection,
                            Vector3.Cross(frame.up, pose * headToRest * forward)) * pose;
                    }
                    float floor = Floor();
                    if (!float.IsFinite(floor) || floor < standingFloor - .18f || !running && floor > standingFloor + .18f)
                        throw new InvalidOperationException($"{visual.name}: apoyo inválido en {label}, muestra {sample}.");
                    lowest = Mathf.Min(lowest, floor);
                    if (!running) bones[hip].position += visual.transform.up * (standingFloor - floor);
                    float weightTransfer = 0f;
                    if (!running && playerFeet != null)
                    {
                        playerFeet.ShapeStep();
                        weightTransfer = playerFeet.ShiftOntoSupport(bones[hip]);
                        bones[hip].position += frame.up * (standingFloor - Floor());
                    }
                    if (Vector3.Dot(knees[1].position - knees[0].position, right) < .03f ||
                        Vector3.Dot(feet[1].position - feet[0].position, right) < .03f)
                        throw new InvalidOperationException($"{visual.name}: piernas cruzadas en la muestra {sample}.");
                    ReadFeet(sample);
                    if (!running && !source.capture)
                    {
                        // Ajusta el torso después de medir el apoyo. Conserva la mirada de la captura.
                        Quaternion look = bones[head].rotation;
                        float stepSplit = stridePositions[0, sample] - stridePositions[1, sample];
                        AlignWalkTorso(torso, torsoRestPitch, stepSplit, weightTransfer);
                        bones[head].rotation = look;
                        float leftDepth = Vector3.Dot(byName["LeftHand"].position - bones[hip].position, forward);
                        float rightDepth = Vector3.Dot(byName["RightHand"].position - bones[hip].position, forward);
                        // Reduce el avance común de los puños y conserva el balanceo alterno capturado.
                        float commonDepth = calibratePlayerWalk ? .41f * (leftDepth + rightDepth) : 0f;
                        RelaxArmForWalk("Left", -right, leftDepth - commonDepth);
                        RelaxArmForWalk("Right", right, rightDepth - commonDepth);
                    }
                    for (int i = 0; i < count; i++) keys[sample * count + i] = bones[i].localRotation;
                    hips[sample] = bones[hip].localPosition;
                }
                if (!running && playerFeet != null)
                {
                    new CityWalkLanding(avatar, visual.transform, skin, playerFeet)
                        .Refine(bones, hip, keys, hips, source.duration, standingFloor, baked, vertices);
                    for (int sample = 0; sample < source.frameCount; sample++)
                    {
                        int key = sample == source.frameCount - 1 ? 0 : sample;
                        bones[hip].localPosition = hips[key];
                        for (int i = 0; i < count; i++) bones[i].localRotation = keys[key * count + i];
                        ReadFeet(sample);
                    }
                }
                for (int side = 0; side < feet.Length; side++)
                {
                    var frames = Enumerable.Range(0, source.frameCount);
                    float support = frames.Min(i => toeHeights[side, i]);
                    if (!float.IsFinite(support) || !running && frames.Any(i => toeHeights[side, i] < support + .035f && toeFacing[side, i] < .5f)
                        || frames.Max(i => stridePositions[side, i]) - frames.Min(i => stridePositions[side, i]) < .2f)
                        throw new InvalidOperationException($"{visual.name}: paso inválido en {label} para {feet[side].name}.");
                }
                // El mismo ajuste en toda la carrera conserva el vuelo entre apoyos.
                if (running)
                {
                    Vector3 shift = bones[hip].parent.InverseTransformVector(visual.transform.up * (standingFloor - lowest));
                    for (int i = 0; i < hips.Length; i++) hips[i] += shift;
                }
                Array.Copy(keys, 0, keys, keys.Length - count, count);
                hips[^1] = hips[0];
                // Usa la misma referencia de zancada izquierda al mezclar marcha y carrera.
                int leftLead = 0;
                for (int i = 1; i < source.frameCount - 1; i++)
                    if (stridePositions[0, i] - stridePositions[1, i] > stridePositions[0, leftLead] - stridePositions[1, leftLead])
                        leftLead = i;
                float phaseOffset = leftLead / (float)(source.frameCount - 1);
                float stride = source.stride * legScale;
                Vector2[] supportWeights = toeTravel != null
                    ? MeasureWalkSupport(toeHeights, toeFacing, toeTravel, ref stride) : null;
                Vector2 compactPasses = supportWeights != null ? FindCompactPasses(stridePositions, toeHeights, leftLead) : default;
                return new CivilianLocomotion.Clip(source.duration, stride, keys, hips, phaseOffset, supportWeights, compactPasses);

                Quaternion PoseAt(int sample, int i) => sourceFrame * source.rotations[sample * count + order[i]] * references[i];

                void ReadFeet(int sample)
                {
                    for (int side = 0; side < feet.Length; side++)
                    {
                        Vector3 shoe = (toes[side].position - feet[side].position).normalized;
                        Vector3 flat = Vector3.ProjectOnPlane(shoe, frame.up);
                        toeHeights[side, sample] = flat.sqrMagnitude >= .4f
                            ? visual.transform.InverseTransformPoint(toes[side].position).y : float.PositiveInfinity;
                        toeFacing[side, sample] = Vector3.Dot(flat.normalized, forward);
                        stridePositions[side, sample] = Vector3.Dot(feet[side].position - bones[hip].position, forward);
                        if (toeTravel != null)
                            toeTravel[side, sample] = Vector3.Dot(toes[side].position - visual.transform.position, forward);
                    }
                }
            }

            void AlignWalkTorso(Transform[] chain, float[] restPitch, float stepSplit, float weightTransfer)
            {
                Transform pelvis = chain[0];
                Transform neck = chain[^2];
                float capturedLean = ForwardPitch(neck.position - pelvis.position);
                Transform left = byName["LeftUpperLeg"], rightLeg = byName["RightUpperLeg"];
                Quaternion leftPose = left.rotation, rightPose = rightLeg.rotation;
                Vector3 pivot = (left.position + rightLeg.position) * .5f;
                float capturedPitch = ForwardPitch(chain[1].position - pelvis.position);
                float pelvicPitch = Mathf.Lerp(restPitch[0] + (calibratePlayerWalk ? 1.5f : 2.5f), capturedPitch,
                    calibratePlayerWalk ? PelvisKeepPlayer : PelvisKeepNpc);
                Quaternion correction = Quaternion.AngleAxis(pelvicPitch - capturedPitch, rightLeg.position - left.position);
                // Gira sobre el eje de las caderas para conservar el apoyo de las piernas.
                pelvis.SetPositionAndRotation(pivot + correction * (pelvis.position - pivot), correction * pelvis.rotation);
                left.rotation = leftPose;
                rightLeg.rotation = rightPose;

                // Conserva la curva de reposo de cada tramo y una parte de su movimiento.
                for (int i = 1; i < restPitch.Length; i++)
                {
                    float pitch = ForwardPitch(chain[i + 1].position - chain[i].position);
                    float relaxedPitch = restPitch[i] + Mathf.Clamp((calibratePlayerWalk ? SpineKeepPlayer : SpineKeepNpc)
                        * (pitch - restPitch[i]), SpineMinDegrees, SpineMaxDegrees);
                    chain[i].rotation = Quaternion.AngleAxis(relaxedPitch - pitch, right) * chain[i].rotation;
                }
                if (calibratePlayerWalk)
                {
                    float pulse = (capturedLean - 3f) * .24f;
                    float desiredLean = 2.1f + 1.7f * pulse / Mathf.Sqrt(1f + pulse * pulse);
                    float remaining = desiredLean - ForwardPitch(neck.position - pelvis.position);
                    chain[1].rotation = Quaternion.AngleAxis(remaining, right) * chain[1].rotation;
                }
                {
                    // El hombro acompaña al pie contrario y la caja torácica sigue la pierna que recibe el peso
                    // (jugador y NPC: sin este giro el torso va tieso como una tabla).
                    Vector3 shoulders = byName["RightUpperArm"].position - byName["LeftUpperArm"].position;
                    float yaw = Vector3.SignedAngle(right, Vector3.ProjectOnPlane(shoulders, frame.up), frame.up);
                    float counterYaw = (calibratePlayerWalk ? CounterYawPlayer : CounterYawNpc) * Mathf.Clamp(stepSplit / legLength, -1f, 1f);
                    chain[2].rotation = Quaternion.AngleAxis(1.65f * weightTransfer, forward)
                        * Quaternion.AngleAxis(Mathf.DeltaAngle(yaw, counterYaw) * .64f, frame.up) * chain[2].rotation;
                }
            }

            float ForwardPitch(Vector3 direction) =>
                Mathf.Atan2(Vector3.Dot(direction, forward), Vector3.Dot(direction, frame.up)) * Mathf.Rad2Deg;

            void RelaxArmForWalk(string side, Vector3 outside, float sampledDepth)
            {
                Transform clavicle = byName[side + "Shoulder"];
                Transform upper = byName[side + "UpperArm"];
                Transform hand = byName[side + "Hand"];
                Vector3 pelvis = bones[hip].position;
                Quaternion capturedUpper = upper.rotation;

                // Mantiene la clavícula cerca del reposo y conserva el balanceo del húmero.
                Quaternion restingClavicle = standing[slots[clavicle]].rotation;
                clavicle.localRotation = Quaternion.Slerp(restingClavicle, clavicle.localRotation, calibratePlayerWalk ? ClavicleKeepPlayer : ClavicleKeepNpc);
                upper.rotation = capturedUpper;
                if (calibratePlayerWalk)
                    hand.localRotation = Quaternion.Slerp(hand.localRotation, standing[slots[hand]].rotation, .4f);
                RelaxWalkArm(upper, byName[side + "LowerArm"], hand, byName[side + "MiddleProximal"],
                    pelvis, frame.up, forward, outside, sampledDepth, npc: !calibratePlayerWalk);
            }

            float LegLength(string side) => Vector3.Distance(byName[side + "UpperLeg"].position, byName[side + "LowerLeg"].position)
                + Vector3.Distance(byName[side + "LowerLeg"].position, byName[side + "Foot"].position);

            float Floor()
            {
                skin.BakeMesh(baked);
                baked.GetVertices(vertices);
                Matrix4x4 local = visual.transform.worldToLocalMatrix * skin.localToWorldMatrix;
                float floor = float.PositiveInfinity;
                foreach (Vector3 vertex in vertices) floor = Mathf.Min(floor, local.MultiplyPoint3x4(vertex).y);
                return floor;
            }
        }

        private static void ClearIdleArm(Transform arm, Transform hand, Vector3 outside, float clearance)
        {
            // Deja espacio para la manga cuando mezcla el reposo con el primer paso.
            Vector3 reach = hand.position - arm.position;
            arm.rotation = Quaternion.FromToRotation(reach, reach + outside * clearance) * arm.rotation;
        }

        private static void RelaxWalkArm(Transform arm, Transform forearm, Transform hand, Transform middle,
            Vector3 pelvis, Vector3 up, Vector3 forward, Vector3 outside, float sampledDepth, bool npc)
        {
            Vector3 upper = forearm.position - arm.position;
            Vector3 lower = hand.position - forearm.position;
            float upperLength = upper.magnitude, lowerLength = lower.magnitude;
            if (upperLength < .001f || lowerLength < .001f) return;
            upper /= upperLength;
            lower /= lowerLength;

            Quaternion palm = hand.rotation;
            Vector3 fingers = (middle.position - hand.position).normalized;
            float reach = upperLength + lowerLength;
            float arc = (npc ? ArmArcNpc : ArmArcPlayer) * reach;
            float center = (npc ? -.035f : .012f) * reach;
            float handDepth = npc
                ? arc * (2f / Mathf.PI) * Mathf.Atan((sampledDepth + center) / (ArmSwingSoftness * arc))
                : center + arc * (2f / Mathf.PI) * Mathf.Atan(sampledDepth / (ArmSwingSoftness * arc));
            float sampledPitch = Pitch(upper);
            float delta = Mathf.DeltaAngle(sampledPitch, Pitch(lower));
            float elbowPulse = (delta - 17f) * .065f;
            // Codo algo flexionado y que se dobla más al ir hacia adelante, como al caminar de verdad.
            float bend = npc ? Mathf.Clamp(4f + .45f * delta, 13f, 26f)
                : 15f + 7f * elbowPulse / Mathf.Sqrt(1f + elbowPulse * elbowPulse);
            // Los cuerpos Renderpeople dejan menos espacio para los puños y las mangas.
            float upperSide = Mathf.Clamp((npc ? .055f : .021f) + .58f * Vector3.Dot(upper, outside),
                npc ? .10f : .112f, npc ? .28f : .245f);
            float lowerSide = Mathf.Clamp(Vector3.Dot(lower, outside), npc ? .03f : -.020f, npc ? .15f : .11f);

            // Calcula el giro del hombro para que ambos segmentos lleven la mano junto a la cadera.
            float upperSagittal = upperLength * Mathf.Sqrt(1f - upperSide * upperSide);
            float lowerSagittal = lowerLength * Mathf.Sqrt(1f - lowerSide * lowerSide);
            float bendRadians = bend * Mathf.Deg2Rad;
            float down = upperSagittal + lowerSagittal * Mathf.Cos(bendRadians);
            float lead = lowerSagittal * Mathf.Sin(bendRadians);
            float sagittalReach = Mathf.Sqrt(down * down + lead * lead);
            float shoulderDepth = Vector3.Dot(arm.position - pelvis, forward);
            float target = Mathf.Clamp((handDepth - shoulderDepth) / sagittalReach, -.98f, .98f);
            float swing = (Mathf.Asin(target) - Mathf.Atan2(lead, down)) * Mathf.Rad2Deg;
            Vector3 along = Direction(swing + bend, lowerSide);

            arm.rotation = Quaternion.FromToRotation(upper, Direction(swing, upperSide)) * arm.rotation;
            forearm.rotation = Quaternion.FromToRotation(hand.position - forearm.position, along) * forearm.rotation;
            Quaternion wrist = Quaternion.FromToRotation(lower, along);
            Vector3 carriedFingers = wrist * fingers;
            Vector3 relaxedFingers = Vector3.RotateTowards(along, carriedFingers, 18f * Mathf.Deg2Rad, 0f);
            hand.rotation = Quaternion.FromToRotation(carriedFingers, relaxedFingers) * wrist * palm;

            float Pitch(Vector3 axis) => Mathf.Atan2(Vector3.Dot(axis, forward), -Vector3.Dot(axis, up)) * Mathf.Rad2Deg;

            Vector3 Direction(float pitch, float lateral)
            {
                float angle = pitch * Mathf.Deg2Rad;
                Vector3 swingAxis = forward * Mathf.Sin(angle) - up * Mathf.Cos(angle);
                return swingAxis * Mathf.Sqrt(1f - lateral * lateral) + outside * lateral;
            }
        }

        private static Vector2 FindCompactPasses(float[,] stridePositions, float[,] toeHeights, int leftLead)
        {
            int cycle = stridePositions.GetLength(1) - 1;
            return new Vector2(Find(0f), Find(.5f));

            float Find(float halfCycle)
            {
                int start = Mathf.RoundToInt(cycle * (halfCycle + .12f));
                int end = Mathf.RoundToInt(cycle * (halfCycle + .39f));
                int best = start;
                float bestScore = float.PositiveInfinity;
                for (int offset = start; offset <= end; offset++)
                {
                    int sample = (leftLead + offset) % cycle;
                    float separation = Mathf.Abs(stridePositions[0, sample] - stridePositions[1, sample]);
                    float height = Mathf.Abs(toeHeights[0, sample] - toeHeights[1, sample]);
                    float score = separation + .25f * (float.IsFinite(height) ? height : .15f);
                    if (score >= bestScore) continue;
                    best = offset;
                    bestScore = score;
                }
                return best / (float)cycle;
            }
        }

        private static Vector2[] MeasureWalkSupport(float[,] heights, float[,] facing, float[,] travel, ref float stride)
        {
            int cycle = heights.GetLength(1) - 1;
            var weights = new Vector2[cycle + 1];
            float slide = 0f, total = 0f;
            for (int side = 0; side < 2; side++)
            {
                float floor = float.PositiveInfinity;
                for (int frame = 0; frame < cycle; frame++) floor = Mathf.Min(floor, heights[side, frame]);
                for (int frame = 0; frame < cycle; frame++)
                {
                    int previous = (frame + cycle - 1) % cycle;
                    int next = (frame + 1) % cycle;
                    float sweep = (travel[side, previous] - travel[side, next]) * cycle * .5f;
                    // En apoyo la punta queda baja y retrocede respecto al cuerpo.
                    float low = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.012f, .036f, heights[side, frame] - floor));
                    float flat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, .78f, facing[side, frame]));
                    float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, .85f, sweep / stride));
                    float support = low * flat * back;
                    weights[frame][side] = support;
                    slide += sweep * support * support;
                    total += support * support;
                }
            }
            weights[cycle] = weights[0];
            if (total > 1f) stride = Mathf.Clamp(slide / total, stride * .85f, stride * 1.15f);
            return weights;
        }

        private static int Depth(Transform bone)
        {
            int depth = 0;
            for (var parent = bone.parent; parent; parent = parent.parent) depth++;
            return depth;
        }
    }
}
