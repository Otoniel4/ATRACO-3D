using UnityEngine;
using Alarma.Core.Settings;
namespace Alarma.City.Playtest
{
    // Cámara en tercera persona que no atraviesa paredes ni techos. Al apuntar se acerca y pasa sobre el hombro derecho.
    [DefaultExecutionOrder(100)]
    public sealed class ReviewCamera:MonoBehaviour
    {
        [SerializeField] private ReviewInput input;
        [SerializeField] private Transform player;
        [SerializeField] private GameSettings settings;
        private float yaw=0,pitch=18;
        public float Yaw=>yaw;
        // 0 normal, 1 apuntando (la fija quien usa el arma).
        public float Aim{get;set;}
        private Camera lens;
        public void Configure(ReviewInput controls,Transform target,GameSettings options){input=controls;player=target;settings=options;ResetView(0);}
        public void ResetView(float direction){yaw=direction;pitch=18;if(player!=null){transform.rotation=Quaternion.Euler(pitch,yaw,0);transform.position=player.position+Vector3.up*1.35f-transform.forward*4;}}
        private void LateUpdate()
        {
            if(input==null || player==null)return;
            if(input.Active){float sensitivity=settings!=null?settings.MouseSensitivity:1;yaw+=input.Look.x*.12f*sensitivity;pitch=Mathf.Clamp(pitch-input.Look.y*.10f*sensitivity,-35,70);}
            if (lens == null) lens = GetComponent<Camera>();
            float blend = Mathf.SmoothStep(0f, 1f, Aim);
            float field = Mathf.Lerp(60f, 51f, blend);
            if (lens != null) lens.fieldOfView = field;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = player.position + Vector3.up * Mathf.Lerp(1.35f, 1.50f, blend);
            float depth = Mathf.Lerp(4f, 1.80f, blend);
            float halfWidth = depth * Mathf.Tan(field * Mathf.Deg2Rad * .5f) * (lens != null ? lens.aspect : 1f);
            float side = Mathf.Min(.87f, halfWidth * .56f) * blend;
            Vector3 boom = rotation * new Vector3(side, 0f, -depth);
            // Barre desde el jugador: incluye el desplazamiento lateral cerca de las esquinas.
            float distance = boom.magnitude;
            Vector3 direction = boom / distance;
            if (Physics.SphereCast(pivot, .15f, direction, out var hit, distance,
                ~((1 << 29) | (1 << 30) | (1 << 31)), QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0f, hit.distance - .05f);
            transform.SetPositionAndRotation(pivot + direction * distance, rotation);
        }
    }
}
