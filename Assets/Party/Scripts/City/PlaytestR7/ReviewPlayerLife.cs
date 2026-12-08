using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Alarma.Economy;
using Alarma.Heist.Loot;
using Alarma.Player.Health;
using Alarma.Player.Items;
namespace Alarma.City.Playtest
{
    // Lo que le pasa al cuerpo del jugador de prueba según su vida (PlayerHealth):
    // - Derribado: no camina ni usa objetos y cae con el clip de caída de su personaje.
    // - Arrestado: el juego pasa a cámara lenta mientras la pantalla anuncia el arresto (ArrestScreen). Con la pantalla en
    //   negro (Imprison) la policía se queda con el botín, la banda paga la fianza con lo que tenga (sin deudas), el jugador se levanta dentro de la celda de la comisaría y el
    //   tiempo vuelve a la normalidad; en la celda puede caminar pero no usar objetos.
    // - Libre tras el arresto: sale por la puerta de la comisaría (sin comisaría configurada, al escondite).
    // El clip se reproduce por encima del Animator (Playables) y al terminar el Animator sigue como estaba.
    public sealed class ReviewPlayerLife:MonoBehaviour
    {
        private const float ArrestSlowMotion=.35f;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private ItemUser items;
        [SerializeField] private ReviewCharacterView character;
        [SerializeField,Tooltip("Clip de caída de cada rol, en el mismo orden que los modelos.")] private AnimationClip[] downClips=System.Array.Empty<AnimationClip>();
        [SerializeField] private Vector3 respawn;
        [SerializeField,Tooltip("Dentro de la celda: dónde queda el arrestado y hacia dónde mira.")] private Pose cell;
        [SerializeField,Tooltip("Afuera de la comisaría: dónde aparece al quedar libre.")] private Vector3 jailExit;
        [SerializeField] private bool hasJail;
        [SerializeField,Tooltip("Reja de la celda: queda con llave mientras está preso.")] private ReviewSlidingDoor cellDoor;
        [SerializeField] private LootBag loot;
        [SerializeField,Tooltip("Cuenta de la banda que paga la fianza.")] private BandEconomy band;
        [SerializeField] private int bail;
        private PlayableGraph graph;private AnimationClipPlayable falling;private float fallLength;
        private bool slowed;
        public void Configure(PlayerHealth playerHealth,ReviewPlayerMotor body,ItemUser itemUser,ReviewCharacterView view,AnimationClip[] clips,Vector3 respawnPoint)
        {health=playerHealth;motor=body;items=itemUser;character=view;downClips=clips;respawn=respawnPoint;}
        // Celda de la comisaría, salida y bolsa que se decomisa al arrestarlo.
        public void UseJail(Pose cellPose,ReviewSlidingDoor gate,Vector3 exit,LootBag bag){cell=cellPose;cellDoor=gate;jailExit=exit;loot=bag;hasJail=true;}
        // La fianza se cobra de la cuenta de la banda, hasta lo que haya.
        public void UseBand(BandEconomy economy,int bailAmount){band=economy;bail=bailAmount;}
        private void OnEnable(){if(health!=null)health.StateChanged+=OnState;if(character!=null)character.RigChanged+=StopFall;}
        private void OnDisable(){if(health!=null)health.StateChanged-=OnState;if(character!=null)character.RigChanged-=StopFall;StopFall();NormalTime();}
        private void OnState(LifeState previous,LifeState next)
        {
            bool free=next==LifeState.Alive;
            if(motor!=null)motor.Blocked=!free;
            if(items!=null)items.enabled=free;
            if(next==LifeState.Downed)Fall();
            if(next==LifeState.Arrested){Time.timeScale=ArrestSlowMotion;slowed=true;}
            if(!free)return;
            StopFall();
            NormalTime();
            if(previous!=LifeState.Arrested)return;
            if(cellDoor!=null)cellDoor.Locked=false;
            if(motor!=null)motor.Teleport(hasJail?jailExit:respawn);
        }
        // Pantalla en negro tras el arresto: fianza, a la celda de pie y tiempo normal.
        public void Imprison()
        {
            if(health==null || health.State!=LifeState.Arrested)return;
            if(loot!=null)loot.Confiscate();
            if(band!=null && band.Account!=null){band.Account.PayUpTo(bail);band.SaveNow();}
            health.BeginSentence();
            StopFall();
            NormalTime();
            if(!hasJail || motor==null)return;
            if(cellDoor!=null)cellDoor.Locked=true;
            motor.Teleport(cell.position);
            transform.rotation=cell.rotation;
            motor.Blocked=false;
        }
        private void NormalTime(){if(!slowed)return;Time.timeScale=1f;slowed=false;}
        private void Fall()
        {
            StopFall();
            var animator=character!=null?character.CurrentAnimator:null;
            var clip=character!=null && character.Role<downClips.Length?downClips[character.Role]:null;
            if(animator==null || clip==null)return;
            falling=AnimationPlayableUtilities.PlayClip(animator,clip,out graph);fallLength=clip.length;
        }
        // Al llegar al final se queda en el último cuadro (tendido), aunque el clip esté importado en bucle.
        private void Update(){if(graph.IsValid() && falling.GetSpeed()>0 && falling.GetTime()>=fallLength-.04f)falling.SetSpeed(0);}
        private void StopFall(){if(graph.IsValid())graph.Destroy();}
    }
}
