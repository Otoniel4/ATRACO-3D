using UnityEngine;

namespace Alarma.Player.Items
{
    // Sostiene el objeto elegido de la barra rápida: lo ubica frente al pecho según su forma de sostener (HoldPoseLibrary)
    // y lleva las manos a sus puntos de agarre con IK (Grip_R siempre; Grip_L si se toma con dos manos).
    // El agarre acompaña la locomoción y ajusta la pose según el objeto y su acción.
    // Corre después del Animator y antes del gesto de empujar puertas (orden 100), que puede tomar la mano derecha un momento.
    [DefaultExecutionOrder(90)]
    public sealed class HeldItemView : MonoBehaviour
    {
        private const float EquipSeconds = .28f, RaiseSeconds = .12f, WalkSpeed = 1.3f, RunSpeed = 3f, StepRate = 2.1f;
        private const float CarryClearance = .045f;
        private const float PistolCarryWidth = .085f, MaxPistolClearance = .030f;
        private static readonly Vector3 Holster = new Vector3(.22f, -.55f, .04f); // al costado de la cadera
        private static readonly Vector3 PouchPoint = new Vector3(-.15f, -.46f, .1f);  // portacargadores en el cinturón, adelante a la izquierda
        [SerializeField] private PlayerInventory owner;
        [SerializeField, Tooltip("Componente que implementa ICharacterRig.")] private MonoBehaviour rigSource;
        [SerializeField] private HoldPoseLibrary poses;
        private ICharacterRig rig;
        private Inventory inventory;
        private GameObject held;
        private Transform gripRight, gripLeft;
        private PistolGrip pistolGrip;
        private ItemDefinition shown;
        private ItemDefinition requested;
        private HandGripPose rightHand, leftHand;
        private Transform boundPalm;
        private Quaternion modelBasis;
        private float equip, run, speed, phase;
        private Vector3 lastPosition;
        private float aimWeight, aimPitch;
        private ActionPose action;
        private bool usingItem;
        private float raisedWeight, aimPresentation;
        private HeldPropMotion propMotion;
        private bool modelHidden;
        private Quaternion spinePose;
        private Transform posedSpine;

        // Lo que se tiene en la mano, para quien lo usa (ItemUser).
        public GameObject HeldModel => held;
        public ItemDefinition HeldItem => held != null ? shown : null;
        public bool Ready => held != null && shown != null && requested == shown && equip >= 1f && rig != null && !rig.HandsBusy;
        public Vector3 ItemForward { get; private set; } = Vector3.forward;

        // Apuntar (0–1) eleva el arma a la altura de los ojos e inclina según la cámara (grados, positivo = abajo).
        public void SetAim(float weight, float pitch) { aimWeight = Mathf.Clamp01(weight); aimPitch = Mathf.Clamp(pitch, -60f, 60f); }
        // Movimiento de la acción en curso (retroceso, palanca, lanzamiento), sumado a la pose.
        public void SetAction(ActionPose pose, bool active = false) { action = pose; usingItem = active; }
        public void HideModel(bool hidden) => modelHidden = hidden;
        private bool LeftAway => action.Pouch > .01f || action.LeftOnItemWeight > .01f;

        public void Configure(PlayerInventory playerInventory, ICharacterRig character, HoldPoseLibrary holdPoses)
        {
            owner = playerInventory; rigSource = character as MonoBehaviour; poses = holdPoses;
        }

        // En Start: el inventario ya se creó en Awake y el cuerpo del personaje ya existe.
        private void Start()
        {
            rig = rigSource as ICharacterRig;
            if (owner == null || rig == null || poses == null)
            {
                Debug.LogWarning("El objeto en la mano no tiene inventario, cuerpo o poses: la escena es de una versión anterior. Usa Alarma > Crear y probar juego.", this);
                enabled = false;
                return;
            }
            inventory = owner.Inventory;
            inventory.Changed += Refresh;
            inventory.SelectionChanged += OnSelected;
            rig.RigChanged += BindHands;
            BindHands();
            lastPosition = transform.position;
            Refresh();
        }

        private void OnDestroy()
        {
            rightHand?.Dispose(); leftHand?.Dispose();
            if (rig != null) rig.RigChanged -= BindHands;
            if (inventory == null) return;
            inventory.Changed -= Refresh;
            inventory.SelectionChanged -= OnSelected;
        }

        private void OnSelected(int _) => Refresh();

        private void Refresh()
        {
            requested = inventory.ActiveStack.Item; // guardado = manos libres
        }

        private void ReplaceItem()
        {
            var item = requested;
            if (held != null) Destroy(held);
            held = null; gripRight = gripLeft = null; pistolGrip = null; shown = item; equip = raisedWeight = aimPresentation = 0f;
            propMotion = default;
            if (item == null || item.HandModel == null) return;
            held = Instantiate(item.HandModel, transform);
            // El FBX trae su conversión Blender→Unity en la raíz (−90° X). No sustituirla por la pose.
            modelBasis = held.transform.localRotation;
            held.name = "En la mano: " + item.DisplayName;
            gripRight = Point(held, "Grip_R");
            gripLeft = Point(held, "Grip_L");
            if (item.Id == "pistola" && gripRight != null)
                pistolGrip = new PistolGrip(held.transform) { UseRocketboxHands = rightHand?.UsesRocketboxRig == true };
            SetLayer(held.transform, gameObject.layer);
        }

        private void BindHands()
        {
            rightHand?.Dispose(); leftHand?.Dispose();
            boundPalm = rig.RightPalm;
            rightHand = boundPalm != null ? new HandGripPose(boundPalm, true) : null;
            leftHand = rig.LeftPalm != null ? new HandGripPose(rig.LeftPalm, false) : null;
            if (pistolGrip != null) pistolGrip.UseRocketboxHands = rightHand?.UsesRocketboxRig == true;
            equip = raisedWeight = aimPresentation = 0f;
            propMotion = default;
        }

        private void Update() => RestoreHands();
        private void RestoreHands()
        {
            rightHand?.Restore(); leftHand?.Restore();
            if (posedSpine != null) { posedSpine.localRotation = spinePose; posedSpine = null; }
        }
        private void OnDisable() { RestoreHands(); if (held != null) held.SetActive(false); }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 moved = transform.position - lastPosition;
            moved.y = 0f;
            lastPosition = transform.position;
            speed = Mathf.Lerp(speed, moved.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
            if (rig == null || rig.Chest == null || rig.RightPalm == null) return;
            if (boundPalm != rig.RightPalm) BindHands();
            bool stow = rig.HandsBusy || requested != shown;
            equip = Mathf.MoveTowards(equip, stow ? 0f : 1f, dt / EquipSeconds);
            if (equip <= 0f && requested != shown) ReplaceItem();
            if (held == null) return;
            held.SetActive((!rig.HandsBusy || equip > 0f) && !modelHidden);
            if (!held.activeSelf) return;
            run = Mathf.MoveTowards(run, speed > RunSpeed ? 1f : 0f, dt * 4f);
            phase += speed * dt * StepRate;
            var pose = poses.Find(shown.HoldStyle);
            float drawn = Mathf.SmoothStep(0f, 1f, equip), walking = Mathf.Clamp01(speed / WalkSpeed);
            bool pistol = pistolGrip != null;
            if (pistol)
            {
                aimPresentation = PistolGrip.AdvanceRaise(aimPresentation, aimWeight, dt);
                propMotion.Advance(stow ? 0f : aimWeight, dt);
            }
            float visualAim = pistol ? propMotion.Turn : aimWeight;
            // Balanceo de los pasos: un poco de lado y arriba-abajo, más fuerte al correr.
            Vector3 sway = new Vector3(Mathf.Sin(phase) * .6f, -Mathf.Abs(Mathf.Cos(phase)), 0f) * pose.sway * walking * (1f + run) * (1f - .7f * visualAim);
            Vector3 offset = Vector3.Lerp(pose.offset, pose.runOffset, run) + shown.HoldOffset + sway;
            Quaternion holdTurn = Quaternion.Slerp(Quaternion.Euler(pose.euler), Quaternion.Euler(pose.runEuler), run) * Quaternion.Euler(shown.HoldEuler);
            // Apuntando: el arma sube a la línea de los ojos y gira con la inclinación de la cámara, alrededor del pecho.
            Quaternion tilt = Quaternion.Euler(aimPitch * visualAim, 0f, 0f);
            Quaternion aimTurn = Quaternion.Euler(aimPitch, 0f, 0f) * Quaternion.Euler(pose.aimEuler) * Quaternion.Euler(shown.HoldEuler);
            offset = Vector3.Lerp(offset, Quaternion.Euler(aimPitch, 0f, 0f) * pose.aimOffset + shown.HoldOffset, visualAim);
            // La acción en curso se suma: desplazamiento en ejes del cuerpo (inclinado si se apunta) y giro en ejes del objeto.
            offset += tilt * action.Offset;
            Quaternion actionTurn = Quaternion.Euler(action.Euler);
            Quaternion turn = Quaternion.Slerp(holdTurn, aimTurn, visualAim) * actionTurn;
            Quaternion body = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            // Torso: lo inclina la acción (palanca, lanzamiento, colocar la termita) y, al apuntar, sigue a la cámara.
            Vector3 aimLean = new Vector3(aimPitch * .35f * visualAim, 0f, 0f) * drawn;
            Vector3 lean = action.Lean * drawn + aimLean;
            // Con clip, el Animator ya inclinó el torso, agachó el cuerpo y movió la cabeza: aquí solo se suma la mira.
            Vector3 spineLean = action.BodyFromClip ? aimLean : lean;
            bool humanoidShoulders = rightHand.IsHumanoid && rig.RightUpperArm != null && rig.LeftUpperArm != null;
            if (humanoidShoulders && !action.BodyFromClip)
            {
                spineLean.y -= (pistol ? 4f * propMotion.Torso : 7f * visualAim) * drawn;
                if (pistol) spineLean.z += 2.5f * propMotion.Arc * drawn;
            }
            if (rig.Spine != null && spineLean.sqrMagnitude > .0001f)
            {
                spinePose = rig.Spine.localRotation; posedSpine = rig.Spine;
                rig.Spine.rotation = Quaternion.AngleAxis(spineLean.y, Vector3.up) * Quaternion.AngleAxis(spineLean.x, body * Vector3.right)
                                     * Quaternion.AngleAxis(-spineLean.z, body * Vector3.forward) * rig.Spine.rotation;
            }
            // Las manos acompañan el giro del torso y la mitad de su inclinación.
            body = Quaternion.AngleAxis(lean.y, Vector3.up) * body;
            // El desplazamiento de apuntado ya lleva la inclinación de cámara.
            Quaternion frame = body * Quaternion.Euler((lean.x - aimLean.x) * .5f, 0f, 0f);
            Vector3 anchor = rig.Chest.position;
            float relaxed = humanoidShoulders && !action.BodyFromClip ? drawn * (1f - visualAim) : 0f;
            if (humanoidShoulders)
            {
                Vector3 shoulders = (rig.LeftUpperArm.position + rig.RightUpperArm.position) * .5f;
                anchor.y += (shoulders.y - anchor.y) * (.52f * relaxed);
                // En el CC5, Chest queda por debajo de los hombros. El punto visual acompaña el cuerpo al girar.
                Vector3 shoulderAnchor = Vector3.Lerp(shoulders, rig.RightUpperArm.position, .48f);
                anchor = Vector3.Lerp(anchor, shoulderAnchor, drawn * visualAim);
            }
            Vector3 target = anchor + frame * Vector3.Lerp(Holster, offset, drawn);

            bool firearmPose = shown.HoldStyle == HoldStyle.Pistol || shown.HoldStyle == HoldStyle.Long;
            bool compactCarry = rightHand.IsHumanoid && shown.HoldStyle == HoldStyle.Pistol
                && shown.Category == ItemCategory.Weapon;
            // En reposo y al desplazarse, el objeto corto acompaña la mano animada y la izquierda queda libre.
            raisedWeight = pistol ? PistolGrip.AdvanceRaise(raisedWeight, usingItem ? 1f : 0f, dt)
                : Mathf.MoveTowards(raisedWeight, usingItem ? 1f : aimWeight, dt / RaiseSeconds);
            float raised = Mathf.SmoothStep(0f, 1f, raisedWeight);
            float heldPose = compactCarry ? (pistol ? Mathf.Max(propMotion.Lift, raised) : raised) : 1f;
            float actionSupport = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, .92f, raisedWeight));
            float supportPose = pistol ? Mathf.Max(propMotion.Join, actionSupport) : heldPose;
            float leftWeight = Mathf.Max(TwoHanded(shown.HoldStyle) ? supportPose : 0f, action.LeftHand) * drawn;
            var rightContact = pistolGrip?.RightContact(heldPose) ?? default;
            Vector3 fingersR = pistolGrip != null ? rightContact.Fingers : firearmPose ? Vector3.forward : pose.rightFingers.normalized;
            Vector3 fingersL = pistolGrip != null ? pistolGrip.LeftFingers : firearmPose ? Vector3.forward : pose.leftFingers.normalized;
            Vector3 normalR = pistolGrip != null ? rightContact.PalmNormal : GripNormal(fingersR, Vector3.left);
            Vector3 normalL = GripNormal(fingersL, Vector3.right);
            var item = held.transform;
            Quaternion stowedTurn = Quaternion.Euler(80f, 0f, 0f);
            Quaternion orientation = body * Quaternion.Slerp(stowedTurn, turn, drawn);
            Quaternion directionTurn = pistol
                ? Quaternion.Slerp(stowedTurn, Quaternion.Slerp(holdTurn, aimTurn, Mathf.SmoothStep(0f, 1f, aimPresentation)) * actionTurn, drawn)
                : Quaternion.Slerp(stowedTurn, turn, drawn);
            ItemForward = body * directionTurn * Vector3.forward;
            item.rotation = orientation * modelBasis;
            float fittedAim = 0f;
            if (pistol && gripLeft != null && leftHand != null)
            {
                // El objeto describe un arco corto. El contacto bilateral limita la extensión al final.
                target += body * new Vector3(.045f, .075f, -.045f) * (propMotion.Arc * drawn);
                Vector3 supportOffset = PistolSupport(orientation) - GripRight(item, orientation, rightContact.Offset);
                if (visualAim > 0f)
                {
                    Vector3 focus = (body * Quaternion.Euler(aimPitch, 0f, 0f)) * Vector3.forward;
                    if (pistolGrip.TryAimTarget(rig, rightHand, leftHand, orientation, rightContact, focus, supportOffset, out var fitted))
                    {
                        fittedAim = drawn * visualAim;
                        target = Vector3.Lerp(target, fitted + frame * (shown.HoldOffset + tilt * action.Offset), fittedAim);
                    }
                }
                // Los desplazamientos visuales también tienen que quedar al alcance de las dos muñecas
                // (salvo cuando la izquierda soltó el arma para recargar).
                if (leftWeight > .5f && !LeftAway && pistolGrip.TryFitFinalContacts(rig, rightHand, leftHand, orientation,
                        rightContact, supportOffset, target, out var sharedTarget))
                    target = Vector3.Lerp(target, sharedTarget, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.5f, 1f, leftWeight)));
            }
            item.position += target - GripRight(item, orientation, rightContact.Offset);
            Vector3 right = body * Vector3.right;
            float elbowOut = Mathf.Lerp(.45f, .19f, relaxed);
            elbowOut = Mathf.Lerp(elbowOut, PistolGrip.AimElbowOut, fittedAim);
            rightHand.Capture(rig.RightUpperArm, rig.RightLowerArm);
            float carry = drawn * (1f - heldPose);
            if (carry > 0f && rig.RightUpperArm != null)
            {
                Vector3 arm = rightHand.Palm.position - rig.RightUpperArm.position;
                // Si el balanceo ya separó la mano de la chaqueta, no abre más el hombro.
                float clearance = pistolGrip == null ? CarryClearance
                    : Mathf.Clamp(PistolCarryWidth - Vector3.Dot(arm, right), 0f, MaxPistolClearance);
                rig.RightUpperArm.rotation = Quaternion.FromToRotation(arm, arm + right * (clearance * carry))
                    * rig.RightUpperArm.rotation;
            }
            float rightWeight = drawn * heldPose;
            if (rightWeight > 0f)
                TwoBoneIk.SolveHand(rig.RightUpperArm, rig.RightLowerArm, rightHand.Palm, target,
                    rightHand.WristRotation(orientation, fingersR, normalR), right * elbowOut + Vector3.down, rightWeight);
            // El objeto sigue a la palma real: si el brazo no llega al punto, no queda flotando.
            Quaternion heldOrientation = rightHand.ItemRotation(fingersR, normalR);
            item.rotation = heldOrientation * modelBasis;
            item.position += rightHand.Palm.position - GripRight(item, heldOrientation, rightContact.Offset);
            if (pistolGrip != null)
            {
                float contactDetail = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.75f, .98f, leftWeight));
                float extremePitch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 35f, Mathf.Abs(aimPitch)));
                pistolGrip.UpdateFrame(contactDetail * (1f - extremePitch));
                rightHand.FitToPistol(drawn, pistolGrip, rightContact.IndexCurl, rightContact.FingerPadding, rightContact.IndexSplay);
            }
            else rightHand.Curl(drawn, firearmPose);
            // La mano de apoyo alcanza el objeto después de que sube la derecha.
            if (gripLeft != null && leftHand != null && leftWeight > .01f)
            {
                leftHand.Capture(rig.LeftUpperArm, rig.LeftLowerArm);
                Vector3 support = pistolGrip != null ? PistolSupport(heldOrientation) : gripLeft.position;
                if (pistol)
                    support += body * new Vector3(-.073f, -.09f, -.028f) * (1f - leftWeight);
                Quaternion leftWrist = leftHand.WristRotation(heldOrientation, fingersL, normalL);
                // Recarga: la mano va a un punto del arma (empuñadura, corredera) o baja a la cintura por el cargador.
                if (action.LeftOnItemWeight > 0f)
                    support = Vector3.Lerp(support, item.TransformPoint(action.LeftOnItem), action.LeftOnItemWeight);
                if (action.Pouch > 0f)
                {
                    support = Vector3.Lerp(support, rig.Chest.position + body * PouchPoint, action.Pouch);
                    leftWrist = Quaternion.Slerp(leftWrist, leftHand.WristRotation(body, Vector3.down, Vector3.right), action.Pouch);
                }
                TwoBoneIk.SolveHand(rig.LeftUpperArm, rig.LeftLowerArm, leftHand.Palm, support, leftWrist,
                    -right * elbowOut + Vector3.down, leftWeight);
                if (action.LeftHeld != null) action.LeftHeld.position = leftHand.Palm.position;
                if (pistol && action.LeftHeld != null) leftHand.Curl(leftWeight, false); // cierra la mano sobre el cargador
                else if (pistol)
                {
                    float actionFlex = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, Mathf.Max(actionSupport, action.LeftHand)));
                    float closure = Mathf.Max(propMotion.SupportFlex, actionFlex) * drawn;
                    leftHand.FitToPistol(closure, pistolGrip, padding: leftHand.UsesRocketboxRig ? .007f : .008f);
                }
                else leftHand.Curl(leftWeight, false);
            }
        }

        private Vector3 GripRight(Transform item, Quaternion orientation, Vector3 offset)
            => (gripRight != null ? gripRight.position : item.position) + orientation * offset;

        private Vector3 PistolSupport(Quaternion orientation) => gripLeft.position + orientation * pistolGrip.LeftOffset;

        private static bool TwoHanded(HoldStyle style)
            => style == HoldStyle.Pistol || style == HoldStyle.Long || style == HoldStyle.TwoHandTablet || style == HoldStyle.TwoHandCanister;

        private static Vector3 GripNormal(Vector3 fingers, Vector3 inward)
        {
            return Vector3.ProjectOnPlane(Mathf.Abs(Vector3.Dot(fingers, inward)) > .95f ? Vector3.down : inward, fingers).normalized;
        }

        private static Transform Point(GameObject model, string name)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.StartsWith(name + ".", System.StringComparison.Ordinal)) return t;
            return null;
        }

        private static void SetLayer(Transform item, int layer)
        {
            item.gameObject.layer = layer;
            foreach (Transform child in item) SetLayer(child, layer);
        }
    }
}
