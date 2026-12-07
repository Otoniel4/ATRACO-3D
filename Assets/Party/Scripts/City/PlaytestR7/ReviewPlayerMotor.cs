using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Alarma.Core.Contracts;
namespace Alarma.City.Playtest
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ReviewPlayerMotor:MonoBehaviour,IKnockable
    {
        // Umbrales del Blend Tree de locomoción (CityLifeAnimatorFactory): caminar 1,6 m/s y correr 3,6 m/s.
        private const float WalkSpeed=1.6f,RunSpeed=3.6f,Acceleration=9f,Deceleration=12f,TurnSpeed=720f,Gravity=20f;
        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewCamera view;
        [SerializeField] private MonoBehaviour worldSource; // implementa IPlayableWorld
        private IPlayableWorld world;
        private CharacterController controller;
        private Vector3 spawn,planar;
        private float vertical;
        private Vector3 shove; // empujón de un golpe: se suma al movimiento y se frena solo
        private const float ShoveBrake=9f;
        private float appearanceWalkSpeed = WalkSpeed;
        private float appearanceRunSpeed = RunSpeed;
        private bool followMovement;
        private bool needsGround=true;
        public float Speed{get;private set;}
        // Apuntando: el cuerpo mira hacia la cámara, camina de costado más despacio y no corre.
        public bool FaceView{get;set;}
        // Quieto mientras dura una acción de cuerpo completo (forzar con la palanca, abrir con la ganzúa, colocar la termita).
        public bool HoldStill{get;set;}
        // Derribado o arrestado (ReviewPlayerLife): no camina ni gira hasta quedar libre.
        public bool Blocked{get;set;}
        private const float AlignSeconds=.3f;
        private Pose alignTarget;private float alignLeft;
        // Lo pide un objeto que necesita que el jugador se pare en un lugar (bridas: detrás de la persona arrodillada).
        public void AlignTo(Pose pose){alignTarget=pose;alignLeft=AlignSeconds;}
        public event Action<float> SpeedChanged;
        public void Knock(Vector3 velocity){velocity.y=0;shove+=velocity;}
        public bool DoorHandBusy { get; set; }
        public Vector3 DoorFacing { get; set; }
        internal bool HasGroundContact => controller != null && controller.enabled && controller.isGrounded;
        internal float AppearanceWalkSpeed => appearanceWalkSpeed;
        internal bool SprintRequested => input != null && input.Active && input.Run && input.Move.sqrMagnitude > .001f
            && !Blocked && !HoldStill && !FaceView && alignLeft <= 0f;
        internal const float TightTurnSpeedRatio = .58f;
        public float BodyRadius => controller != null ? controller.radius : .24f;
        public bool CanUseDoor => input != null && input.Active && !Blocked && !HoldStill
            && !needsGround && alignLeft <= 0f && controller != null && controller.enabled
            && world != null && world.ReadyAt(transform.position);
        public Vector3 DoorApproachVelocity => MoveDirection * MovementSpeed;
        private float MovementSpeed => FaceView ? appearanceWalkSpeed * .6f : input.Run ? appearanceRunSpeed : appearanceWalkSpeed;
        internal void UseAppearanceSpeeds(float walk, float run)
        {
            appearanceWalkSpeed = walk > 0f ? walk : WalkSpeed;
            appearanceRunSpeed = run > 0f ? run : RunSpeed;
            followMovement = walk > 0f && run > 0f;
        }
        private Vector3 MoveDirection => Quaternion.Euler(0, view != null ? view.Yaw : 0, 0)
            * new Vector3(input != null ? input.Move.x : 0, 0, input != null ? input.Move.y : 0);
        public void Configure(ReviewInput controls,ReviewCamera camera,IPlayableWorld playable,Vector3 position)
        {input=controls;view=camera;world=playable;worldSource=playable as MonoBehaviour;spawn=position;transform.position=position;}
        private void Awake(){controller=GetComponent<CharacterController>();world??=worldSource as IPlayableWorld;spawn=transform.position;}
        public void Teleport(Vector3 position)
        {
            DoorHandBusy=false;DoorFacing=Vector3.zero;
            if(controller==null)controller=GetComponent<CharacterController>();controller.enabled=false;transform.position=position;controller.enabled=true;planar=Vector3.zero;shove=Vector3.zero;vertical=0;needsGround=true;
        }
        private void Update()
        {
            if(input==null || view==null || world==null)return;
            if(!world.ReadyAt(transform.position)){planar=Vector3.zero;Publish(0);return;}
            if(needsGround)
            {
                Physics.SyncTransforms();
                if(!ReviewPlayerGrounding.TryResolve(gameObject.scene.GetPhysicsScene(),transform.position,
                    controller.height,controller.radius,controller.slopeLimit,out var grounded,out _))
                {planar=Vector3.zero;Publish(0);return;}
                controller.enabled=false;transform.position=grounded;controller.enabled=true;spawn=grounded;vertical=0;
                needsGround=false;
            }
            Vector3 direction = input.Active && !Blocked ? MoveDirection : Vector3.zero;
            // Arranque y frenado graduales: sin saltos de velocidad ni pies que patinan al soltar las teclas.
            if(alignLeft>0f)
            {
                // Se desliza hasta el punto pedido en AlignSeconds y gira hacia donde se pide.
                Vector3 gap=alignTarget.position-transform.position;gap.y=0;
                planar=gap/Mathf.Max(alignLeft,Time.deltaTime);alignLeft-=Time.deltaTime;
                transform.rotation=Quaternion.RotateTowards(transform.rotation,alignTarget.rotation,TurnSpeed*2f*Time.deltaTime);
            }
            else
            {
                Vector3 target = HoldStill || Blocked ? Vector3.zero : direction * MovementSpeed;
                if (followMovement && target.sqrMagnitude > appearanceWalkSpeed * appearanceWalkSpeed
                    && planar.sqrMagnitude > appearanceWalkSpeed * appearanceWalkSpeed)
                {
                    float turn = Mathf.InverseLerp(35f, 100f, Vector3.Angle(planar, target));
                    target *= Mathf.Lerp(1f, TightTurnSpeedRatio, turn);
                }
                planar = Vector3.MoveTowards(planar, target,
                    (target.sqrMagnitude > planar.sqrMagnitude ? Acceleration : Deceleration) * Time.deltaTime);
                if(FaceView && !Blocked)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.Euler(0,view.Yaw,0),TurnSpeed*Time.deltaTime);
                else if(direction.sqrMagnitude>.001f)
                {
                    Vector3 heading = followMovement && planar.sqrMagnitude > .16f ? planar : direction;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading),
                        (followMovement ? 540f : TurnSpeed) * Time.deltaTime);
                }
                else if(input.Active && !Blocked && !HoldStill && DoorFacing.sqrMagnitude>.001f)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(DoorFacing),TurnSpeed*Time.deltaTime);
            }
            if(controller.isGrounded && vertical<0)vertical=-2;else vertical-=Gravity*Time.deltaTime;
            shove=Vector3.MoveTowards(shove,Vector3.zero,ShoveBrake*Time.deltaTime);
            Physics.SyncTransforms();controller.Move((planar+shove+Vector3.up*vertical)*Time.deltaTime);
            Vector3 p=transform.position;float limit=world.HalfSize;p.x=Mathf.Clamp(p.x,-limit,limit);p.z=Mathf.Clamp(p.z,-limit,limit);
            if((p-transform.position).sqrMagnitude>0)controller.Move(p-transform.position);
            if(transform.position.y<-8){Teleport(spawn);return;}
            // Contra una pared la velocidad real baja y la animación también, sin correr en el sitio.
            Vector3 real=controller.velocity;real.y=0;
            Publish(Mathf.Min(planar.magnitude,real.magnitude+(followMovement ? 0f : .25f)));
        }
        private void Publish(float speed){Speed=speed;SpeedChanged?.Invoke(speed);}
    }
}
