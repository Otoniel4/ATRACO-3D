using System;
using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.Player.Items;
namespace Alarma.City.Playtest
{
    // Cambia solo la presentación del jugador de revisión; no sustituye su controlador al cambiar de rol.
    // También da los huesos para sostener objetos: pecho, brazos y palmas (Grip_R6 en la derecha; la izquierda se crea).
    public sealed class ReviewCharacterView:MonoBehaviour,ICharacterRig,ICharacterAnimator
    {
        [SerializeField] private GameObject[] models=Array.Empty<GameObject>();
        [SerializeField] private GameObject primaryAppearance;
        [SerializeField] private GameObject[] roleAppearances = Array.Empty<GameObject>();
        [SerializeField] private float primaryWalkSpeed;
        [SerializeField] private float primarySprintSpeed;
        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewPlayerMotor motor;
        private static readonly int SpeedId=Animator.StringToHash("Speed");
        private GameObject visual;private Animator animator;
        private ReviewHumanoidVisual primaryVisual;
        public Animator CurrentAnimator=>animator;
        Animator ICharacterAnimator.Animator=>animator; // clips de uso de objetos (ItemActionAnimator)
        public PedestrianReach CurrentReach{get;private set;}
        public Transform Root=>transform;
        public Transform Chest{get;private set;}
        public Transform Spine{get;private set;}
        public Transform RightUpperArm{get;private set;}
        public Transform RightLowerArm{get;private set;}
        public Transform RightPalm{get;private set;}
        public Transform LeftUpperArm{get;private set;}
        public Transform LeftLowerArm{get;private set;}
        public Transform LeftPalm{get;private set;}
        public bool HandsBusy => motor != null && motor.DoorHandBusy;
        public event Action RigChanged;
        public int Role{get;private set;}
        public void Configure(ReviewInput controls,ReviewPlayerMotor movement,GameObject[] variants){input=controls;motor=movement;models=variants;}
        public void UsePrimaryAppearance(GameObject appearance, float walkSpeed, float sprintSpeed)
        {
            primaryAppearance = appearance;
            primaryWalkSpeed = walkSpeed;
            primarySprintSpeed = sprintSpeed;
        }
        public void UseRoleAppearances(GameObject[] appearances, float walkSpeed, float sprintSpeed)
        {
            roleAppearances = appearances;
            primaryWalkSpeed = walkSpeed;
            primarySprintSpeed = sprintSpeed;
        }
        private void Start(){SelectRole(0);if(motor!=null)motor.SpeedChanged+=Animate;}
        private void Update(){if(input!=null && input.RolePressed>=0)SelectRole(input.RolePressed);}
        public bool HasRole(int index) => index >= 0 && index < models.Length && models[index] != null;
        public void SelectRole(int index)
        {
            if (!HasRole(index)) return;
            Role = index;
            bool fromCast = index < roleAppearances.Length;
            var appearance = fromCast ? roleAppearances[index] : index == 0 ? primaryAppearance : null;
            if (visual != null)
            {
                visual.SetActive(false);
                Destroy(visual);
            }

            if (appearance != null)
            {
                // El FBX de animación conserva sus ejes y escala de importación.
                // El cuerpo visible comparte el espacio del jugador con ese FBX, sin heredar su transformación.
                visual = new GameObject(models[index].name + "_Rol");
                visual.transform.SetParent(transform, false);
                Instantiate(models[index], visual.transform, false);
            }
            else
            {
                visual = Instantiate(models[index], transform, false);
                visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            animator = visual.GetComponentInChildren<Animator>();
            CurrentReach = visual.GetComponentInChildren<PedestrianReach>();
            primaryVisual = appearance != null ? AttachAppearance(appearance) : null;
            if (motor != null)
                motor.UseAppearanceSpeeds(primaryVisual != null ? primaryWalkSpeed : 0f, primaryVisual != null ? primarySprintSpeed : 0f);
            SetLayer(visual.transform,30);
            if(animator!=null){animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.Rebind();animator.Update(0);}
            primaryVisual?.CopyPose();
            Bounds bounds=new Bounds(transform.position,Vector3.zero);bool found=false;
            foreach(var r in visual.GetComponentsInChildren<Renderer>())if(r.enabled){if(!found){bounds=r.bounds;found=true;}else bounds.Encapsulate(r.bounds);}
            var capsule=GetComponent<CharacterController>();if(found && capsule!=null){capsule.height=Mathf.Clamp(bounds.size.y,1.5f,2.1f);capsule.center=new Vector3(0,capsule.height*.5f,0);capsule.radius=index==3?.31f:.24f;}
            FindRig(primaryVisual != null ? primaryVisual.transform : visual.transform);
            if (primaryVisual != null)
            {
                CurrentReach = primaryVisual.gameObject.AddComponent<PedestrianReach>();
                CurrentReach.Configure(RightPalm);
                Debug.Log($"[Personaje principal] F{index + 1}: {appearance.name} cargado.", this);
            }
            RigChanged?.Invoke();
        }
        private ReviewHumanoidVisual AttachAppearance(GameObject appearance)
        {
            var model = Instantiate(appearance, visual.transform, false);
            var adapter = model.AddComponent<ReviewHumanoidVisual>();
            if (!adapter.Bind(animator, model.GetComponentInChildren<Animator>(), motor))
            {
                model.SetActive(false);
                Destroy(model);
                Debug.LogError($"[Personaje principal] No se pudo enlazar {appearance.name}.", this);
                return null;
            }
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                if (!renderer.transform.IsChildOf(model.transform)) renderer.enabled = false;
            if (CurrentReach != null) CurrentReach.enabled = false;
            return adapter;
        }
        private void FindRig(Transform rig)
        {
            Transform bone(HumanBodyBones b)=>RigBones.Find(rig,b);
            Spine=bone(HumanBodyBones.Spine);Chest=bone(HumanBodyBones.Chest)??Spine;RightUpperArm=bone(HumanBodyBones.RightUpperArm);RightLowerArm=bone(HumanBodyBones.RightLowerArm);
            LeftUpperArm=bone(HumanBodyBones.LeftUpperArm);LeftLowerArm=bone(HumanBodyBones.LeftLowerArm);
            RightPalm=null;foreach(var t in rig.GetComponentsInChildren<Transform>(true))if(t.name.StartsWith("Grip_R6_",StringComparison.Ordinal)){RightPalm=t;break;}
            if (RightPalm == null && rig != visual.transform)
                RightPalm = CreatePalm("Palma_R", bone(HumanBodyBones.RightHand), RightLowerArm);
            // Palma izquierda como la derecha del elenco: 6 cm más allá de la muñeca siguiendo el antebrazo y 2 cm abajo.
            LeftPalm=CreatePalm("Palma_L", bone(HumanBodyBones.LeftHand), LeftLowerArm);
        }
        private static Transform CreatePalm(string label, Transform wrist, Transform forearm)
        {
            if (wrist == null || forearm == null) return null;
            var palm = new GameObject(label).transform;
            palm.SetParent(wrist, false);
            palm.gameObject.layer = wrist.gameObject.layer;
            palm.position = wrist.position + (wrist.position - forearm.position).normalized * .06f - Vector3.up * .02f;
            return palm;
        }
        private static void SetLayer(Transform item,int layer){item.gameObject.layer=layer;foreach(Transform child in item)SetLayer(child,layer);}
        private void Animate(float speed)
        {
            // Amortiguar el parámetro mezcla caminar y correr sin cortes de un fotograma a otro.
            primaryVisual?.Animate(speed);
            if (animator == null) return;
            if (speed <= .08f) animator.SetFloat(SpeedId, 0f);
            else animator.SetFloat(SpeedId, speed, .1f, Time.deltaTime);
            animator.SetFloat("WalkRate", Mathf.Clamp(speed, 0, 4));
            animator.SetBool("Browse", false);
            animator.SetBool("Pay", false);
            animator.SetBool("Carry", false);
        }
        private void OnDestroy(){if(motor!=null)motor.SpeedChanged-=Animate;}
    }
}
