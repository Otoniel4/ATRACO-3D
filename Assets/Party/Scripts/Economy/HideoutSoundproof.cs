using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Economy
{
    // La guarida está insonorizada: los disparos y estallidos de adentro no los oyen civiles, guardias ni policía. Usa la
    // misma caja disparadora que la zona de guardado (HideoutSaveZone).
    [RequireComponent(typeof(BoxCollider))]
    public sealed class HideoutSoundproof : MonoBehaviour, ISoundproofArea
    {
        private BoxCollider box;

        private void Awake() => box = GetComponent<BoxCollider>();

        public bool Contains(Vector3 point)
        {
            if (box == null) box = GetComponent<BoxCollider>();
            Vector3 local = transform.InverseTransformPoint(point) - box.center;
            Vector3 half = box.size * .5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }
    }
}
