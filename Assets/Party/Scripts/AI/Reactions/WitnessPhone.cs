using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.Player.Items;

namespace Alarma.AI.Reactions
{
    // Lo que se ve de un testigo que graba y llama: el celular en la mano y, sobre su cabeza, la barra de la llamada que
    // se va llenando (siempre de cara a la cámara). Al llevarlo al oído conserva el contacto con los dedos.
    [DefaultExecutionOrder(210)]
    public sealed class WitnessPhone : MonoBehaviour
    {
        private const float RegripSeconds = .25f; // igual que REGRIP en build_npc_reaction_clips.py
        private const float DropSeconds = 4f;
        private const float WristLimit = 40f;
        private const float LiftTime = .86f, RaiseTime = .88f, StowTime = .97f;
        private const float HangUpTime = 1.18f;
        private const float ReleaseTime = .23f;
        private const float PocketStart = .58f, LowerDelay = .10f;
        // Centro del auricular en el prop importado: arriba y en la cara de la pantalla.
        public static readonly Vector3 Speaker = new Vector3(0f, .0625f, .0059f);
        [SerializeField] private GameObject phone;
        [SerializeField] private Transform bar, fill;
        [SerializeField, Tooltip("Ancho de la barra llena, en metros.")] private float width = .5f;
        [SerializeField, Tooltip("Dónde va el celular respecto de la muñeca al grabar y al hablar.")] private Pose filmGrip, callGrip;
        [SerializeField] private Transform head, hips, upper, forearm, wrist;
        [SerializeField] private Transform rightThigh;
        [SerializeField] private Vector3 pocketInThigh, forearmPalmNormal;
        [SerializeField] private Vector3 earInHead;
        [SerializeField] private Vector3[] headProfile;
        [SerializeField] private Quaternion headAxes;
        [SerializeField] private Rigidbody handset;
        [SerializeField] private HandPose handsetGrip;
        [SerializeField] private Vector3 fingerAxis;
        [SerializeField] private Quaternion palmInWrist;
        [SerializeField] private PhoneCapture capture;
        [SerializeField] private bool femaleCapture;
        [SerializeField] private bool lowCallElbow;
        private CommerceFingerPose fingers;
        private NpcReactionAnimator reactionAnimator;
        private bool calling;
        private float grip; // 0 = agarre de grabar, 1 = agarre de hablar
        private float dropUntil;
        private float phaseTime;
        private bool stowing;
        private bool stowFromEar;
        private bool hangingUp;
        private bool showing;
        private bool hasArmPose;
        private Pose armPose, phaseStart;
        private Vector3 armBend, phaseBend;

        public bool AtEar => showing && calling && phone && phone.activeSelf
            && (capture == null ? grip >= .99f : phaseTime >= RaiseTime);

        internal float HangUpGlance => ScreenCheck(phaseTime + Time.deltaTime);
        internal float RunBlend => stowing && hangingUp ? Mathf.SmoothStep(0f, 1f, (phaseTime - .44f) / .63f) : 1f;
        internal bool RightHandBusy => showing || stowing && phaseTime + Time.deltaTime < StowDuration;
        private float StowDuration => hangingUp ? HangUpTime : StowTime;

        internal bool TryGetCallGesture(out PhoneCapture.Sample gesture, out float weight)
        {
            gesture = default;
            weight = 0f;
            if (!showing || !calling || capture == null) return false;
            float time = phaseTime + Time.deltaTime - RaiseTime;
            if (time <= 0f) return false;
            var take = femaleCapture ? capture.female.call : capture.male.call;
            gesture = take.At(Mathf.PingPong(time / take.duration, 1f));
            weight = Mathf.SmoothStep(0f, 1f, time / .26f);
            return true;
        }

        public void Configure(GameObject phoneModel, Transform barRoot, Transform barFill, float barWidth, Pose film, Pose call)
        {
            phone = phoneModel; bar = barRoot; fill = barFill; width = barWidth; filmGrip = film; callGrip = call;
        }

        public void ConfigureContact(Animator avatar, Vector3 ear, Vector3[] profile, Rigidbody body, HandPose pose)
        {
            head = avatar.GetBoneTransform(HumanBodyBones.Head);
            hips = avatar.GetBoneTransform(HumanBodyBones.Hips);
            upper = avatar.GetBoneTransform(HumanBodyBones.RightUpperArm);
            forearm = avatar.GetBoneTransform(HumanBodyBones.RightLowerArm);
            wrist = avatar.GetBoneTransform(HumanBodyBones.RightHand);
            rightThigh = avatar.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            earInHead = head.InverseTransformPoint(ear);
            headProfile = profile;
            headAxes = Quaternion.Inverse(head.rotation) * avatar.transform.rotation;
            handset = body;
            handsetGrip = pose;
            var palm = RigBones.PalmPose(wrist);
            palmInWrist = Quaternion.Inverse(wrist.rotation) * palm.rotation;
            fingerAxis = palmInWrist * Vector3.forward;
            forearmPalmNormal = forearm.InverseTransformDirection(palm.rotation * Vector3.up);
            Vector3 pocket = rightThigh.position + avatar.transform.right * .068f
                + avatar.transform.forward * .081f + avatar.transform.up * .015f;
            pocketInThigh = rightThigh.InverseTransformPoint(pocket);
        }

        public void ConfigureCapture(TextAsset source, bool female, bool lowElbow)
        {
            capture = PhoneCapture.Load(source);
            femaleCapture = female;
            lowCallElbow = lowElbow;
        }

        public void Show(float progress, bool onCall)
        {
            if (dropUntil > 0f) return;
            float filled = width * Mathf.Clamp01(progress);
            if (!showing || calling != onCall || stowing) BeginPhase();
            if (!showing) { grip = onCall ? 1f : 0f; Hold(); }
            stowing = false;
            calling = onCall;
            showing = true;
            if (capture == null) phone.SetActive(true);
            bar.gameObject.SetActive(true);
            fill.localScale = new Vector3(filled, fill.localScale.y, 1f);
            fill.localPosition = new Vector3((filled - width) * .5f, 0f, -.002f); // crece desde la izquierda, delante del fondo
        }

        public void Hide()
        {
            showing = stowing = hasArmPose = false;
            if (phone && dropUntil <= 0f) phone.SetActive(false);
            if (bar) bar.gameObject.SetActive(false);
        }

        public void Stow(bool completedCall = false)
        {
            if (capture == null || !showing || dropUntil > 0f) { Hide(); return; }
            bar.gameObject.SetActive(false);
            stowFromEar = calling && phaseTime >= RaiseTime * .73f;
            hangingUp = completedCall && AtEar;
            BeginPhase();
            showing = false;
            stowing = true;
        }

        private void BeginPhase()
        {
            phaseTime = 0f;
            phaseStart = hasArmPose ? armPose : ActorPose();
            phaseBend = hasArmPose ? armBend : transform.InverseTransformDirection((forearm.position - upper.position).normalized);
        }

        private Pose ActorPose() => new Pose(transform.InverseTransformPoint(wrist.position),
            Quaternion.Inverse(transform.rotation) * wrist.rotation);

        public void Drop(Vector3 velocity)
        {
            if (!phone || !phone.activeSelf || !handset || dropUntil > 0f) { Hide(); return; }
            showing = stowing = hasArmPose = false;
            bar.gameObject.SetActive(false);
            phone.transform.SetParent(null, true);
            phone.layer = 0;
            handset.isKinematic = false;
            handset.detectCollisions = true;
            handset.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            handset.linearVelocity = velocity;
            handset.angularVelocity = transform.right * 6f + transform.up * 2f;
            dropUntil = Time.time + DropSeconds;
        }

        private void Awake()
        {
            if (wrist) fingers = new CommerceFingerPose(wrist);
            reactionAnimator = GetComponent<NpcReactionAnimator>();
        }

        private void OnEnable()
        {
            if (dropUntil > 0f) PutAway();
        }

        private void Update() => fingers?.Restore();

        private void OnDisable()
        {
            fingers?.Restore();
            if (dropUntil > 0f && phone) phone.SetActive(false);
            Hide();
        }

        private void OnDestroy()
        {
            if (dropUntil > 0f && phone) Destroy(phone);
        }

        private void LateUpdate()
        {
            if (dropUntil > 0f)
            {
                if (Time.time >= dropUntil) PutAway();
                return;
            }
            if (!showing && !stowing) return;
            float contact = 0f;
            if (capture != null) ApplyCapture();
            else
            {
                float target = calling ? 1f : 0f;
                if (!Mathf.Approximately(grip, target))
                {
                    grip = Mathf.MoveTowards(grip, target, Time.deltaTime / RegripSeconds);
                    Hold();
                }
                contact = Mathf.SmoothStep(0f, 1f, grip);
                if (head && contact > 0f) ReachEar(contact);
            }
            if (!phone.activeSelf)
            {
                if (stowing && phaseTime >= StowDuration) reactionAnimator?.SettleReleasedPhoneArm();
                return;
            }
            if (handsetGrip)
            {
                if (capture == null) wrist.rotation = LimitWrist(wrist.rotation);
                fingers?.ApplyAuthored(1f, handsetGrip, 1f);
            }
            else fingers?.Apply(1f, Mathf.Lerp(.53f, .72f, contact));
            var view = Camera.main;
            if (view != null) bar.rotation = view.transform.rotation;
        }

        private void ApplyCapture()
        {
            phaseTime += Time.deltaTime;
            var call = femaleCapture ? capture.female : capture.male;
            if (stowing)
            {
                float duration = StowDuration;
                float progress = phaseTime / duration;
                float release = Mathf.SmoothStep(0f, 1f, (phaseTime - duration) / ReleaseTime);
                if (release >= 1f) { Hide(); return; }
                float pocket = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PocketStart, 1f, progress));
                var lower = stowFromEar ? call.lower : capture.lowerRecord;
                var lowering = lower.At((phaseTime - LowerDelay) / (duration - LowerDelay));
                if (pocket > 0f)
                {
                    // Mantiene el giro inicial para que la muñeca no cambie de sentido al orientar la carcasa al bolsillo.
                    var wristAtEntry = lower.At((duration * PocketStart - LowerDelay) / (duration - LowerDelay));
                    lowering.fingers = wristAtEntry.fingers;
                    lowering.normal = wristAtEntry.normal;
                }
                ApplySample(lowering, 0f, pocket: pocket, release: release);
                if (progress >= 1f) phone.SetActive(false);
                return;
            }

            var entry = calling ? call.raise : capture.lift;
            var steady = calling ? call.call : capture.record;
            float entryTime = calling ? RaiseTime : LiftTime;
            float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(entryTime * .73f, entryTime, phaseTime));
            float loop = Mathf.PingPong(Mathf.Max(0f, phaseTime - entryTime) / steady.duration, 1f);
            var sample = PhoneCapture.Sample.Mix(entry.At(phaseTime / entryTime), steady.At(loop), settle);
            float draw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, .68f, phaseTime / LiftTime));
            ApplySample(sample, calling ? settle : 0f, recording: !calling, pocket: calling ? 0f : 1f - draw);
            if (!phone.activeSelf && (calling || phaseTime >= LiftTime * .30f)) phone.SetActive(true);
        }

        private float ScreenCheck(float time)
        {
            if (!stowing || !hangingUp) return 0f;
            return Mathf.SmoothStep(0f, 1f, (time - .17f) / .23f)
                * (1f - Mathf.SmoothStep(0f, 1f, (time - .53f) / .25f));
        }

        private void ApplySample(PhoneCapture.Sample sample, float contact, bool recording = false, float pocket = 0f, float release = 0f)
        {
            float length = Vector3.Distance(upper.position, forearm.position) + Vector3.Distance(forearm.position, wrist.position);
            Vector3 target = upper.position + transform.TransformDirection(sample.hand) * length;
            Vector3 bend = transform.TransformDirection(sample.elbow);
            bool wideSleeve = femaleCapture && !lowCallElbow;
            Quaternion rotation = Quaternion.LookRotation(transform.TransformDirection(sample.fingers),
                transform.TransformDirection(sample.normal)) * Quaternion.Inverse(palmInWrist);
            Vector3 offset = wrist.InverseTransformDirection(wrist.TransformVector(callGrip.position));
            Quaternion gripInverse = Quaternion.Inverse(callGrip.rotation);
            Quaternion earFrame = head.rotation * headAxes;
            Vector3 outward = earFrame * Vector3.right;
            Vector3 earPoint = head.TransformPoint(earInHead);
            if (recording)
            {
                // La toma de texto aporta el recorrido y el codo. Para filmar, la lente mira hacia delante.
                target += transform.up * .095f + transform.forward * .038f + transform.right * (.038f * (1f - pocket));
                Quaternion film = Quaternion.LookRotation(-transform.forward + transform.up * .20f, transform.up) * gripInverse;
                rotation = Quaternion.Slerp(rotation, film, .88f);
            }
            if (contact > 0f)
            {
                Vector3 forward = earFrame * Vector3.forward;
                Vector3 speaker = earPoint + outward * .004f;
                // El auricular queda arriba y el extremo del micrófono se orienta hacia la boca.
                float tilt = femaleCapture ? -.42f : -1.10f;
                if (lowCallElbow) tilt = femaleCapture ? -.65f : -1.05f;
                Quaternion atEar = Quaternion.LookRotation(-outward - .17f * forward,
                    earFrame * Vector3.up + (tilt + .09f * sample.fingers.z) * forward);
                Quaternion wristAtEar = atEar * gripInverse;
                target = Vector3.Lerp(target, speaker - atEar * Speaker - wristAtEar * offset, contact);
                rotation = Quaternion.Slerp(rotation, wristAtEar, contact);
            }
            if (pocket > 0f && hips)
            {
                Vector3 opening = rightThigh ? rightThigh.TransformPoint(pocketInThigh)
                    : hips.position + transform.right * .16f + transform.forward * .10f - transform.up * .035f;
                opening += transform.right * (stowing ? .093f : .050f);
                Quaternion atPocket = Quaternion.LookRotation(-transform.forward, -transform.up - transform.right * .22f);
                Quaternion wristAtPocket = atPocket * gripInverse;
                Vector3 edge = new Vector3(0f, Mathf.Lerp(.035f, -.036f, stowing ? pocket : 0f), 0f);
                Vector3 approach = transform.forward * (stowing ? .106f + .065f * Mathf.Sin(pocket * Mathf.PI) : .047f);
                target = Vector3.Lerp(target, opening + approach - atPocket * edge - wristAtPocket * offset, pocket);
                rotation = Quaternion.Slerp(rotation, wristAtPocket, pocket);
            }
            float blend = Mathf.SmoothStep(0f, 1f, phaseTime / (stowing ? .34f : .28f));
            target = Vector3.Lerp(transform.TransformPoint(phaseStart.position), target, blend);
            rotation = Quaternion.Slerp(transform.rotation * phaseStart.rotation, rotation, blend);
            target = Vector3.Lerp(target, wrist.position, release);
            rotation = Quaternion.Slerp(rotation, wrist.rotation, release);
            if (recording && wideSleeve)
            {
                float drawClearance = .058f * pocket * Mathf.SmoothStep(0f, 1f, (phaseTime - .12f) / .12f);
                target += transform.forward * drawClearance;
            }
            float screenCheck = ScreenCheck(phaseTime);
            if (screenCheck > 0f)
            {
                // Al terminar la llamada gira la pantalla hacia sí antes de bajar al bolsillo.
                Vector3 screenCenter = upper.position + length * (transform.forward * .45f - transform.up * .26f + transform.right * .27f);
                Vector3 toEyes = head.position + transform.up * .08f - screenCenter;
                Quaternion screen = Quaternion.LookRotation(toEyes, transform.up) * Quaternion.AngleAxis(-18f, Vector3.forward);
                Quaternion handAtScreen = screen * gripInverse;
                target = Vector3.Lerp(target, screenCenter - handAtScreen * offset, screenCheck);
                rotation = Quaternion.Slerp(rotation, handAtScreen, screenCheck);
            }
            if (stowing && phaseTime < .78f)
            {
                float clear = Mathf.SmoothStep(0f, 1f, phaseTime / .19f)
                    * (1f - Mathf.SmoothStep(0f, 1f, (phaseTime - .27f) / .51f));
                target += (transform.right * .096f + transform.forward * .048f) * (clear * (1f - screenCheck));
            }
            Quaternion handsetRotation = rotation * callGrip.rotation;
            Vector3 center = target + rotation * offset;
            if (calling && !stowing && contact < 1f)
            {
                // Entra al oído desde el costado. El arco hace espacio para girar el teléfono delante de la mejilla.
                float approach = Mathf.SmoothStep(0f, 1f, (phaseTime / RaiseTime - .20f) / .36f) * (1f - contact);
                float gap = Vector3.Dot(earPoint + outward * .058f - center, outward);
                target += outward * (Mathf.Max(0f, gap) * approach);
                center = target + rotation * offset;
            }
            target += HeadClearance(center, handsetRotation, outward) * (1f - release);
            bend = Vector3.Lerp(transform.TransformDirection(phaseBend), bend, blend);
            if (screenCheck > 0f)
                bend = Vector3.Lerp(bend, transform.TransformDirection(new Vector3(.55f, -1f, .24f)), screenCheck);
            float wristContact = stowing && stowFromEar ? 1f - Mathf.SmoothStep(0f, 1f, phaseTime / .25f) : contact;
            if (!stowing || phaseTime < StowDuration)
            {
                float clearance = wideSleeve ? 1.18f : .19f;
                bend += (transform.right * (1f - .60f * pocket) + transform.forward * (.30f * (1f - pocket))) * clearance;
            }
            float lowElbow = lowCallElbow ? contact : 0f;
            // Con el auricular colocado, el codo descansa abajo y un poco por delante del costado.
            Vector3 lowPole = transform.TransformDirection(new Vector3(.20f, -1f, .28f));
            bend = Vector3.Lerp(bend, lowPole, lowElbow);
            Vector3 reach = (target - upper.position).normalized;
            Vector3 pole = Vector3.ProjectOnPlane(bend, reach);
            Vector3 aligned = Vector3.ProjectOnPlane(-(rotation * fingerAxis), reach);
            float poleAdjustment = (6f + (femaleCapture ? 34f : 44f) * contact) * Mathf.Deg2Rad * (1f - lowElbow);
            if (pole.sqrMagnitude > .001f && aligned.sqrMagnitude > .001f)
                bend = Vector3.RotateTowards(pole.normalized, aligned.normalized, poleAdjustment, 0f);
            // La manga de este avatar necesita que el codo quede un poco más fuera al acercar el teléfono a la oreja.
            if (wideSleeve && contact > 0f)
                bend = Vector3.Lerp(bend, transform.TransformDirection(new Vector3(.42f, -.66f, .27f)), contact);
            bend = Vector3.Lerp(bend, (forearm.position - upper.position).normalized, release);
            TwoBoneIk.Solve(upper, forearm, wrist, target, bend, 1f);
            // Resuelve la pronación en el antebrazo sin arrastrar el teléfono ni la mano fuera del oído.
            if (forearmPalmNormal.sqrMagnitude > .1f && release < 1f)
            {
                Vector3 axis = (wrist.position - forearm.position).normalized;
                Vector3 current = Vector3.ProjectOnPlane(forearm.TransformDirection(forearmPalmNormal), axis);
                Vector3 wanted = Vector3.ProjectOnPlane(rotation * palmInWrist * Vector3.up, axis);
                float roll = Mathf.Clamp(Vector3.SignedAngle(current, wanted, axis), -72f, 72f) * (1f - release);
                forearm.rotation = Quaternion.AngleAxis(roll, axis) * forearm.rotation;
            }
            wrist.rotation = Quaternion.Slerp(LimitWrist(rotation), rotation, wristContact);
            armPose = ActorPose();
            armBend = transform.InverseTransformDirection((forearm.position - upper.position).normalized);
            hasArmPose = true;
        }

        private Vector3 HeadClearance(Vector3 center, Quaternion orientation, Vector3 outward)
        {
            if (headProfile == null || (center - head.position).sqrMagnitude > .075f) return Vector3.zero;
            Vector3 screen = orientation * Vector3.forward;
            if (Vector3.Dot(screen, outward) > -.35f) return Vector3.zero;
            Quaternion inverse = Quaternion.Inverse(orientation);
            Matrix4x4 toPhone = Matrix4x4.TRS(inverse * -center, inverse, Vector3.one) * head.localToWorldMatrix;
            float depth = float.PositiveInfinity;
            foreach (var sample in headProfile)
            {
                Vector3 point = toPhone.MultiplyPoint3x4(sample);
                if (Mathf.Abs(point.x) <= .041f && Mathf.Abs(point.y) <= .078f) depth = Mathf.Min(depth, point.z);
            }
            return -screen * Mathf.Clamp(.0075f - depth, 0f, .090f);
        }

        private void Hold()
        {
            float t = Mathf.SmoothStep(0f, 1f, grip);
            phone.transform.localPosition = Vector3.Lerp(filmGrip.position, callGrip.position, t);
            phone.transform.localRotation = Quaternion.Slerp(filmGrip.rotation, callGrip.rotation, t);
        }

        private void ReachEar(float weight)
        {
            Quaternion axes = head.rotation * headAxes;
            Vector3 outward = axes * Vector3.right;
            Vector3 forward = axes * Vector3.forward;
            Vector3 upright = axes * Vector3.up + .40f * forward;
            Quaternion orientation = Quaternion.LookRotation(-outward - .24f * forward, upright);
            Vector3 offset = wrist.InverseTransformDirection(wrist.TransformVector(callGrip.position));
            Quaternion wristAtEar = orientation * Quaternion.Inverse(callGrip.rotation);
            Vector3 contact = head.TransformPoint(earInHead) + outward * Mathf.Lerp(.046f, .008f, weight);
            Vector3 target = Vector3.Lerp(wrist.position, contact - orientation * Speaker - wristAtEar * offset, weight);
            Quaternion wristRotation = Quaternion.Slerp(wrist.rotation, wristAtEar, weight);
            Vector3 reach = (target - upper.position).normalized;
            Vector3 relaxed = transform.right * .70f + transform.forward * .40f - transform.up;
            Vector3 originalElbow = (forearm.position - upper.position).normalized;
            Vector3 natural = Vector3.ProjectOnPlane(Vector3.Lerp(originalElbow, relaxed, weight), reach);
            Vector3 straight = Vector3.ProjectOnPlane(-(wristRotation * fingerAxis), reach);
            Vector3 bend = straight.sqrMagnitude > .001f
                ? Vector3.RotateTowards(natural.normalized, straight.normalized, 55f * Mathf.Deg2Rad * weight, 0f) : natural;
            TwoBoneIk.Solve(upper, forearm, wrist, target, bend, 1f);
            wrist.rotation = wristRotation;
        }

        private Quaternion LimitWrist(Quaternion rotation)
        {
            Vector3 arm = (wrist.position - forearm.position).normalized;
            Vector3 digits = rotation * fingerAxis;
            if (Vector3.Angle(arm, digits) <= WristLimit) return rotation;
            Vector3 allowed = Vector3.RotateTowards(arm, digits, WristLimit * Mathf.Deg2Rad, 0f);
            return Quaternion.FromToRotation(digits, allowed) * rotation;
        }

        private void PutAway()
        {
            dropUntil = 0f;
            handset.collisionDetectionMode = CollisionDetectionMode.Discrete;
            handset.detectCollisions = false;
            handset.isKinematic = true;
            phone.transform.SetParent(wrist, true);
            phone.layer = gameObject.layer;
            phone.SetActive(false);
        }
    }
}
