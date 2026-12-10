using UnityEngine;
using UnityEngine.UI;
using Alarma.Player.Items;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Mira en el centro de la pantalla: solo aparece al apuntar con clic derecho (a la cadera no hay mira). Su abertura
    // muestra la dispersión real del arma (ItemUser.Spread): se cierra al quedarse quieto y apuntado.
    public sealed class CrosshairView : MonoBehaviour
    {
        [SerializeField] private ItemUser user;
        private RectTransform[] arms;
        private Image dot;
        private GameObject root;
        private float gap = 24f, shown;
        // Píxeles de separación por grado de dispersión, y la mínima con el arma bien apuntada.
        private const float PixelsPerDegree = 4.5f, MinGap = 6f;

        public void Configure(ItemUser itemUser) => user = itemUser;

        private void Start()
        {
            if (user == null) { enabled = false; return; }
            var canvas = MapUi.Canvas("Mira", transform, 36);
            root = canvas.gameObject;
            dot = MapUi.Panel("Punto", canvas.transform, Color.white);
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(.5f, .5f);
            dot.rectTransform.sizeDelta = new Vector2(5, 5);
            arms = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                var arm = MapUi.Panel("Brazo", canvas.transform, Color.white).rectTransform;
                arm.anchorMin = arm.anchorMax = new Vector2(.5f, .5f);
                arm.sizeDelta = i < 2 ? new Vector2(3, 14) : new Vector2(14, 3);
                arm.GetComponent<Image>().sprite = null; // brazos rectos y nítidos, sin esquinas redondeadas
                arm.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .6f);
                arms[i] = arm;
            }
        }

        private void Update()
        {
            if (root == null) return;
            // Solo apuntando: aparece con el peso de la puntería y se va al soltar el clic derecho.
            float aim = user.HoldingFirearm ? user.AimWeight : 0f;
            shown = Mathf.MoveTowards(shown, aim > .05f ? 1f : 0f, Time.deltaTime * 8f);
            gap = Mathf.Lerp(gap, MinGap + user.Spread * PixelsPerDegree, 1f - Mathf.Exp(-12f * Time.deltaTime));
            dot.color = new Color(1, 1, 1, .9f * aim * shown);
            Vector2[] places = { new Vector2(0, gap), new Vector2(0, -gap), new Vector2(gap, 0), new Vector2(-gap, 0) };
            float alpha = .95f * aim * shown;
            for (int i = 0; i < 4; i++)
            {
                arms[i].anchoredPosition = places[i];
                arms[i].GetComponent<Image>().color = new Color(1, 1, 1, alpha);
            }
        }
    }
}
