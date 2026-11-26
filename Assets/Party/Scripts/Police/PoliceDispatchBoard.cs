using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Police
{
    // Muestra el canal de llamadas que ya consume la central, sin duplicar el envío de patrullas.
    public sealed class PoliceDispatchBoard : MonoBehaviour
    {
        [SerializeField] private CrimeReportChannel calls;
        [SerializeField] private PoliceResponseChannel responses;
        [SerializeField] private TextMesh display;
        [SerializeField] private Vector2 screenSize;
        [SerializeField] private Transform[] places;
        [SerializeField] private string[] names;
        private string location, source;
        private int[] incidents;
        private float[] nextCount;
        private int priority = -1;
        private MaterialPropertyBlock atlas;

        private void Awake()
        {
            incidents = new int[places.Length];
            nextCount = new float[places.Length];
            atlas = new MaterialPropertyBlock();
        }

        public void Configure(CrimeReportChannel callChannel, PoliceResponseChannel responseChannel,
            TextMesh text, Vector2 size, Transform[] locations, string[] labels)
        {
            calls = callChannel;
            responses = responseChannel;
            display = text;
            screenSize = size;
            places = locations;
            names = labels;
            Show("CENTRAL DE LLAMADAS\nEn espera de avisos");
        }

        private void OnEnable()
        {
            if (calls != null) calls.Raised += Receive;
            if (responses != null) responses.Raised += UpdateResponse;
            Font.textureRebuilt += BindAtlas;
            if (display != null)
            {
                display.font.RequestCharactersInTexture(display.text, display.fontSize);
                BindAtlas(display.font);
            }
        }

        private void OnDisable()
        {
            if (calls != null) calls.Raised -= Receive;
            if (responses != null) responses.Raised -= UpdateResponse;
            Font.textureRebuilt -= BindAtlas;
        }

        private void BindAtlas(Font font)
        {
            if (display == null || display.font != font || atlas == null) return;
            Texture texture = font.material.mainTexture;
            if (texture == null) return;
            var renderer = display.GetComponent<MeshRenderer>();
            renderer.GetPropertyBlock(atlas);
            atlas.SetTexture("_MainTex", texture);
            renderer.SetPropertyBlock(atlas);
            renderer.enabled = true;
        }

        private void Receive(CrimeReport call)
        {
            float distance = 40f * 40f;
            int nearest = -1;
            location = $"Sector {Mathf.RoundToInt(call.Position.x)} / {Mathf.RoundToInt(call.Position.z)}";
            for (int i = 0; i < places.Length; i++)
            {
                if (places[i] == null) continue;
                var offset = places[i].position - call.Position;
                offset.y = 0f;
                if (offset.sqrMagnitude >= distance) continue;
                distance = offset.sqrMagnitude;
                nearest = i;
                location = names[i];
            }
            if (nearest >= 0 && Time.time >= nextCount[nearest])
            {
                nextCount[nearest] = Time.time + 8f;
                incidents[nearest]++;
                if (priority < 0 || incidents[nearest] >= incidents[priority]) priority = nearest;
            }
            source = call.Source switch
            {
                CrimeReportSource.Camera => "Cámara de seguridad",
                CrimeReportSource.Guard => "Radio de seguridad",
                _ => "Llamada de un testigo",
            };
            Refresh("Aviso recibido");
        }

        private void UpdateResponse(PoliceResponse response)
        {
            if (string.IsNullOrEmpty(location)) return;
            Refresh(response.Phase switch
            {
                PoliceResponsePhase.OnTheWay => $"Patrulla en camino · {response.SecondsToArrive} s",
                PoliceResponsePhase.OnScene => "Patrulla en el lugar",
                _ => "Patrulla retirada",
            });
        }

        private void Refresh(string status)
        {
            if (display == null) return;
            string focus = priority >= 0 ? $"\nVigilar · {names[priority]}" : "";
            Show($"{location}\n{source}\n{status}{focus}");
        }

        private void Show(string message)
        {
            display.characterSize = .14f;
            display.text = message;
            Vector3 size = display.GetComponent<MeshRenderer>().localBounds.size;
            float fit = Mathf.Min(1f, screenSize.x / Mathf.Max(.01f, size.x), screenSize.y / Mathf.Max(.01f, size.y));
            display.characterSize *= fit;
        }
    }
}
