using UnityEngine;

namespace Alarma.Vehicles
{
    // Cómo se maneja un auto tomado por un jugador (física de WheelCollider). Un asset por tipo de auto si hace falta.
    [CreateAssetMenu(menuName = "Alarma/Vehículos/Ajustes de conducción", fileName = "Conduccion")]
    public sealed class CarDrivingSettings : ScriptableObject
    {
        [Header("Cuerpo")]
        [SerializeField, Min(300f), Tooltip("Kilos.")] private float mass = 1250f;
        [SerializeField, Min(0f), Tooltip("Empuje hacia el piso por (m/s)²: más agarre a alta velocidad.")] private float downforce = 3f;

        [Header("Motor y frenos (N·m por rueda)")]
        [SerializeField, Min(0f), Tooltip("Tracción delantera.")] private float motorTorque = 900f;
        [SerializeField, Min(0f)] private float brakeTorque = 2600f;
        [SerializeField, Min(0f), Tooltip("Freno de mano en las ruedas traseras (Espacio).")] private float handbrakeTorque = 4500f;
        [SerializeField, Min(0f), Tooltip("Freno suave al soltar el acelerador.")] private float rollingBrake = 80f;
        [SerializeField, Min(1f), Tooltip("m/s (33 ≈ 120 km/h).")] private float maxSpeed = 33f;
        [SerializeField, Min(1f), Tooltip("m/s en reversa.")] private float reverseSpeed = 8f;

        [Header("Dirección")]
        [SerializeField, Range(5f, 45f), Tooltip("Grados de las ruedas delanteras, detenido.")] private float maxSteer = 34f;
        [SerializeField, Range(2f, 30f), Tooltip("Grados a velocidad máxima (más estable).")] private float highSpeedSteer = 9f;
        [SerializeField, Min(10f), Tooltip("Grados por segundo que gira el volante.")] private float steerRate = 110f;

        [Header("Suspensión y agarre")]
        [SerializeField, Range(.05f, .4f), Tooltip("Recorrido en metros.")] private float suspension = .18f;
        [SerializeField, Min(1000f)] private float spring = 32000f;
        [SerializeField, Min(100f)] private float damper = 3800f;
        [SerializeField, Range(.5f, 3f), Tooltip("Agarre lateral de las cubiertas.")] private float grip = 1.5f;

        public float Mass => mass;
        public float Downforce => downforce;
        public float MotorTorque => motorTorque;
        public float BrakeTorque => brakeTorque;
        public float HandbrakeTorque => handbrakeTorque;
        public float RollingBrake => rollingBrake;
        public float MaxSpeed => maxSpeed;
        public float ReverseSpeed => reverseSpeed;
        public float MaxSteer => maxSteer;
        public float HighSpeedSteer => highSpeedSteer;
        public float SteerRate => steerRate;
        public float Suspension => suspension;
        public float Spring => spring;
        public float Damper => damper;
        public float Grip => grip;
    }
}
