using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Alarma.AI.CityLife
{
    // Demostración local. Captura el personaje y el producto que realmente renderiza la escena.
    [DefaultExecutionOrder(150)]
    public sealed class CivilRiceReview : MonoBehaviour
    {
        private const float WalkFor = 2.1f;
        private const float PalmTolerance = .004f;
        private const float DepthToleranceMm = 1.5f;
        private const float ContactGapMm = 5f;
        private const float ApproachClearance = .055f;
        private const float MaximumClearance = .075f;
        private const float MinimumClearance = -.006f;
        [SerializeField] private Animator actor;
        [SerializeField] private AnimationClip walk;
        [SerializeField] private Camera shot;
        [SerializeField] private ShopProductDefinition definition;
        [SerializeField] private Transform packet, target;
        [SerializeField] private BoxCollider packageVolume;
        private PedestrianReach reach;
        private SkinnedMeshRenderer skin;
        private CivilRiceThumbGrip thumb;
        private Mesh bakedSkin;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private PlayableGraph graph;
        private AnimationClipPlayable motion;
        private Vector3 stop, gripOffset, graspPalm, heldOffset;
        private Quaternion facing;
        private Bounds[] collisionParts;
        private float started, contactTime, liftTime = -1f, nextCheck;
        private float palmClearance = ApproachClearance, goalClearance = ApproachClearance;
        private float penetratingAt = MinimumClearance, separatedAt = MaximumClearance;
        private float edgeOffset;
        private int edgeAttempt;
        private bool reached, walkingShot, extendShot, detailShot, finalShot, stopped;
        private string output;

        public void Configure(Animator character, AnimationClip clip, Camera camera, ShopProductDefinition product,
            Transform item, Transform marker, BoxCollider carton)
        {
            actor = character;
            walk = clip;
            shot = camera;
            definition = product;
            packet = item;
            target = marker;
            packageVolume = carton;
        }

        private void Start()
        {
            var wrist = actor.GetBoneTransform(HumanBodyBones.RightHand);
            var palm = new GameObject("Referencia de palma").transform;
            palm.SetParent(wrist, false);
            reach = actor.gameObject.AddComponent<PedestrianReach>();
            reach.Configure(palm);
            actor.applyRootMotion = false;
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (renderer.name == "CC_Base_Body") skin = renderer;
            bakedSkin = new Mesh();
            if (skin != null && skin.sharedMesh.isReadable)
                thumb = new CivilRiceThumbGrip(wrist, skin, packageVolume, bakedSkin);
            else
                Debug.LogWarning("[Civil CC5] Vuelve a abrir Alarma/Probar civil CC5 con arroz para importar los pesos de la mano.", this);
            facing = actor.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            stop = actor.transform.position;
            gripOffset = facing * definition.RightGrip;
            var packageBounds = new Bounds(packageVolume.transform.localPosition, Vector3.zero);
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = packageVolume.center + Vector3.Scale(packageVolume.size * .5f, new Vector3(x, y, z));
                Vector3 local = Quaternion.Inverse(facing) * (packageVolume.transform.TransformPoint(corner) - packet.position);
                if (x == -1 && y == -1 && z == -1) packageBounds = new Bounds(local, Vector3.zero);
                else packageBounds.Encapsulate(local);
            }
            collisionParts = new[] { packageBounds };
            graph = PlayableGraph.Create("Marcha Civil CC5");
            motion = AnimationClipPlayable.Create(graph, walk);
            AnimationPlayableOutput.Create(graph, "Civil", actor).SetSourcePlayable(motion);
            graph.Play();
            output = Path.GetFullPath("Assets/Party/Generated/CC5Review/Capturas~");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "agarre.csv"),
                "fase,error_palma_mm,distancia_piel_mm,profundidad_en_caja_mm,distancia_yema_mm,profundidad_pulgar_mm,separacion_punta_pulgar_indice_mm\n");
            started = Time.time;
        }

        private void Update()
        {
            float t = Time.time - started;
            actor.transform.position = stop - actor.transform.forward * (.95f * Mathf.Max(0f, WalkFor - t));
            if (t < WalkFor) return;
            motion.SetSpeed(0);
            if (t < WalkFor + .25f || stopped) return;

            palmClearance = Mathf.MoveTowards(palmClearance, goalClearance, .18f * Time.deltaTime);
            Vector3 clearance = actor.transform.right * palmClearance + actor.transform.forward * edgeOffset;
            if (liftTime >= 0f)
            {
                float lift = Mathf.SmoothStep(0f, 1f, (Time.time - liftTime) / .85f);
                target.position = graspPalm
                    + (Vector3.up * .21f - actor.transform.forward * .10f) * lift;
            }
            else target.position = reached ? graspPalm : packet.position + gripOffset + clearance;

            Vector3 fingers = facing * definition.Fingers;
            if (Vector3.Dot(fingers, actor.transform.forward) < 0f) fingers = -fingers;
            // Conserva un pequeño margen para la piel y bloquea el cierre contra el volumen del envase.
            reach.SetObjectPose(fingers, facing * definition.PalmNormal, definition.FingerCurl,
                definition.Hand != null ? definition.Hand.Angles : null, definition.Id);
            reach.SetPackageFrame(packet.position, facing, offsetFromPalm: liftTime >= 0f ? heldOffset : (Vector3?)null,
                productParts: collisionParts);
            reach.ReachObject(target);
        }

        private void LateUpdate()
        {
            float t = Time.time - started;
            Transform body = actor.transform;
            if (t < 2.22f)
            {
                Frame(body.position + new Vector3(2.4f, 1.28f, 2.15f), body.position + Vector3.up * .91f, 42f);
                if (!walkingShot && t > 1.25f) Capture(ref walkingShot, "01_marcha");
                return;
            }
            if (!reached)
            {
                Frame(body.position + new Vector3(1.58f, 1.40f, .98f), body.position + new Vector3(.12f, 1.17f, .24f), 38f);
                if (stopped || t < 2.65f || Time.time < nextCheck) return;
                nextCheck = Time.time + .075f;
                var sample = MeasureGrip();
                bool contact = reach.HasContact && Vector3.Distance(reach.PalmPosition, target.position) <= PalmTolerance;
                if (!contact || !ValidGrip(sample) || Mathf.Abs(palmClearance - goalClearance) > .0005f)
                {
                    if (contact && Mathf.Abs(palmClearance - goalClearance) <= .0005f)
                        AdjustContact(sample);
                    if (t > 6f)
                    {
                        Record(contact ? "agarre_bloqueado" : "sin_contacto", sample);
                        FrameGrip();
                        Capture(ref extendShot, "02_agarre_bloqueado");
                        stopped = true;
                    }
                    return;
                }
                reached = true;
                contactTime = Time.time;
                graspPalm = target.position;
                heldOffset = packet.position - reach.PalmPosition;
                thumb?.Fit(facing * definition.PalmNormal);
                Record("contacto", sample);
                Capture(ref extendShot, "02_manga_al_extender");
                return;
            }

            float wait = Time.time - contactTime;
            thumb?.Apply(Mathf.SmoothStep(0f, 1f, wait / .20f));
            if (liftTime < 0f && wait > .55f)
            {
                var settled = MeasureGrip();
                if (!ValidGrip(settled))
                {
                    reached = false;
                    AdjustContact(settled);
                    return;
                }
                heldOffset = packet.position - reach.PalmPosition;
                Record("dedos_en_reposo", settled);
                liftTime = Time.time;
            }
            if (liftTime >= 0f)
                packet.position = reach.PalmPosition + heldOffset;
            FrameGrip();
            if (liftTime < 0f && wait > .32f) Capture(ref detailShot, "03_dedos_en_el_paquete");
            if (liftTime >= 0f && !finalShot && Time.time - liftTime > .90f)
            {
                var lifted = MeasureGrip();
                var finger = thumb?.Measure() ?? (-1f, -1f, -1f);
                bool thumbContact = finger.Item1 >= 0f && finger.Item1 <= ContactGapMm
                    && finger.Item2 <= DepthToleranceMm && finger.Item3 >= CivilRiceThumbGrip.MinimumIndexClearanceMm;
                bool valid = ValidGrip(lifted);
                Record(valid ? (thumbContact ? "levantado" : "levantado_revisar_pulgar") : "revisar_agarre_alzado", lifted, finger);
                Capture(ref finalShot, valid && thumbContact ? "04_paquete_alzado" : "04_agarre_a_revisar");
            }
        }

        private static bool ValidGrip((float gap, float depth) sample)
            => sample.depth >= 0f && sample.depth <= DepthToleranceMm && sample.gap <= ContactGapMm;

        private void AdjustContact((float gap, float depth) sample)
        {
            if (sample.depth < 0f) return;
            // Busca entre la última postura que cruzó la caja y la última que quedó lejos.
            if (sample.depth > DepthToleranceMm) penetratingAt = Mathf.Max(penetratingAt, palmClearance);
            else separatedAt = Mathf.Min(separatedAt, palmClearance);
            if (separatedAt - penetratingAt > .0008f)
            {
                goalClearance = (penetratingAt + separatedAt) * .5f;
                return;
            }
            // El borde de la caja puede quedar frente al nudillo con una mano de distinto ancho.
            if (edgeAttempt >= 2) return;
            edgeOffset = ++edgeAttempt == 1 ? -.012f : .012f;
            penetratingAt = MinimumClearance;
            separatedAt = MaximumClearance;
            goalClearance = ApproachClearance;
        }

        private void FrameGrip()
        {
            Vector3 point = packet.position + Vector3.up * .105f;
            Frame(point + new Vector3(.70f, .17f, .48f), point, 30f);
        }

        private void Frame(Vector3 position, Vector3 focus, float fov)
        {
            shot.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
            shot.fieldOfView = fov;
        }

        private void Capture(ref bool taken, string file)
        {
            taken = true;
            StartCoroutine(WriteFrame(file));
        }

        private IEnumerator WriteFrame(string file)
        {
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(output, file + ".png"), image.EncodeToPNG()); }
            finally { Destroy(image); }
        }

        private (float gap, float depth) MeasureGrip()
        {
            if (skin == null) return (float.PositiveInfinity, -1f);
            skin.BakeMesh(bakedSkin);
            bakedSkin.GetVertices(vertices);
            float gap = float.PositiveInfinity;
            float depth = 0f;
            Vector3 halfSize = packageVolume.size * .5f;
            Vector3 scale = packageVolume.transform.lossyScale;
            float smallestScale = Mathf.Min(Mathf.Abs(scale.x), Mathf.Min(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            foreach (Vector3 vertex in vertices)
            {
                Vector3 local = packageVolume.transform.InverseTransformPoint(skin.transform.TransformPoint(vertex)) - packageVolume.center;
                Vector3 delta = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) - halfSize;
                float d = Mathf.Max(delta.x, Mathf.Max(delta.y, delta.z));
                depth = Mathf.Max(depth, -d * smallestScale * 1000f);
                gap = Mathf.Min(gap, Vector3.Max(delta, Vector3.zero).magnitude * smallestScale * 1000f);
            }
            return (gap, depth);
        }

        private void Record(string phase, (float gap, float depth)? measured = null,
            (float gap, float depth, float indexClearance)? measuredThumb = null)
        {
            float palmError = Vector3.Distance(reach.PalmPosition, target.position) * 1000f;
            var sample = measured ?? MeasureGrip();
            var finger = measuredThumb ?? thumb?.Measure() ?? (-1f, -1f, -1f);
            string row = System.FormattableString.Invariant(
                $"{phase},{palmError:F1},{sample.gap:F1},{sample.depth:F1},{finger.Item1:F1},{finger.Item2:F1},{finger.Item3:F1}");
            File.AppendAllText(Path.Combine(output, "agarre.csv"), row + "\n");
            Debug.Log("[Civil CC5] " + row, this);
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (bakedSkin != null) Destroy(bakedSkin);
        }
    }
}
