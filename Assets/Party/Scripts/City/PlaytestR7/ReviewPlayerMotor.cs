using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Alarma.Core.Contracts;
namespace Alarma.City.Playtest
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ReviewPlayerMotor:MonoBehaviour,IKnockable,ICrouchPose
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
        // En guardia de pelea (ReviewMelee): igual que al apuntar, mira hacia la cámara y se desplaza sin darse vuelta.
        public bool GuardFacing{get;set;}
        public bool FacingLocked=>FaceView||GuardFacing;
        // Velocidad horizontal actual (para que las piernas sepan si avanza, retrocede o va de costado).
        public Vector3 Velocity=>planar;
        // Quieto mientras dura una acción de cuerpo completo (forzar con la palanca, abrir con la ganzúa, colocar la termita).
        public bool HoldStill{get;set;}
        // Derribado o arrestado (ReviewPlayerLife): no camina ni gira hasta quedar libre.
        public bool Blocked{get;set;}
        // Agachado (C): la cápsula baja a CrouchRatio de la altura de pie, camina a CrouchSpeedRatio y no corre.
        // Se levanta solo si arriba hay lugar para la cápsula de pie (bajo un mostrador o una mesa sigue agachado).
        private const float CrouchRatio=.64f,CrouchSpeedRatio=.5f,CrouchSeconds=.22f;
        private const int WorldMask=~((1<<29)|(1<<30)|(1<<31));
        private float standingHeight;private bool crouchWanted;
        public bool Crouched{get;private set;}
        // 0 de pie, 1 agachado del todo (la postura y la cámara lo siguen).
        public float CrouchBlend{get;private set;}
        // En un auto (ReviewCarjack): sin cápsula ni gravedad; quien lo sienta lo mueve con el auto.
        public bool Seated{get;private set;}
        public void Sit()
        {
            Seated=true;controller.enabled=false;planar=shove=Vector3.zero;vertical=0;alignLeft=0;
            crouchWanted=Crouched=false;CrouchBlend=0;controller.height=standingHeight;controller.center=new Vector3(0,standingHeight*.5f,0);
            Publish(0);
        }
        public void Stand(Vector3 position,Quaternion rotation)
        {
            Seated=false;transform.SetPositionAndRotation(position,rotation);controller.enabled=true;needsGround=true;
        }
        private const float AlignSeconds=.3f;
        private Pose alignTarget;private float alignLeft;
        // Lo pide un objeto que necesita que el jugador se pare en un lugar (bridas: detrás de la persona arrodillada).
        public void AlignTo(Pose pose){alignTarget=pose;alignLeft=AlignSeconds;}
        // Gancho: sube en línea recta hasta la altura del borde y después avanza sobre él, sin chocar (la cuerda tira).
        public void Hoist(Pose target,float seconds){hoistFrom=transform.position;hoistTo=target;hoistLeft=hoistTotal=Mathf.Max(.2f,seconds);}
        public bool Hoisting=>hoistLeft>0f;
        private Vector3 hoistFrom;private Pose hoistTo;private float hoistLeft,hoistTotal;
        // Lo lleva caminando (o corriendo) hacia «point», con su animación de pasos y sin atravesar nada; se pide cada
        // cuadro mientras dure (ir sola hasta la puerta de un auto). Vale también con HoldStill.
        private Vector3 guide;private bool guideRun;private int guideFrame=-1;
        public void Guide(Vector3 point,bool run){guide=point;guideRun=run;guideFrame=Time.frameCount;}
        private bool Guided=>guideFrame>=Time.frameCount-1 && !Blocked;
        private Vector3 GuideDirection{get{Vector3 gap=guide-transform.position;gap.y=0;float d=gap.magnitude;return d>.01f?gap/d*Mathf.Clamp01(d/.3f):Vector3.zero;}}
        private float GuideSpeed=>(guideRun?appearanceRunSpeed:appearanceWalkSpeed)*Carried;
        public event Action<float> SpeedChanged;
        public void Knock(Vector3 velocity){velocity.y=0;shove+=velocity;}
        public bool DoorHandBusy { get; set; }
        public Vector3 DoorFacing { get; set; }
        internal bool HasGroundContact => controller != null && controller.enabled && controller.isGrounded;
        internal float AppearanceWalkSpeed => appearanceWalkSpeed;
        // Paso agachado: 1 a la velocidad agachada normal (para mezclar quieto y caminando agachado).
        public float CrouchWalk => Crouched ? Mathf.Clamp01(Speed / Mathf.Max(.1f, appearanceWalkSpeed * CrouchSpeedRatio)) : 0f;
        internal bool SprintRequested => input != null && input.Active && input.Run && input.Move.sqrMagnitude > .001f
            && !Blocked && !HoldStill && !FacingLocked && !Crouched && !Seated && alignLeft <= 0f;
        internal const float TightTurnSpeedRatio = .58f;
        public float BodyRadius => controller != null ? controller.radius : .24f;
        public bool CanUseDoor => input != null && input.Active && !Blocked && !HoldStill
            && !needsGround && alignLeft <= 0f && controller != null && controller.enabled
            && world != null && world.ReadyAt(transform.position);
        public Vector3 DoorApproachVelocity => MoveDirection * MovementSpeed;
        private float MovementSpeed => (Crouched ? appearanceWalkSpeed * CrouchSpeedRatio : FacingLocked ? appearanceWalkSpeed * .6f
            : input.Run ? appearanceRunSpeed : appearanceWalkSpeed) * Carried;
        // Lo que lleva encima (la bolsa de botín) lo frena.
        private ISpeedModifier[] modifiers=Array.Empty<ISpeedModifier>();
        private float Carried{get{float factor=1f;foreach(var m in modifiers)factor*=m.SpeedMultiplier;return factor;}}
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
        private void Awake(){controller=GetComponent<CharacterController>();standingHeight=controller.height;modifiers=GetComponents<ISpeedModifier>();world??=worldSource as IPlayableWorld;spawn=transform.position;}
        public void Teleport(Vector3 position)
        {
            DoorHandBusy=false;DoorFacing=Vector3.zero;
            if(controller==null)controller=GetComponent<CharacterController>();controller.enabled=false;transform.position=position;controller.enabled=true;planar=Vector3.zero;shove=Vector3.zero;vertical=0;needsGround=true;
        }
        private void Update()
        {
            if(input==null || view==null || world==null)return;
            if(Seated){Publish(0);return;}
            if(hoistLeft>0f){StepHoist();return;}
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
            UpdateCrouch();
            bool guided=Guided;
            Vector3 direction = guided ? GuideDirection : input.Active && !Blocked ? MoveDirection : Vector3.zero;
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
                Vector3 target = guided ? direction * GuideSpeed : HoldStill || Blocked ? Vector3.zero : direction * MovementSpeed;
                if (followMovement && target.sqrMagnitude > appearanceWalkSpeed * appearanceWalkSpeed
                    && planar.sqrMagnitude > appearanceWalkSpeed * appearanceWalkSpeed)
                {
                    float turn = Mathf.InverseLerp(35f, 100f, Vector3.Angle(planar, target));
                    target *= Mathf.Lerp(1f, TightTurnSpeedRatio, turn);
                }
                planar = Vector3.MoveTowards(planar, target,
                    (target.sqrMagnitude > planar.sqrMagnitude ? Acceleration : Deceleration) * Time.deltaTime);
                if(FacingLocked && !Blocked && !guided)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.Euler(0,view.Yaw,0),TurnSpeed*Time.deltaTime);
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
        private void StepHoist()
        {
            hoistLeft-=Time.deltaTime;
            float t=1f-Mathf.Clamp01(hoistLeft/hoistTotal);
            Vector3 top=new Vector3(hoistFrom.x,hoistTo.position.y+.35f,hoistFrom.z);
            // 0–0,7: sube pegado a la pared; 0,7–1: pasa por encima del borde y apoya los pies.
            Vector3 p=t<.7f?Vector3.Lerp(hoistFrom,top,Mathf.SmoothStep(0f,1f,t/.7f)):Vector3.Lerp(top,hoistTo.position,Mathf.SmoothStep(0f,1f,(t-.7f)/.3f));
            controller.enabled=false;transform.position=p;
            transform.rotation=Quaternion.RotateTowards(transform.rotation,hoistTo.rotation,TurnSpeed*Time.deltaTime);
            planar=Vector3.zero;shove=Vector3.zero;vertical=0;
            if(hoistLeft<=0f){transform.position=hoistTo.position;controller.enabled=true;spawn=hoistTo.position;}
            Publish(0);
        }
        private void UpdateCrouch()
        {
            bool free=input.Active && !Blocked && !HoldStill;
            if(free && input.CrouchPressed)crouchWanted=!crouchWanted;
            // Correr lo levanta; caer derribado o una acción de cuerpo completo también.
            if(!free || (input.Run && input.Move.sqrMagnitude>.001f))crouchWanted=false;
            if(!Crouched && CrouchBlend<=0f)standingHeight=controller.height; // la altura de pie la fija el personaje elegido
            if(crouchWanted)Crouched=true;else if(Crouched && HasHeadroom())Crouched=false;
            CrouchBlend=Mathf.MoveTowards(CrouchBlend,Crouched?1f:0f,Time.deltaTime/CrouchSeconds);
            float height=Mathf.Lerp(standingHeight,standingHeight*CrouchRatio,Mathf.SmoothStep(0f,1f,CrouchBlend));
            if(Mathf.Abs(height-controller.height)<.0005f)return;
            // Los pies no se mueven: la cápsula crece o se encoge desde el piso.
            controller.height=height;controller.center=new Vector3(0,height*.5f,0);
        }
        // ¿Entra la cápsula de pie? Prueba solo la parte que le falta arriba.
        private bool HasHeadroom()
        {
            float r=controller.radius*.95f;
            Vector3 low=transform.position+Vector3.up*Mathf.Max(r,controller.height-r);
            Vector3 high=transform.position+Vector3.up*(standingHeight-r);
            return !Physics.CheckCapsule(low,high,r,WorldMask,QueryTriggerInteraction.Ignore);
        }
        private void Publish(float speed){Speed=speed;SpeedChanged?.Invoke(speed);}
    }
}
