using System;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    public enum FaceMood { Calm, Startled, Afraid, Speaking, Pleading }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(230)]
    public sealed class HumanoidFace : MonoBehaviour
    {
        [Serializable]
        private struct Channel
        {
            [SerializeField] private Transform bone;
            [SerializeField] private Vector3 restPosition, localUp, localAcross, localRight, localForward;
            [SerializeField] private Quaternion restRotation;

            internal Channel(Transform control, Transform frame)
            {
                bone = control;
                restPosition = control ? control.localPosition : Vector3.zero;
                restRotation = control ? control.localRotation : Quaternion.identity;
                localUp = control ? control.parent.InverseTransformVector(frame.up) : Vector3.zero;
                localAcross = control ? control.parent.InverseTransformVector(frame.right) : Vector3.zero;
                localRight = control ? control.parent.InverseTransformDirection(frame.right) : Vector3.right;
                localForward = control ? control.parent.InverseTransformDirection(frame.forward) : Vector3.forward;
            }

            internal void Apply(float vertical, float degrees = 0f, float horizontal = 0f, float tilt = 0f)
            {
                if (!bone) return;
                bone.SetLocalPositionAndRotation(restPosition + localUp * vertical + localAcross * horizontal,
                    Quaternion.AngleAxis(tilt, localForward) * Quaternion.AngleAxis(degrees, localRight) * restRotation);
            }

            internal void Look(float pitch, float yaw)
            {
                if (bone) bone.localRotation = Quaternion.AngleAxis(yaw, localUp) * Quaternion.AngleAxis(pitch, localRight) * restRotation;
            }
        }

        [SerializeField] private SkinnedMeshRenderer skin;
        [SerializeField] private Channel jaw, leftUpperLid, rightUpperLid, leftLowerLid, rightLowerLid;
        [SerializeField] private Channel leftBrow, rightBrow, leftOuterBrow, rightOuterBrow, leftMouth, rightMouth;
        [SerializeField] private Channel leftEye, rightEye;
        [SerializeField] private bool slidingLids;
        [SerializeField] private float leftLidGap, rightLidGap;
        [SerializeField] private Vector2 neutralMouthOffset;
        [SerializeField] private float neutralLidOffset;
        [SerializeField] private bool expressive;
        [SerializeField] private FaceCapture captured;
        private FaceMood mood;
        private float elapsed, blinkAt, phase, fear, speech;
        private Vector3 capturedLeft, capturedRight;
        private float capturedJaw, creaseLeft, creaseRight;
        private float browTilt, lipTension, neutralWeight;
        private Vector2 gaze;

        private float RestWeight => expressive ? 1f : neutralWeight;
        private float RestLid => .075f + neutralLidOffset * RestWeight;

        public void UseCapture(TextAsset source) => captured = FaceCapture.Load(source);

        public void Configure(Animator avatar, SkinnedMeshRenderer visibleSkin) => Configure(avatar, visibleSkin, default);

        public void Configure(Animator avatar, SkinnedMeshRenderer visibleSkin, Vector2 calmMouthOffset,
            float calmLidOffset = 0f, bool expressiveFace = false)
        {
            skin = visibleSkin;
            neutralMouthOffset = calmMouthOffset;
            neutralLidOffset = calmLidOffset;
            expressive = expressiveFace;
            var frame = avatar.transform;
            var bones = frame.GetComponentsInChildren<Transform>(true);
            Transform Find(string name) => Array.Find(bones, bone => bone.name == name);
            Channel Bind(string name) => new Channel(Find(name), frame);
            slidingLids = Find("Bip01 MJaw") != null;
            jaw = Bind(slidingLids ? "Bip01 MJaw" : "jaw");
            leftEye = Bind(slidingLids ? "Bip01 LEye" : "eye_l");
            rightEye = Bind(slidingLids ? "Bip01 REye" : "eye_r");
            leftBrow = Bind(slidingLids ? "Bip01 LInnerEyebrow" : "eyebrow_l");
            rightBrow = Bind(slidingLids ? "Bip01 RInnerEyebrow" : "eyebrow_r");
            leftOuterBrow = Bind("Bip01 LOuterEyebrow");
            rightOuterBrow = Bind("Bip01 ROuterEyebrow");
            leftMouth = Bind(slidingLids ? "Bip01 LMouthCorner" : "mouth_l");
            rightMouth = Bind(slidingLids ? "Bip01 RMouthCorner" : "mouth_r");
            leftUpperLid = Bind(slidingLids ? "Bip01 LEyeBlinkTop" : "eyelid_l");
            rightUpperLid = Bind(slidingLids ? "Bip01 REyeBlinkTop" : "eyelid_r");
            leftLowerLid = Bind("Bip01 LEyeBlinkBottom");
            rightLowerLid = Bind("Bip01 REyeBlinkBottom");
            if (slidingLids)
            {
                leftLidGap = Gap("L");
                rightLidGap = Gap("R");
            }

            float Gap(string side)
            {
                var top = Find($"Bip01 {side}EyeBlinkTop");
                var bottom = Find($"Bip01 {side}EyeBlinkBottom");
                return top && bottom ? Mathf.Abs(Vector3.Dot(top.position - bottom.position, frame.up)) : 0f;
            }
        }

        private void OnEnable()
        {
            phase = (uint)GetInstanceID() % 101 / 101f;
            blinkAt = Time.time + .9f + 3f * phase;
            mood = FaceMood.Calm;
            elapsed = fear = speech = 0f;
            capturedLeft = capturedRight = default;
            capturedJaw = creaseLeft = creaseRight = browTilt = lipTension = 0f;
            neutralWeight = 1f;
            gaze = Vector2.zero;
        }

        public void SetMood(FaceMood value, float startTime = 0f)
        {
            if (mood == value) return;
            mood = value;
            elapsed = startTime;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            neutralWeight = Mathf.MoveTowards(neutralWeight, mood == FaceMood.Calm ? 1f : 0f, dt * 7f);
            if (captured != null)
            {
                ApplyCapture(dt);
                return;
            }
            float fearTarget = mood switch
            {
                FaceMood.Startled => Mathf.Lerp(1f, .42f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.20f, .92f, elapsed))),
                FaceMood.Afraid => .52f,
                FaceMood.Speaking => .20f,
                FaceMood.Pleading => .74f + .24f * PleaReflex(),
                _ => 0f
            };
            fear = Mathf.MoveTowards(fear, fearTarget, dt * (fearTarget > fear ? 12f : 3.3f));
            speech = Mathf.MoveTowards(speech, mood == FaceMood.Speaking ? 1f : 0f, dt * 7f);
            if (!skin || !skin.isVisible) return;

            float blink = Blink();
            float lid = Mathf.Lerp(RestLid - .17f * fear, 1f, blink * (1f - .8f * fear));
            ApplyLids(lid, lid);
            Vector2 glance = RestGlance();
            bool pleading = mood == FaceMood.Pleading;
            Vector2 targetGaze = glance + (pleading ? new Vector2(0f, -3.2f) : Vector2.zero);
            gaze = Vector2.Lerp(gaze, targetGaze, 1f - Mathf.Exp(-dt * 15f));
            ApplyGaze(gaze);
            float phrase = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.43f, .15f, Mathf.Sin(elapsed * 4.1f + phase)));
            float syllable = Mathf.Max(0f, Mathf.Sin(elapsed * 27f + .7f * Mathf.Sin(elapsed * 12f + phase)));
            float mouth = speech * phrase * syllable + (pleading ? PleaAnimation.Syllable(elapsed) : 0f);
            // Cejas juntas y comisuras bajas, con apertura breve de mandíbula.
            jaw.Apply(0f, 4.1f * fear + 5.4f * mouth);
            leftBrow.Apply(-.0006f + .0064f * fear + GlanceBrow(glance.x), horizontal: .0032f * fear);
            rightBrow.Apply(-.0006f + .0055f * fear + GlanceBrow(-glance.x), horizontal: -.0032f * fear);
            leftOuterBrow.Apply(-.0016f * fear);
            rightOuterBrow.Apply(-.0016f * fear);
            float corners = -.0011f - .0068f * fear - .0006f * mouth;
            ApplyMouth(corners, corners, -.0012f * fear);
        }

        private void ApplyCapture(float dt)
        {
            bool startled = mood == FaceMood.Startled;
            bool speaking = mood == FaceMood.Speaking;
            bool pleading = mood == FaceMood.Pleading;
            bool concerned = mood == FaceMood.Afraid || speaking || pleading;
            float pleaReflex = pleading ? PleaReflex() : 0f;
            float plea = pleading ? PleaAnimation.Syllable(elapsed) : 0f;
            float concernTime = captured.worried.duration * (.18f + .79f * Mathf.PingPong(.32f + elapsed * .81f, 1f));
            var face = mood switch
            {
                FaceMood.Startled => captured.startled.At(elapsed),
                FaceMood.Afraid or FaceMood.Speaking or FaceMood.Pleading => captured.worried.At(concernTime),
                _ => default
            };
            var voice = speaking ? captured.DialogueAt(elapsed) : default;
            float reflex = startled ? 1f - .66f * Mathf.SmoothStep(0f, 1f, (elapsed - .24f) / .52f) : 1f;
            float alert = Mathf.Clamp01((face.eyeWideLeft + face.eyeWideRight) * 2.4f) * reflex;
            float tension = Mathf.Clamp01((face.mouthPressLeft + face.mouthPressRight) * 1.65f);
            float response = 1f - Mathf.Exp(-dt * (startled ? 26f : 15f));
            float rounded = Mathf.Clamp01((voice.mouthFunnel + voice.mouthPucker) * 1.8f);
            // El sobresalto cede rápido y deja tensión en cejas y boca mientras dura la preocupación.
            float shock = pleading ? .77f * pleaReflex : expressive && startled ? reflex : 0f;
            float worry = pleading ? .92f : expressive && concerned ? (speaking ? .52f : 1f) : 0f;
            capturedLeft = Vector3.Lerp(capturedLeft, Target(face.eyeSquintLeft, face.eyeWideLeft,
                face.browDownLeft, voice.browOuterUpLeft, face.mouthFrownLeft), response);
            capturedRight = Vector3.Lerp(capturedRight, Target(face.eyeSquintRight, face.eyeWideRight,
                face.browDownRight, voice.browOuterUpRight, face.mouthFrownRight), response);
            float pinch = .0011f * shock + .0019f * worry + .0011f * plea;
            float creaseScale = expressive ? .018f : .039f;
            creaseLeft = Mathf.Lerp(creaseLeft, creaseScale * face.browDownLeft + pinch, response);
            creaseRight = Mathf.Lerp(creaseRight, creaseScale * face.browDownRight + pinch, response);
            float raisedInnerBrow = pleading ? 3.5f + 3f * pleaReflex : 0f;
            browTilt = Mathf.Lerp(browTilt, 8f * alert + 12f * tension + 7f * shock + 11f * worry + raisedInnerBrow, response);
            float lipPull = .0012f * alert + .0015f * tension + .0022f * rounded + .001f * worry;
            lipTension = Mathf.Lerp(lipTension, pleading ? lipPull * .72f : lipPull, response);
            float speechLimit = expressive ? 6.6f : 8.8f;
            float open = Mathf.Min(speechLimit, 29f * voice.jawOpen) + (startled ? 1.2f * alert : 0f) + 2.3f * shock
                + (pleading ? 1.2f + 1.65f * pleaReflex + 5.2f * plea : 0f);
            capturedJaw = Mathf.Lerp(capturedJaw, open, 1f - Mathf.Exp(-dt * 28f));
            Vector2 glance = RestGlance();
            gaze = Vector2.Lerp(gaze, glance + new Vector2(
                Mathf.Clamp(34f * (face.gazeRight + voice.gazeRight), -8f, 8f),
                Mathf.Clamp(-29f * (face.gazeUp + voice.gazeUp) - (pleading ? 3.2f : 0f), -6f, 6f)), response);
            if (!skin || !skin.isVisible) return;
            float blink = Blink() * (pleading ? Mathf.Lerp(1f, .3f, pleaReflex) : startled ? .15f : concerned ? .78f : 1f);
            float blinkLeft = Mathf.Max(blink, Mathf.Clamp01(1.35f * (face.eyeBlinkLeft + voice.eyeBlinkLeft)));
            float blinkRight = Mathf.Max(blink, Mathf.Clamp01(1.35f * (face.eyeBlinkRight + voice.eyeBlinkRight)));
            ApplyLids(Mathf.Lerp(RestLid + capturedLeft.x, 1f, blinkLeft), Mathf.Lerp(RestLid + capturedRight.x, 1f, blinkRight));
            ApplyGaze(gaze);
            leftBrow.Apply(-.0006f + capturedLeft.y + GlanceBrow(glance.x), horizontal: creaseLeft, tilt: browTilt);
            rightBrow.Apply(-.0006f + capturedRight.y + GlanceBrow(-glance.x), horizontal: -creaseRight, tilt: -browTilt);
            ApplyMouth(-.0011f + capturedLeft.z, -.0011f + capturedRight.z, lipTension);
            jaw.Apply(0f, capturedJaw);

            Vector3 Target(float squint, float wide, float browDown, float outerUp, float frown)
            {
                float mouthDrop = expressive || pleading
                    ? Mathf.Min(pleading ? .0072f : .0065f, .0032f * alert + .0031f * tension + .012f * frown + .0011f * shock + .0029f * worry + .0023f * plea)
                    : .0046f * alert + .0057f * tension + .012f * frown;
                float alarmedLid = pleading ? -.078f - .18f * pleaReflex : 0f;
                float browLift = pleading ? .0015f + .0022f * pleaReflex + .0021f * plea : 0f;
                return new Vector3(
                    squint * (pleading ? 1.5f : 2.2f) - wide * 1.55f * reflex - .18f * alert - .18f * shock - .10f * worry + alarmedLid,
                    .009f * face.browInnerUp - .022f * browDown + .006f * alert + .010f * outerUp + .0042f * shock + .0026f * worry + browLift,
                    -mouthDrop);
            }
        }

        private float PleaReflex() => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.13f, .73f, elapsed));

        private Vector2 RestGlance()
        {
            if (!expressive || mood != FaceMood.Calm) return Vector2.zero;
            // La mirada cambia de punto, se sostiene un instante y vuelve al frente.
            float clock = elapsed + 4f * phase;
            float beat = Mathf.Repeat(clock, 4f);
            float hold = Mathf.SmoothStep(0f, 1f, (beat - .48f) / .14f)
                * Mathf.SmoothStep(1f, 0f, (beat - 1.22f) / .18f) * neutralWeight;
            float direction = Mathf.Repeat(clock, 8f) < 4f ? 1f : -1f;
            return new Vector2(5.6f * direction, 1.1f) * hold;
        }

        private void ApplyGaze(Vector2 look)
        {
            leftEye.Look(look.y, look.x);
            rightEye.Look(look.y, look.x);
        }

        private static float GlanceBrow(float yaw) => .00021f * Mathf.Max(0f, yaw);

        private void ApplyMouth(float leftHeight, float rightHeight, float inset)
        {
            Vector2 calm = neutralMouthOffset * RestWeight;
            float inward = inset + calm.x;
            leftMouth.Apply(leftHeight - calm.y, horizontal: inward);
            rightMouth.Apply(rightHeight - calm.y, horizontal: -inward);
        }

        private void ApplyLids(float left, float right)
        {
            if (slidingLids)
            {
                leftUpperLid.Apply(-leftLidGap * left * .82f);
                rightUpperLid.Apply(-rightLidGap * right * .82f);
                leftLowerLid.Apply(leftLidGap * left * .18f);
                rightLowerLid.Apply(rightLidGap * right * .18f);
            }
            else
            {
                leftUpperLid.Apply(0f, 30f * left);
                rightUpperLid.Apply(0f, 30f * right);
            }
        }

        private float Blink()
        {
            float elapsed = Time.time - blinkAt;
            if (elapsed < 0f) return 0f;
            if (elapsed < .08f) return Mathf.SmoothStep(0f, 1f, elapsed / .08f);
            if (elapsed < .20f) return Mathf.SmoothStep(1f, 0f, (elapsed - .08f) / .12f);
            blinkAt = Time.time + 2.7f + 2.4f * Mathf.PingPong(Time.time * .73f + phase, 1f);
            return 0f;
        }
    }
}
