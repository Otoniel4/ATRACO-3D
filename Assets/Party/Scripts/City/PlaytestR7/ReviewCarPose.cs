using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.Player.Items;
using Alarma.Vehicles;

namespace Alarma.City.Playtest
{
    // Ajuste del jugador al auto, encima del clip de cuerpo entero de la capa Vehículo (CarRideAnimator: abrir la puerta,
    // sentarse, manejar, bajarse). El clip da la postura natural; esto la acomoda al tamaño de cada auto (lo pide
    // ReviewCarjack cada cuadro):
    // - Sentado al volante (peso 0–1): la cadera en el asiento, el torso un poco atrás, las piernas con IK hasta el piso
    //   de la cabina (rodillas arriba) y las manos en el volante a las diez y diez, girando con la dirección.
    // - Alcanzar con una mano (manija de la puerta, el conductor al que saca): la mano va al punto pedido con su peso.
    // Como las demás posturas, corre después de copiar la pose y de la inclinación (95) y la devuelve en Update.
    [DefaultExecutionOrder(97)]
    public sealed class ReviewCarPose : MonoBehaviour
    {
        private const float WheelRim = .16f, RimAngle = 32f, SeatBack = 8f;
        [SerializeField] private ReviewCharacterView rig;
        private Transform hips, spine;
        private readonly Transform[] leg = new Transform[6]; // muslo, rodilla y tobillo; izquierda y después derecha
        private readonly Quaternion[] saved = new Quaternion[11];
        private Vector3 savedHips;
        private float legLength;
        private bool posed;
        private DrivableCar car;
        private float seated, onWheel;
        private int seatFrame = -1;
        private readonly Vector3[] reach = new Vector3[2];
        private readonly float[] reachWeight = new float[2];
        private readonly int[] reachFrame = { -1, -1 };

        public void Configure(ReviewCharacterView character) => rig = character;

        // Sentado en «vehicle» con peso «body»; «hands» lleva las manos al volante.
        public void Seat(DrivableCar vehicle, float body, float hands)
        {
            car = vehicle; seated = Mathf.Clamp01(body); onWheel = Mathf.Clamp01(hands); seatFrame = Time.frameCount;
        }

        // Lleva una mano (derecha o izquierda) a «point» con peso «weight» en este cuadro.
        public void Reach(bool right, Vector3 point, float weight)
        {
            int side = right ? 1 : 0;
            reach[side] = point; reachWeight[side] = Mathf.Clamp01(weight); reachFrame[side] = Time.frameCount;
        }

        private void OnEnable() { if (rig != null) rig.RigChanged += Bind; Bind(); }
        private void OnDisable() { if (rig != null) rig.RigChanged -= Bind; Restore(); }

        private void Bind()
        {
            posed = false;
            hips = null;
            var root = rig != null ? rig.BodyRoot : null;
            if (root == null) return;
            Transform Bone(HumanBodyBones bone) => RigBones.Find(root, bone);
            spine = rig.Spine;
            leg[0] = Bone(HumanBodyBones.LeftUpperLeg); leg[1] = Bone(HumanBodyBones.LeftLowerLeg); leg[2] = Bone(HumanBodyBones.LeftFoot);
            leg[3] = Bone(HumanBodyBones.RightUpperLeg); leg[4] = Bone(HumanBodyBones.RightLowerLeg); leg[5] = Bone(HumanBodyBones.RightFoot);
            foreach (var bone in leg) if (bone == null) return;
            hips = Bone(HumanBodyBones.Hips);
            legLength = Vector3.Distance(leg[0].position, leg[1].position) + Vector3.Distance(leg[1].position, leg[2].position);
        }

        private void Update() => Restore();

        private void LateUpdate()
        {
            if (hips == null) return;
            bool sitting = seatFrame == Time.frameCount && car != null && seated > .001f;
            bool left = reachFrame[0] == Time.frameCount && reachWeight[0] > .001f;
            bool right = reachFrame[1] == Time.frameCount && reachWeight[1] > .001f;
            if (!sitting && !left && !right) return;
            Save();
            float body = sitting ? Mathf.SmoothStep(0f, 1f, seated) : 0f;
            Vector3 leftHand = Vector3.zero, rightHand = Vector3.zero;
            float leftWeight = 0f, rightWeight = 0f;
            if (sitting)
            {
                SitDown(body);
                if (onWheel > .001f && WheelHands(out leftHand, out rightHand)) leftWeight = rightWeight = onWheel * body;
            }
            if (left) { leftHand = leftWeight > 0f ? Vector3.Lerp(leftHand, reach[0], reachWeight[0]) : reach[0]; leftWeight = Mathf.Max(leftWeight, reachWeight[0]); }
            if (right) { rightHand = rightWeight > 0f ? Vector3.Lerp(rightHand, reach[1], reachWeight[1]) : reach[1]; rightWeight = Mathf.Max(rightWeight, reachWeight[1]); }
            Vector3 down = -transform.up, side = transform.right;
            if (leftWeight > .001f) TwoBoneIk.Solve(rig.LeftUpperArm, rig.LeftLowerArm, rig.LeftPalm, leftHand, down * .8f - side * .5f, leftWeight);
            if (rightWeight > .001f) TwoBoneIk.Solve(rig.RightUpperArm, rig.RightLowerArm, rig.RightPalm, rightHand, down * .8f + side * .5f, rightWeight);
        }

        // Cadera al asiento (como SeatedPose de los conductores NPC) y piernas al piso de la cabina con las rodillas arriba.
        private void SitDown(float body)
        {
            Transform frame = car.transform;
            Vector3 leftAnkle = leg[2].position, rightAnkle = leg[5].position;
            Quaternion leftFoot = leg[2].rotation, rightFoot = leg[5].rotation;
            Vector3 seatHips = car.Seat.position + frame.up * .04f - frame.forward * .08f;
            hips.position = Vector3.Lerp(hips.position, seatHips, body);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(-SeatBack * body, frame.right) * spine.rotation;
            Bounds floor = car.FloorLocal;
            Vector3 bend = frame.up + frame.forward * .3f;
            for (int s = 0; s < 2; s++)
            {
                Transform thigh = leg[s * 3], knee = leg[s * 3 + 1], ankle = leg[s * 3 + 2];
                Vector3 hip = frame.InverseTransformPoint(thigh.position);
                // El pie en el piso de la cabina, adelante de la cadera (pedales), sin salirse del piso.
                Vector3 pedal = new Vector3(Mathf.Clamp(hip.x, floor.min.x + .11f, floor.max.x - .11f), floor.max.y + .09f,
                    Mathf.Min(hip.z + legLength * .78f, floor.max.z - .25f));
                Vector3 target = Vector3.Lerp(s == 0 ? leftAnkle : rightAnkle, frame.TransformPoint(pedal), body);
                TwoBoneIk.Solve(thigh, knee, ankle, target, bend, 1f);
                ankle.rotation = s == 0 ? leftFoot : rightFoot;
            }
        }

        // Puntos del aro del volante a las diez y diez, girados con la dirección del auto.
        private bool WheelHands(out Vector3 left, out Vector3 right)
        {
            left = right = Vector3.zero;
            if (car.SteeringGrip == null) return false;
            Vector3 axis = car.SteeringAxis;
            Vector3 up = Vector3.ProjectOnPlane(car.transform.up, axis).normalized;
            Vector3 across = Vector3.ProjectOnPlane(car.transform.right, axis).normalized;
            Quaternion turn = Quaternion.AngleAxis(car.WheelTurn, axis);
            float c = Mathf.Cos(RimAngle * Mathf.Deg2Rad), s = Mathf.Sin(RimAngle * Mathf.Deg2Rad);
            Vector3 center = car.SteeringGrip.position;
            left = center + turn * ((-across * c + up * s) * WheelRim);
            right = center + turn * ((across * c + up * s) * WheelRim);
            return true;
        }

        private void Save()
        {
            savedHips = hips.localPosition;
            for (int i = 0; i < 6; i++) saved[i] = leg[i].localRotation;
            saved[6] = spine != null ? spine.localRotation : Quaternion.identity;
            saved[7] = rig.LeftUpperArm != null ? rig.LeftUpperArm.localRotation : Quaternion.identity;
            saved[8] = rig.LeftLowerArm != null ? rig.LeftLowerArm.localRotation : Quaternion.identity;
            saved[9] = rig.RightUpperArm != null ? rig.RightUpperArm.localRotation : Quaternion.identity;
            saved[10] = rig.RightLowerArm != null ? rig.RightLowerArm.localRotation : Quaternion.identity;
            posed = true;
        }

        // Devuelve la pose antes de que la animación del cuadro siguiente la vuelva a escribir.
        private void Restore()
        {
            if (!posed || hips == null) return;
            posed = false;
            hips.localPosition = savedHips;
            for (int i = 0; i < 6; i++) leg[i].localRotation = saved[i];
            if (spine != null) spine.localRotation = saved[6];
            if (rig.LeftUpperArm != null) rig.LeftUpperArm.localRotation = saved[7];
            if (rig.LeftLowerArm != null) rig.LeftLowerArm.localRotation = saved[8];
            if (rig.RightUpperArm != null) rig.RightUpperArm.localRotation = saved[9];
            if (rig.RightLowerArm != null) rig.RightLowerArm.localRotation = saved[10];
        }
    }
}
