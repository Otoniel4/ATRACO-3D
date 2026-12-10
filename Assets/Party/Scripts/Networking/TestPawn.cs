using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Alarma.Networking
{
    // Jugador de prueba de Task 02: una cápsula que solo mueve su dueño (WASD) y que se replica a los demás con
    // NetworkTransform en modo dueño. El color sale del número de cliente, igual en todas las máquinas.
    public sealed class TestPawn : NetworkBehaviour
    {
        private static readonly Color[] Colors = { new Color(.95f, .55f, .15f), new Color(.2f, .6f, .95f), new Color(.35f, .8f, .35f), new Color(.85f, .3f, .7f) };
        [SerializeField, Min(0f)] private float speed = 4f;
        [SerializeField] private Renderer body;

        public override void OnNetworkSpawn()
        {
            if (body != null) body.material.color = Colors[(int)(OwnerClientId % (ulong)Colors.Length)];
            // Cada uno aparece a un costado del anterior para no encimarse.
            if (IsOwner) transform.position = new Vector3((int)OwnerClientId * 2f - 3f, 1f, 0f);
        }

        private void Update()
        {
            if (!IsOwner || !IsSpawned || Keyboard.current == null) return;
            var k = Keyboard.current;
            var move = new Vector3((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), 0f, (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            if (move.sqrMagnitude > 1f) move.Normalize();
            transform.position += move * (speed * Time.deltaTime);
        }
    }
}
