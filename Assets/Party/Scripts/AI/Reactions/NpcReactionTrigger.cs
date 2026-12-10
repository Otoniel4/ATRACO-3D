using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.AI.CityLife;

namespace Alarma.AI.Reactions
{
    // En cada civil de la población (peatones, clientes y personal): oye los disparos y nota cuando le apuntan, le
    // disparan o le dan con el táser. Al primer motivo lo reemplaza en el mismo lugar, con la misma pose, por su doble
    // de reacción (NpcReactions) y le pasa el motivo. La población sigue con su lógica sin cambios: el civil original
    // queda oculto hasta que ella lo recicle, y el doble no desaparece a mitad de la reacción. Mientras el doble exista
    // (huyendo o como cadáver) el original sigue reservado (IReplacedBody): después la población lo hace aparecer en
    // otra acera, de pie y con su pose normal, porque el original nunca cayó; el que cayó fue el doble.
    public sealed class NpcReactionTrigger : MonoBehaviour, IIntimidatable, IDamageable, IStrikeable, IItemTarget, IReplacedBody, IVigilant, IRestockable, IDescribable, IProvokable
    {
        [SerializeField] private NpcReactions doublePrefab;
        [SerializeField] private NoiseChannel noise;
        [SerializeField, Tooltip("Cuerpo animado del civil (de ahí se copia la pose).")] private Transform visual;
        [SerializeField, Tooltip("Aviso de que el personal quedó encañonado (botón de pánico del banco).")] private IntimidationChannel intimidations;
        private NpcReactions spawned;

        public bool Replaced => spawned != null; // el doble destruido cuenta como null
        // El personal tranquilo en su puesto ve lo que pasa en su mostrador; al asustarse lo reemplaza su doble y deja de vigilar.
        public bool Watching => isActiveAndEnabled && GetComponent<IShopWorker>() != null;

        // Solo el personal del local vuelve a su puesto; los clientes los recicla la población.
        public bool NeedsRestock => !gameObject.activeSelf && GetComponent<IShopWorker>() != null;

        // Vuelve a su puesto, de pie y tranquilo; su doble (asustado o caído) desaparece.
        public void Restock()
        {
            if (spawned != null) Destroy(spawned.gameObject);
            spawned = null;
            gameObject.SetActive(true);
        }

        public void Configure(NpcReactions reactionDouble, NoiseChannel channel, Transform body)
        {
            doublePrefab = reactionDouble; noise = channel; visual = body;
        }

        private void OnEnable() { spawned = null; if (noise != null) noise.Raised += OnNoise; }
        private void OnDisable() { if (noise != null) noise.Raised -= OnNoise; }

        private void OnNoise(NoiseEvent sound)
        {
            float radius = NoiseReach.RadiusAt(sound, transform.position); // con una pared en medio llega menos o nada
            if ((sound.Position - transform.position).sqrMagnitude <= radius * radius) Swap()?.Hear(sound);
        }

        public void UseIntimidations(IntimidationChannel channel) => intimidations = channel;

        public void BeginIntimidation(GameObject instigator)
        {
            bool staff = GetComponent<IShopWorker>() != null;
            var reaction = Swap();
            if (reaction == null) return;
            reaction.BeginIntimidation(instigator);
            if (staff && intimidations != null) intimidations.Raise(reaction.gameObject, instigator);
        }
        // Quien apuntaba sigue teniendo a este civil como objetivo aunque ya lo reemplazó su doble: se lo avisa al doble.
        public void EndIntimidation(GameObject instigator) { if (spawned != null) spawned.EndIntimidation(instigator); }
        public void TakeDamage(float amount, GameObject instigator) => Swap()?.TakeDamage(amount, instigator);
        public void Strike(float force, GameObject attacker, Vector3 point) => Swap()?.Strike(force, attacker, point);
        public void Provoke(GameObject instigator) => Swap()?.Provoke(instigator);
        public string DescribeTitle => "Persona";

        public string Describe(GameObject viewer) => CivilianText.For(null, false);

        public bool Accepts(string itemId) => itemId == "taser" || itemId == "aturdidora";
        public string UseItem(string itemId, GameObject user) { var reaction = Swap(); return reaction != null ? reaction.UseItem(itemId, user) : ""; }

        private NpcReactions Swap()
        {
            if (doublePrefab == null || !isActiveAndEnabled) return null;
            var reaction = Instantiate(doublePrefab, transform.position, transform.rotation);
            reaction.name = doublePrefab.name + " (reacción)";
            if (visual != null) reaction.CopyPose(visual);
            // El personal está en su puesto: no corre, se agacha ahí mismo.
            if (GetComponent<IShopWorker>() != null) reaction.MarkStaff();
            gameObject.SetActive(false);
            spawned = reaction;
            return reaction;
        }
    }
}
