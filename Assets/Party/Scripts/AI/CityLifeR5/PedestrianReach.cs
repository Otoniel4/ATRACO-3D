using System;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Resuelve el alcance sin estirar los huesos; las puertas usan una palma anatómica independiente del agarre de compras.
    // En el mostrador el cuerpo se inclina como una persona: bisagra de cadera repartida entre cadera, abdomen y torso
    // (ningún hueso hace todo el giro), el cuello levanta la mirada y el brazo libre acompaña sin meterse en el mueble.
    [DefaultExecutionOrder(100)]
    public sealed class PedestrianReach : MonoBehaviour
    {
        [SerializeField] private Transform upper, lower, grip, spine;
        private Transform target;
        private float until, weight;
        private bool surface;
        private float surfaceBlendIn = .14f;
        private float surfaceWeight = 1f;
        private bool holding;
        // Cuánto queda el hombro derecho hacia el costado del cuerpo en reposo, en metros.
        private float shoulderSide;
        // Altura y adelanto del hombro sobre los pies, y largo del brazo del hombro a la muñeca.
        private float shoulderHeight, shoulderAhead, armLength;

        // Punto junto a la cadera derecha (el bolsillo) al que la palma llega con el brazo casi estirado y el cuerpo
        // derecho. Sale del largo real del brazo: un punto fijo a 95 cm del piso quedaba 10 cm más lejos de lo que el
        // brazo alcanza y la persona se doblaba hasta el tope para sacar o guardar el dinero.
        public Vector3 PocketPoint => PocketWithPalm(false);
        internal Vector3 CashPocketPoint => PocketWithPalm(true);
        internal float GarmentNaturalSide => shoulderSide + .025f;
        internal Vector3 GarmentPalm(float side, float lift)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            return transform.position + right * side + Vector3.up * (shoulderHeight - armLength * Mathf.Lerp(.69f, .37f, lift))
                + forward * (shoulderAhead + armLength * Mathf.Lerp(.42f, .55f, lift));
        }

        private Vector3 PocketWithPalm(bool graspFromAbove)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 wrist = transform.position + Vector3.Cross(Vector3.up, ahead) * (shoulderSide + .03f)
                + Vector3.up * (shoulderHeight - armLength * PocketDrop) + ahead * (shoulderAhead + armLength * PocketAhead);
            if (surfaceHand == null) return wrist;
            Quaternion rotation = graspFromAbove ? surfaceHand.GraspRotation(ahead) : surfaceHand.HoldingRotation(ahead);
            return surfaceHand.PalmAt(wrist, rotation);
        }
        private float commerceLean;
        // Tope de la inclinación total (los mostradores piden hasta 46° con la persona en su puesto; más que eso ya no
        // es una postura humana), cuánto la compensa el cuello y cuánto la acompaña el brazo libre. Medidos con
        // Art/BlenderScripts/CounterPosture46~/preview.py. MaxSide y MinAhead limitan el desvío lateral a unos 40°.
        private const float MaxLean = 54f, MaxSide = .64f, MinAhead = .77f, NeckShare = .45f, FreeArmFollow = .7f;
        // Rapidez con que la mano gira hacia el agarre pedido (por segundo; 12 ≈ llega en un cuarto de segundo).
        private const float HandTurnRate = 12f;
        // Agacharse hacia estantes bajos: desde LowFrom metros de altura el tope sube de MaxLean hasta LowLean en LowTo.
        private const float LowLean = 95f, LowFrom = 1.1f, LowTo = .75f;
        // Tope al entregar o recibir el billete: casi derecho. Con 6° al cajero le faltaban 8 cm para llegar a la esquina.
        private const float PaymentLean = 22f, HoseLean = 16f;
        // Bolsillo: cuánto baja y cuánto se adelanta la muñeca, en largos de brazo. Queda a 0,8 del alcance: con 0,93 la
        // revisión en Play mostró que el vaivén del cuerpo dejaba la palma 1 cm fuera de tolerancia y el pago se cancelaba.
        private const float PocketDrop = .76f, PocketAhead = .25f;
        // Huesos que reparten la inclinación, de abajo hacia arriba, con la parte que gira cada uno (suman 1).
        private Transform[] leanChain = Array.Empty<Transform>();
        private float[] leanShare = Array.Empty<float>();
        private Transform neck;
        // Todo hueso del tronco que se toca en un cuadro, con su pose original para devolverla.
        private Transform[] bent = Array.Empty<Transform>();
        private Quaternion[] bentPose = Array.Empty<Quaternion>();
        private bool graspFromAbove;
        private Vector3 objectFingers, objectNormal;
        private float objectPoseUntil, objectCurl = 1f;
        private float[] objectFingerAngles;
        private string objectPackage;
        private Vector3 packageBase;
        private Quaternion packageOrientation;
        private Vector3? packageOffsetFromPalm;
        private Transform packageGrip;
        private Bounds[] productParts;
        private Transform trackedPackage;
        private Transform clearedPaper;
        private Vector3 trackedSupport;
        private Quaternion trackedFrame;
        internal void SetPackageFrame(Vector3 support, Quaternion orientation, Vector3? offsetFromPalm = null,
            Transform supportingGrip = null, Bounds[] productParts = null)
        {
            packageBase = support;
            packageOrientation = orientation;
            packageOffsetFromPalm = offsetFromPalm;
            packageGrip = supportingGrip;
            this.productParts = productParts;
            trackedPackage = null;
        }

        internal void TrackPackageFrame(Transform model, Vector3 localSupport, Quaternion localFrame, Bounds[] parts)
        {
            trackedPackage = model;
            trackedSupport = localSupport;
            trackedFrame = localFrame;
            productParts = parts;
        }

        internal bool FingersClearOf(Transform paper) => clearedPaper == paper;

        internal bool ClearsKitchenTool(Vector3 position, Quaternion orientation, Bounds[] parts, string package = null)
            => purchaseFingers != null && purchaseFingers.ClearsTool(position, orientation, parts, package);

        private void PoseFingers(float strength, Vector3 palm)
        {
            bool posed = Time.time < objectPoseUntil;
            if (posed && authoredGrip != null)
            {
                purchaseFingers?.ApplyAuthored(strength, authoredGrip, gripClosure);
                clearedPaper = null;
                return;
            }
            Vector3 support = packageOffsetFromPalm.HasValue ? palm + packageOffsetFromPalm.Value : packageBase;
            Quaternion frame = packageOrientation;
            if (trackedPackage != null)
            {
                support = trackedPackage.position + trackedPackage.rotation * trackedSupport;
                frame = trackedPackage.rotation * trackedFrame;
            }
            var calibration = posed ? GripCalibration : null;
            purchaseFingers?.Apply(strength, posed ? objectCurl : UprightHose ? .68f : 1f, posed ? objectFingerAngles : null,
                posed ? objectPackage : null, support, frame, posed ? productParts : null,
                calibration?.ScaleFor(objectPackage) ?? 1f, calibration?.CupFingerPadding ?? .011f,
                calibration?.CupThumbSpread ?? 0f, posed && surfaceGrip, objectThumbSpread);
            clearedPaper = posed && trackedPackage != null && objectPackage == "Billete_Alarma"
                && purchaseFingers != null && purchaseFingers.ClearsPaper(support, frame, productParts[0]) ? trackedPackage : null;
        }
        // Giro de la mano que se aplica: sigue al pedido de a poco, nunca de golpe.
        private Quaternion handRotation = Quaternion.identity;
        private bool handTracking;
        private float uprightPaymentUntil = float.NegativeInfinity;
        private float uprightHoseUntil = float.NegativeInfinity;
        private float kitchenReachUntil = float.NegativeInfinity;
        internal void UseUprightPayment() => uprightPaymentUntil = Time.time + .08f;
        internal void UseKitchenReach() => kitchenReachUntil = Time.time + .08f;
        private bool UprightPayment => holding && Time.time < uprightPaymentUntil;
        private bool UprightHose => holding && Time.time < uprightHoseUntil;
        private bool alignClothingElbow;
        private HandPose authoredGrip;
        private bool verifyGrip;
        private bool surfaceGrip;
        private float objectThumbSpread;
        private float gripClosure;
        private Transform shelfProduct;
        private int shelfReachFrame = -1;
        private Collider[] shelfHits;
        private System.Func<Vector3, Vector3, float, bool> shelfOverlap;

        internal void ProtectShelfReach(Transform product)
        {
            shelfProduct = product;
            shelfReachFrame = Time.frameCount;
        }

        private bool HitsShelfSolid(Vector3 start, Vector3 end, float radius)
        {
            shelfHits ??= new Collider[24];
            int count = Physics.OverlapCapsuleNonAlloc(start, end, radius, shelfHits, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (count == shelfHits.Length) return true;
            for (int i = 0; i < count; i++)
            {
                var hit = shelfHits[i].transform;
                if (!hit.IsChildOf(transform) && !hit.IsChildOf(shelfProduct)) return true;
            }
            return false;
        }

        public void SetObjectPose(Vector3 fingers, Vector3 normal, float curl, float[] fingerAngles = null, string package = null,
            bool alignClothingElbow = false, HandPose gripProfile = null, float closure = 0f, bool verifyProductGrip = false,
            bool fitToSurface = false, float surfaceThumbSpread = 0f)
        {
            authoredGrip = gripProfile;
            verifyGrip = verifyProductGrip;
            surfaceGrip = fitToSurface;
            objectThumbSpread = surfaceThumbSpread;
            gripClosure = closure;
            objectFingerAngles = fingerAngles;
            // Quien entrega elige el sentido de los dedos según hacia dónde mira el cuerpo. Con el objeto casi de costado
            // ese sentido cambiaba de un cuadro al siguiente y la muñeca daba media vuelta ida y vuelta (el brazo se
            // doblaba y parpadeaba). Mientras se sigue sujetando, se conserva el sentido ya elegido.
            bool sameGrip = Time.time < objectPoseUntil + .25f;
            if (gripProfile == null && !verifyGrip && sameGrip && Vector3.Dot(fingers, objectFingers) < 0f
                && Mathf.Abs(Vector3.Dot(fingers.normalized, transform.forward)) < .5f) fingers = -fingers;
            objectFingers = fingers; objectNormal = normal; objectCurl = curl;
            objectPackage = package;
            this.alignClothingElbow = alignClothingElbow;
            objectPoseUntil = Time.time + .08f;
        }

        internal bool MatchesProductGrip(Vector3 fingers, Vector3 normal, Vector3 origin, Quaternion frame, Bounds[] parts,
            string package = null, bool requireSupport = false)
            => surfaceHand != null && parts != null && Quaternion.Angle(HandFrame, Quaternion.LookRotation(fingers, normal)) <= 32f
                && surfaceHand.ClearsProduct(origin, frame, parts, package)
                && purchaseFingers?.ClearsTool(origin, frame, parts, package) == true
                && (!requireSupport || purchaseFingers.CanSupportCloth(origin, frame, parts));
        private Transform freeArm;
        private Quaternion freeArmPose;
        [SerializeField] private Transform purchaseGrip;
        private CommerceFingerPose purchaseFingers;
        private ProductGripCalibration gripCalibration;
        private bool calibratedGripSearched;
        internal ProductGripCalibration GripCalibration
        {
            get
            {
                if (!calibratedGripSearched)
                {
                    var owner = GetComponentInParent<PedestrianActor>();
                    gripCalibration = owner != null ? owner.GetComponentInChildren<ProductGripCalibration>(true)
                        : GetComponentInParent<ProductGripCalibration>();
                    calibratedGripSearched = true;
                }
                return gripCalibration;
            }
        }
        private CommerceSupportHand supportHand;
        internal void RegisterSupportHand(CommerceSupportHand support) => supportHand = support;
        public Transform PurchaseGrip => purchaseGrip != null ? purchaseGrip : grip;
        internal bool DrivingHand => weight > .01f || RelaxedCarry;
        // Llevar relajado: mientras camina con algo en la mano y no hay nada que alcanzar, el brazo lo mueve el clip
        // (balanceo natural) y acá solo se cierran los dedos sobre el objeto. Antes la mano iba fija a un punto frente
        // al pecho y el brazo quedaba duro durante todo el camino.
        private float relaxedUntil;
        public void CarryRelaxed() => relaxedUntil = Time.time + .15f;
        public bool RelaxedCarry => Time.time <= relaxedUntil && !(target != null && Time.time <= until) && weight <= 0f;
        // Giro de la mano tal como la deja la animación (para que el objeto viaje con ella).
        public Quaternion HandFrame => surfaceHand != null ? surfaceHand.Frame : transform.rotation;
        private SurfaceHandPose surfaceHand;
        private Quaternion wristPose;
        private float palmError = float.PositiveInfinity;
        private Transform solvedTarget;
        private Vector3 solvedPalm, solvedGrip;
        private int solvedFrame;
        // Abdomen y brazos recuperan la pose original antes de que el Animator escriba el fotograma siguiente.
        private Quaternion upperPose, lowerPose;
        private bool adjusted;
        // Verdadero mientras la mano está guiada hacia un punto (para herramientas de revisión).
        public bool Reaching => target != null && weight > .5f;
        public bool HasContact => weight > .85f && palmError <= (surface ? .008f : .035f);
        internal bool TryGetIndexTip(out Vector3 tip)
        {
            if (purchaseFingers != null) return purchaseFingers.TryGetIndexTip(out tip);
            tip = default;
            return false;
        }
        public Vector3 ShoulderPosition => upper != null ? upper.position : transform.position;
        public Vector3 PalmPosition => (surface || holding) && surfaceHand != null ? surfaceHand.Position
            : grip != null ? grip.position : transform.position;

        // Update restaura el esqueleto antes de animar. Las interacciones leen la última pose resuelta.
        public bool TryGetSolvedHand(Transform point, out Vector3 palm, out Vector3 purchaseGripPosition)
        {
            palm = solvedPalm;
            purchaseGripPosition = solvedGrip;
            return point != null && solvedTarget == point && Time.frameCount - solvedFrame <= 1;
        }

        // La distancia lateral sale del rig real, no de un hombro supuesto a 22 cm del centro. Se usa la del cuerpo en
        // reposo: con la del cuadro actual (ya inclinado y con el brazo movido) el puesto cambiaba al acercarse y la
        // persona nunca terminaba de llegar; seguía dando pasos contra el mueble.
        public Vector3 AlignSurfaceStand(Vector3 contact, Vector3 stand, Vector3 forward)
        {
            if (upper == null) return stand;
            Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
            float correction = Vector3.Dot(contact - stand, side) - shoulderSide;
            return stand + side * correction;
        }

        public void Configure(Transform hand)
        {
            // Si se vuelve a configurar con el cuerpo ya inclinado, primero se devuelve la pose: las medidas son del cuerpo derecho.
            RestorePose();
            grip = hand;
            upper = Bone(HumanBodyBones.RightUpperArm);
            lower = Bone(HumanBodyBones.RightLowerArm);
            spine = Bone(HumanBodyBones.Spine);
            shoulderSide = Vector3.Dot(upper.position - transform.position, transform.right);
            shoulderHeight = upper.position.y - transform.position.y;
            shoulderAhead = Vector3.Dot(upper.position - transform.position, transform.forward);
            BuildLeanChain();
            freeArm = RigBones.Find(transform, HumanBodyBones.LeftUpperArm);
            var wrist = RigBones.Find(transform, HumanBodyBones.RightHand);
            surfaceHand = wrist != null ? new SurfaceHandPose(wrist, grip) : null;
            armLength = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, (wrist != null ? wrist : grip).position);
            if (surfaceHand != null)
            {
                if (purchaseGrip == null) purchaseGrip = new GameObject("Palma_Compra").transform;
                purchaseGrip.SetParent(wrist, false);
                purchaseGrip.position = surfaceHand.Position;
                purchaseFingers = new CommerceFingerPose(wrist);
            }
        }

        // La cadera entra solo si las piernas no cuelgan de ella: si no, se inclinarían con el tronco.
        private void BuildLeanChain()
        {
            var animator = spine.GetComponentInParent<Animator>();
            var bones = transform.GetComponentsInChildren<Transform>(true);
            Transform Joint(HumanBodyBones human, params string[] names) => animator && animator.isHuman
                ? animator.GetBoneTransform(human) : Named(bones, names);
            Transform hips = Joint(HumanBodyBones.Hips, "Hips");
            Transform leg = Joint(HumanBodyBones.LeftUpperLeg, "UpperLeg.L", "LeftUpperLeg");
            Transform middle = Joint(HumanBodyBones.Chest, "Torso", "Chest");
            bool hinge = hips != null && Under(spine, hips) && !(leg != null && Under(leg, hips));
            bool curve = middle != null && Under(middle, spine) && Under(upper, middle);
            if (hinge && curve) { leanChain = new[] { hips, spine, middle }; leanShare = new[] { .45f, .30f, .25f }; }
            else if (hinge) { leanChain = new[] { hips, spine }; leanShare = new[] { .6f, .4f }; }
            else if (curve) { leanChain = new[] { spine, middle }; leanShare = new[] { .55f, .45f }; }
            else { leanChain = new[] { spine }; leanShare = new[] { 1f }; }
            neck = Joint(HumanBodyBones.Neck, "Neck");
            if (neck != null && !Under(neck, leanChain[leanChain.Length - 1])) neck = null;
            bent = new Transform[leanChain.Length + (neck != null ? 1 : 0)];
            leanChain.CopyTo(bent, 0);
            if (neck != null) bent[bent.Length - 1] = neck;
            bentPose = new Quaternion[bent.Length];
        }

        private static Transform Named(Transform[] bones, params string[] names)
        {
            foreach (string wanted in names)
                foreach (var bone in bones)
                    if (bone.name == wanted) return bone;
            return null;
        }

        // Verdadero si el hueso cuelga del otro (sin contar al propio).
        private static bool Under(Transform bone, Transform ancestor)
        {
            for (var parent = bone.parent; parent != null; parent = parent.parent)
                if (parent == ancestor) return true;
            return false;
        }

        private Transform Bone(HumanBodyBones bone) => RigBones.Find(transform, bone)
            ?? throw new InvalidOperationException("Falta el hueso " + bone + " en " + name);

        private void Awake() { if (grip != null) Configure(grip); }

        public void Reach(Transform point, float seconds = .1f) => SetTarget(point, seconds, false);
        public void ReachSurface(Transform point, bool quickContact = false, float strength = 1f)
        {
            surfaceBlendIn = quickContact ? .065f : .14f;
            surfaceWeight = Mathf.Clamp01(strength);
            SetTarget(point, .18f, true);
        }
        public void ReachObject(Transform point, bool fromAbove = false)
        {
            SetTarget(point, .15f, false);
            holding = true;
            graspFromAbove = fromAbove;
        }

        public void ReachHose(Transform point)
        {
            ReachObject(point);
            uprightHoseUntil = Time.time + .08f;
        }
        public void Release(Transform point)
        {
            if (target == point) until = 0;
        }

        public bool CanReach(Vector3 point, float tolerance = .04f)
        {
            if (upper == null || lower == null || grip == null) return false;
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, grip.position);
            return Vector3.Distance(upper.position, point) <= length + tolerance;
        }

        // Una palma vertical requiere otra posición de muñeca que el marcador de llevar objetos.
        public bool CanReachSurface(Transform point, float tolerance = .005f)
        {
            if (point == null || upper == null || lower == null) return false;
            if (surfaceHand == null) return CanReach(point.position, tolerance);
            Quaternion rotation = surfaceHand.Rotation(point.forward);
            Vector3 wristTarget = surfaceHand.WristTarget(point.position, rotation);
            float length = Vector3.Distance(upper.position, lower.position)
                + Vector3.Distance(lower.position, surfaceHand.Wrist.position) - .001f;
            return Vector3.Distance(upper.position, wristTarget) <= length + tolerance;
        }

        private void SetTarget(Transform point, float seconds, bool doorSurface)
        {
            if (target != point) palmError = float.PositiveInfinity;
            target = point;
            surface = doorSurface;
            holding = false;
            until = Time.time + seconds;
        }

        private void Update() => RestorePose();

        private void OnDisable()
        {
            RestorePose();
            target = null;
            solvedTarget = null;
            weight = 0;
            palmError = float.PositiveInfinity;
        }

        internal void RestorePose()
        {
            supportHand?.RestorePose();
            purchaseFingers?.Restore();
            if (!adjusted) return;
            for (int i = 0; i < bent.Length; i++) bent[i].localRotation = bentPose[i];
            upper.localRotation = upperPose;
            lower.localRotation = lowerPose;
            if (freeArm != null) freeArm.localRotation = freeArmPose;
            if (surfaceHand != null) surfaceHand.Wrist.localRotation = wristPose;
            adjusted = false;
        }

        private void LateUpdate()
        {
            solvedTarget = null;
            if (grip == null || upper == null || lower == null || spine == null || Time.deltaTime <= 0) return;
            bool active = target != null && Time.time <= until;
            float blendTime = active ? (surface ? surfaceBlendIn : .14f) : .18f;
            float wantedWeight = active ? (surface ? surfaceWeight : 1f) : 0f;
            weight = Mathf.MoveTowards(weight, wantedWeight, Time.deltaTime / blendTime);
            if (target == null || weight <= 0)
            {
                palmError = float.PositiveInfinity;
                handTracking = false;
                if (RelaxedCarry) PoseFingers(1f, PurchaseGrip.position);
                return;
            }
            if (holding && surfaceHand != null)
            {
                // El agarre pedido cambia de golpe al pasar de un objeto a otro o al soltarlo; la mano gira hacia él
                // en unas décimas de segundo. La palma sigue en su punto porque muñeca y giro se calculan juntos.
                Quaternion wanted = WantedObjectRotation();
                handRotation = handTracking ? Quaternion.Slerp(handRotation, wanted, Mathf.Clamp(Time.deltaTime * HandTurnRate, 0f, 1f)) : wanted;
                handTracking = true;
            }
            else handTracking = false;
            for (int i = 0; i < bent.Length; i++) bentPose[i] = bent[i].localRotation;
            upperPose = upper.localRotation;
            lowerPose = lower.localRotation;
            if (freeArm != null) freeArmPose = freeArm.localRotation;
            Quaternion freeWorld = freeArm != null ? freeArm.rotation : Quaternion.identity;
            if (surfaceHand != null) wristPose = surfaceHand.Wrist.localRotation;
            adjusted = true;

            Vector3 direction = target.position - upper.position;
            direction.y = 0;
            bool kitchenReach = holding && Time.time < kitchenReachUntil;
            bool shelfReach = shelfReachFrame == Time.frameCount && shelfProduct != null;
            if (!kitchenReach && !shelfReach && direction.sqrMagnitude > .001f)
            {
                if (holding && surfaceHand != null) LeanToReach(direction.normalized, freeWorld);
                // Puertas y gestos cortos: una inclinación leve del abdomen, como antes.
                else spine.rotation = Quaternion.AngleAxis((surface ? 10f : 12f) * weight, Vector3.Cross(Vector3.up, direction.normalized)) * spine.rotation;
            }
            if ((surface || holding) && surfaceHand != null)
            {
                Quaternion before = surfaceHand.Wrist.rotation;
                Quaternion rotation = surface ? surfaceHand.Rotation(target.forward) : ObjectRotation();
                SolveArm(surfaceHand.WristTarget(target.position, rotation), surfaceHand.Wrist);
                bool checkedGrip = holding && Time.time < objectPoseUntil && verifyGrip;
                if (checkedGrip || kitchenReach || UprightPayment || UprightHose || (holding && Time.time < objectPoseUntil && (objectPackage == "LataCola" || objectPackage == "Aceite" || objectPackage == "Cereal")))
                {
                    Vector3 forearm = (surfaceHand.Wrist.position - lower.position).normalized;
                    float maxBend = UprightPayment ? 28f : kitchenReach ? 38f : checkedGrip ? 56f : 35f;
                    rotation = surfaceHand.LimitBend(rotation, forearm, maxBend);
                    SolveArm(surfaceHand.WristTarget(target.position, rotation), surfaceHand.Wrist);
                    rotation = surfaceHand.LimitBend(rotation, (surfaceHand.Wrist.position - lower.position).normalized,
                        maxBend);
                    SolveArm(surfaceHand.WristTarget(target.position, rotation), surfaceHand.Wrist);
                }
                surfaceHand.Wrist.rotation = Quaternion.Slerp(before, rotation, weight);
                if (holding) PoseFingers(weight, packageGrip != null ? packageGrip.position : surfaceHand.Position);
            }
            else SolveArm(target.position, grip);
            if (shelfReach && surfaceHand != null && (HitsShelfSolid(lower.position, surfaceHand.Wrist.position, .035f)
                || HitsShelfSolid(surfaceHand.Wrist.position, surfaceHand.Position, .025f)
                || purchaseFingers?.HitsSolid(shelfOverlap ??= HitsShelfSolid) == true))
            {
                RestorePose();
                palmError = float.PositiveInfinity;
                return;
            }
            palmError = Vector3.Distance(PalmPosition, target.position);
            if (active && weight > .85f)
            {
                solvedTarget = target;
                solvedPalm = PalmPosition;
                solvedGrip = PurchaseGrip.position;
                solvedFrame = Time.frameCount;
            }
        }

        // Cuánto le falta al brazo para llegar al punto pedido aun con la inclinación permitida, en metros (0 si llega).
        // Es un dato de diagnóstico: los avisos de contacto bloqueado lo muestran para distinguir «no alcanza» de
        // «alcanza pero la mano quedó mal orientada».
        public float Shortfall { get; private set; }
        // Inclinación aplicada y la máxima que se permitió para el punto actual, en grados (diagnóstico).
        public float LeanNow => commerceLean;
        public float LeanAllowed { get; private set; }

        // Tope de inclinación según la altura del punto sobre los pies. En el mostrador vale MaxLean; para algo más
        // bajo (un estante cerca del piso) una persona se agacha más, hasta LowLean.
        private static float LeanLimit(float height)
            => Mathf.Lerp(MaxLean, LowLean, Mathf.Clamp((LowFrom - height) / (LowFrom - LowTo), 0f, 1f));

        // Inclina solo lo necesario para que el brazo llegue; nunca alarga los huesos ni mueve los pies a través del mueble.
        private void LeanToReach(Vector3 direction, Quaternion freeWorld)
        {
            // Se inclina hacia adelante; hacia un costado solo un poco, para no doblarse de lado.
            Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, ahead);
            Vector3 toward = (ahead * Mathf.Max(Vector3.Dot(direction, ahead), MinAhead)
                + right * Mathf.Clamp(Vector3.Dot(direction, right), -MaxSide, MaxSide)).normalized;
            Vector3 axis = Vector3.Cross(Vector3.up, toward).normalized;
            Vector3 wrist = surfaceHand.WristTarget(target.position, ObjectRotation());
            float length = Vector3.Distance(upper.position, lower.position)
                + Vector3.Distance(lower.position, surfaceHand.Wrist.position) - .006f;
            // La búsqueda de abajo solo inclina si acerca el hombro al punto: el bolsillo, que está al alcance del brazo,
            // queda en 0°. (Una regla anterior prohibía inclinarse hacia puntos poco adelantados y dejaba sin alcanzar
            // productos que están abajo del hombro, como los de la máquina de retiro.)
            float limit = UprightHose ? HoseLean : UprightPayment ? PaymentLean : LeanLimit(wrist.y - transform.position.y);
            float desired = limit, nearest = float.PositiveInfinity;
            for (float candidate = 0f; candidate <= limit; candidate += 2f)
            {
                float distance = Vector3.Distance(ShoulderAt(candidate, axis), wrist);
                if (distance < nearest) { nearest = distance; desired = candidate; }
                if (distance <= length) break;
            }
            Shortfall = Mathf.Max(0f, nearest - length);
            LeanAllowed = limit;
            commerceLean = Mathf.MoveTowards(commerceLean, desired, Time.deltaTime * 75f);
            float lean = commerceLean * weight;
            // De la cadera hacia arriba: cada giro arrastra a los huesos que siguen.
            for (int i = 0; i < leanChain.Length; i++)
                leanChain[i].rotation = Quaternion.AngleAxis(lean * leanShare[i], axis) * leanChain[i].rotation;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-lean * NeckShare, axis) * neck.rotation;
            if (freeArm != null) freeArm.rotation = Quaternion.Slerp(freeWorld, freeArm.rotation, FreeArmFollow);
        }

        // Dónde queda el hombro si la cadena reparte ese ángulo alrededor del eje.
        private Vector3 ShoulderAt(float angle, Vector3 axis)
        {
            int last = leanChain.Length - 1;
            Vector3 offset = upper.position - leanChain[last].position;
            for (int i = last; i >= 0; i--)
            {
                offset = Quaternion.AngleAxis(angle * leanShare[i], axis) * offset;
                if (i > 0) offset += leanChain[i].position - leanChain[i - 1].position;
            }
            return leanChain[0].position + offset;
        }

        private Quaternion ObjectRotation() => handRotation;

        private Quaternion WantedObjectRotation()
        {
            if (UprightHose)
            {
                float drop = Mathf.Clamp((upper.position.y - target.position.y) / .50f, .25f, 1f);
                return surfaceHand.ObjectRotation(transform.forward * .60f - Vector3.up * drop, -transform.right);
            }
            if (Time.time < objectPoseUntil) return surfaceHand.ObjectRotation(objectFingers, objectNormal);
            return graspFromAbove ? surfaceHand.GraspRotation(transform.forward) : surfaceHand.HoldingRotation(transform.forward);
        }

        private void SolveArm(Vector3 point, Transform endpoint)
            => SolveArm(upper, lower, endpoint, point, weight);

        internal void AlignVisualWrist(Transform arm, Transform forearm, Transform wrist, Vector3 point)
            => SolveArm(arm, forearm, wrist, point, 1f);

        private void SolveArm(Transform upper, Transform lower, Transform endpoint, Vector3 point, float weight)
        {
            Vector3 shoulder = upper.position;
            Vector3 upperBone = lower.position - shoulder;
            float a = upperBone.magnitude;
            float b = Vector3.Distance(lower.position, endpoint.position);
            Vector3 reach = point - shoulder;
            if (a < .001f || b < .001f || reach.sqrMagnitude < .000001f) return;
            Vector3 direction = reach.normalized;
            float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            // Al sostener un objeto el codo apunta abajo, algo afuera y atrás, como en una persona. Seguir la pose del
            // clip lo dejaba a veces levantado o hacia adentro (brazo quebrado). Las puertas conservan su pose.
            Vector3 natural = Vector3.down + transform.right * .45f - transform.forward * .25f;
            Vector3 bend = Vector3.ProjectOnPlane(holding ? natural : upperBone, direction);
            if (bend.sqrMagnitude < .0001f) bend = Vector3.ProjectOnPlane(Vector3.down + transform.right * .45f, direction);
            Vector3 pivot = shoulder + direction * along;
            float radius = Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            Vector3 elbow = pivot + bend.normalized * radius;
            if (holding && alignClothingElbow && Time.time < objectPoseUntil)
            {
                // Acomoda el codo para conservar el contacto calibrado de la palma.
                Vector3 aligned = Vector3.ProjectOnPlane(-objectFingers, direction);
                float agreement = Vector3.Dot((point - elbow).normalized, objectFingers.normalized);
                float correction = (verifyGrip ? .24f : .52f) * Mathf.Clamp((.743f - agreement) / .243f, 0f, 1f);
                if (aligned.sqrMagnitude > .001f && correction > 0f)
                    elbow = pivot + (bend.normalized * (1f - correction) + aligned.normalized * correction).normalized * radius;
            }

            Quaternion upperGoal = Quaternion.FromToRotation(upperBone, elbow - shoulder) * upper.rotation;
            upper.rotation = Quaternion.Slerp(upper.rotation, upperGoal, weight);
            Vector3 toPalm = endpoint.position - lower.position;
            Vector3 toPoint = point - lower.position;
            if (toPalm.sqrMagnitude < .000001f || toPoint.sqrMagnitude < .000001f) return;
            Quaternion lowerGoal = Quaternion.FromToRotation(toPalm, toPoint) * lower.rotation;
            lower.rotation = Quaternion.Slerp(lower.rotation, lowerGoal, weight);
        }
    }
}
