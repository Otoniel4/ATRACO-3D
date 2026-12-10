using System;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Player.Masks
{
    // Pone y quita la máscara elegida con una tecla. La coloca entre los ojos del cuerpo activo y la orienta con los
    // huesos de la propia cabeza (ojos y cuello), así calza igual en cualquier pose y en cualquier personaje.
    // Con la máscara puesta en la calle, la policía lo ve sospechoso (IConspicuous); al quitársela, la policía que solo
    // vio la máscara le pierde el rastro antes (IMasked, lo lee WantedSearch).
    public sealed class MaskWearer : MonoBehaviour, IMasked, IConspicuous
    {
        // Distancia típica entre los ojos para la que están modeladas las máscaras (metros).
        private const float ModelEyeGap = .064f;
        [SerializeField] private MaskWardrobe wardrobe;
        [SerializeField] private MonoBehaviour controls;
        [SerializeField] private MonoBehaviour character;
        [SerializeField, Tooltip("Inclinación de la máscara respecto del cuello (grados; negativo la endereza).")]
        private float facePitch = -10f;
        [SerializeField, Tooltip("Sin huesos de ojos: altura y avance de los ojos desde el hueso de la cabeza (metros).")]
        private Vector2 eyesFromHead = new Vector2(.09f, .064f);
        private IMaskControls input;
        private ICharacterAnimator body;
        private GameObject worn;
        private bool wearing;

        // true: se puso la máscara; false: se la quitó.
        public event Action<bool> Toggled;
        // Pidió la máscara sin tener ninguna.
        public event Action MissingMask;

        public bool Masked => wearing && worn != null;
        public bool Conspicuous => Masked;
        public MaskDefinition Current => wearing ? wardrobe?.Selected : null;

        public void Configure(MaskWardrobe masks, MonoBehaviour maskControls, MonoBehaviour characterAnimator)
        {
            wardrobe = masks; controls = maskControls; character = characterAnimator;
        }

        private void Awake()
        {
            input = controls as IMaskControls;
            body = character as ICharacterAnimator;
        }

        private void OnEnable()
        {
            if (body != null) body.RigChanged += Refresh;
            if (wardrobe != null) wardrobe.Changed += Refresh;
        }

        private void OnDisable()
        {
            if (body != null) body.RigChanged -= Refresh;
            if (wardrobe != null) wardrobe.Changed -= Refresh;
        }

        private void Update()
        {
            if (input == null || !input.Active || !input.MaskPressed) return;
            if (wardrobe == null || wardrobe.Selected == null) { MissingMask?.Invoke(); return; }
            SetWorn(!wearing);
        }

        public void SetWorn(bool on)
        {
            if (on && (wardrobe == null || wardrobe.Selected == null)) on = false;
            if (wearing == on) return;
            wearing = on;
            Refresh();
            Toggled?.Invoke(wearing);
        }

        // Vuelve a armar la máscara: cambió el cuerpo (otro personaje) o la máscara elegida.
        private void Refresh()
        {
            if (worn != null) Destroy(worn);
            worn = null;
            if (!wearing || wardrobe == null || wardrobe.Selected == null || wardrobe.Selected.Model == null) return;
            var animator = body?.Animator;
            var head = Bone(animator, HumanBodyBones.Head, "Head");
            if (head == null) return;
            Place(animator, head, out Vector3 center, out Quaternion face, out float scale);
            // Envoltorio con la pose de la cara; el modelo conserva dentro su propia rotación de importación.
            worn = new GameObject("Máscara " + wardrobe.Selected.DisplayName);
            worn.transform.SetPositionAndRotation(center + face * wardrobe.Selected.Offset, face);
            worn.transform.localScale = Vector3.one * scale;
            Instantiate(wardrobe.Selected.Model, worn.transform, false);
            foreach (var t in worn.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = head.gameObject.layer;
            worn.transform.SetParent(head, true);
        }

        // Centro entre los ojos y orientación de la cara: derecha de ojo a ojo, arriba del cuello a la cabeza.
        private void Place(Animator animator, Transform head, out Vector3 center, out Quaternion face, out float scale)
        {
            var root = transform;
            var neck = Bone(animator, HumanBodyBones.Neck, "Neck") ?? head.parent;
            var left = Bone(animator, HumanBodyBones.LeftEye, "LeftEye");
            var right = Bone(animator, HumanBodyBones.RightEye, "RightEye");
            Vector3 across;
            if (left != null && right != null)
            {
                center = (left.position + right.position) * .5f;
                across = right.position - left.position;
                scale = Mathf.Clamp(across.magnitude / ModelEyeGap, .85f, 1.2f);
                across.Normalize();
            }
            else
            {
                across = root.right;
                center = head.position;
                scale = 1f;
            }
            Vector3 up = Vector3.ProjectOnPlane(head.position - (neck != null ? neck.position : head.position - root.up), across).normalized;
            if (up.sqrMagnitude < .5f) up = root.up;
            face = Quaternion.LookRotation(Vector3.Cross(across, up), up) * Quaternion.Euler(facePitch, 0f, 0f);
            if (left == null || right == null) center += face * new Vector3(0f, eyesFromHead.x, eyesFromHead.y);
        }

        // Hueso por el avatar Humanoid; en esqueletos Generic, por su nombre (Mixamo: «Head», «Neck»).
        private static Transform Bone(Animator animator, HumanBodyBones bone, string name)
        {
            if (animator == null) return null;
            if (animator.isHuman) return animator.GetBoneTransform(bone);
            foreach (var t in animator.GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.EndsWith(":" + name)) return t;
            return null;
        }
    }
}
