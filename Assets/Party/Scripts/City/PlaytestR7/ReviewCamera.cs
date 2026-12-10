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
        // Metros que baja el punto de mira (agachado: la cámara acompaña la cabeza).
        public float Lower{get;set;}
        // Manejando (ReviewCarjack): se aleja y sube para ver el auto entero y, sin mover el ratón, vuelve sola detrás del auto.
        public Transform Vehicle{get;set;}
        // Auto que se está usando (subir, manejar, bajar): no empuja la cámara contra la cabeza del jugador.
        public Transform Ignored{get;set;}
        private const float RecenterAfter=1.2f, DriveRecenterAfter=.5f;
        private float drive,idleLook,carSpeed;
        private Vector3 lastCar,carPivot;
        private bool hadCar;
        private readonly RaycastHit[] hits=new RaycastHit[16];
        private Camera lens;
        private const float JoltSeconds=.35f;
        private float joltLeft,joltStrength,joltSide;
        // Sacudón corto al recibir un golpe (0–1); «side» −1 golpe desde la izquierda, +1 desde la derecha.
        public void Jolt(float strength,float side){joltStrength=Mathf.Clamp01(strength);joltSide=Mathf.Clamp(side,-1f,1f);joltLeft=JoltSeconds;}
        public void Configure(ReviewInput controls,Transform target,GameSettings options){input=controls;player=target;settings=options;ResetView(0);}
        public void ResetView(float direction){yaw=direction;pitch=18;if(player!=null){transform.rotation=Quaternion.Euler(pitch,yaw,0);transform.position=player.position+Vector3.up*1.35f-transform.forward*4;}}
        private void LateUpdate()
        {
            if(input==null || player==null)return;
            if(input.Active){float sensitivity=settings!=null?settings.MouseSensitivity:1;yaw+=input.Look.x*.12f*sensitivity;pitch=Mathf.Clamp(pitch-input.Look.y*.10f*sensitivity,-35,70);}
            idleLook=input.Look.sqrMagnitude>.25f?0f:idleLook+Time.deltaTime;
            drive=Mathf.MoveTowards(drive,Vehicle!=null?1f:0f,Time.deltaTime*1.5f);
            // Manejando: la cámara sigue al auto desde atrás, centrada en el auto (no en el asiento del conductor, que queda
            // adelante y a un costado) y se acomoda detrás más rápido cuanto más rápido va.
            if(Vehicle!=null)
            {
                float step=Vector3.Distance(Vehicle.position,lastCar)/Mathf.Max(.0001f,Time.deltaTime);
                carSpeed=Mathf.Lerp(carSpeed,hadCar?step:0f,1f-Mathf.Exp(-4f*Time.deltaTime));
                lastCar=Vehicle.position;hadCar=true;
                if(idleLook>DriveRecenterAfter)
                {
                    float follow=Mathf.Lerp(2.5f,6f,Mathf.InverseLerp(2f,20f,carSpeed));
                    yaw=Mathf.LerpAngle(yaw,Vehicle.eulerAngles.y,1f-Mathf.Exp(-follow*Time.deltaTime));
                    pitch=Mathf.Lerp(pitch,10f,1f-Mathf.Exp(-3f*Time.deltaTime));
                }
            }
            else{hadCar=false;carSpeed=0f;}
            if (lens == null) lens = GetComponent<Camera>();
            float blend = Mathf.SmoothStep(0f, 1f, Aim);
            float driving = Mathf.SmoothStep(0f, 1f, drive);
            // Rápido se abre un poco el ángulo: da sensación de velocidad.
            float field = Mathf.Lerp(60f, 51f, blend) + 8f * driving * Mathf.InverseLerp(5f, 25f, carSpeed);
            if (lens != null) lens.fieldOfView = field;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            if (joltLeft > 0f)
            {
                joltLeft -= Time.deltaTime;
                float k = joltStrength * Mathf.Clamp01(joltLeft / JoltSeconds);
                float shake = Mathf.Sin(joltLeft * 70f);
                rotation *= Quaternion.Euler(-3.5f * k + 1.2f * k * shake, 1.5f * k * shake, -4f * joltSide * k);
            }
            Vector3 pivot = player.position + Vector3.up * (Mathf.Lerp(1.35f, 1.50f, blend) - Lower);
            if (Vehicle != null) carPivot = Vehicle.position + Vector3.up * 1.55f; // al bajar se vuelve suave al jugador
            if (driving > 0f) pivot = Vector3.Lerp(pivot, carPivot, driving);
            float depth = Mathf.Lerp(Mathf.Lerp(4f, 1.80f, blend), 7.2f, driving);
            float halfWidth = depth * Mathf.Tan(field * Mathf.Deg2Rad * .5f) * (lens != null ? lens.aspect : 1f);
            float side = Mathf.Min(.87f, halfWidth * .56f) * blend;
            Vector3 boom = rotation * new Vector3(side, 0f, -depth);
            // Barre desde el jugador: incluye el desplazamiento lateral cerca de las esquinas.
            float distance = boom.magnitude;
            Vector3 direction = boom / distance;
            // El auto que maneja no tapa la cámara.
            int count = Physics.SphereCastNonAlloc(pivot, .15f, direction, hits, distance,
                ~((1 << 29) | (1 << 30) | (1 << 31)), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (hits[i].distance > 0f && (Vehicle == null || !hits[i].collider.transform.IsChildOf(Vehicle))
                    && (Ignored == null || !hits[i].collider.transform.IsChildOf(Ignored)) && hits[i].distance < distance + .05f)
                    distance = Mathf.Max(0f, hits[i].distance - .05f);
            transform.SetPositionAndRotation(pivot + direction * distance, rotation);
        }
    }
}
