using UnityEngine;
using UnityEngine.UI;
using Alarma.Player.Items;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Balas abajo a la derecha, solo con un arma en la mano: las del cargador en grande, la reserva al lado y una fila de
    // balas que se apagan al disparar. Con el cargador vacío avisa «R · Recargar» en rojo; recargando, una barra de
    // avance. Solo lee a ItemUser.
    public sealed class AmmoView : MonoBehaviour
    {
        private const float Right = 40f, Bottom = 40f, Width = 260f, BulletWidth = 7f, BulletGap = 4f;
        private static readonly Color Lit = new Color32(255, 225, 164, 255), Spent = new Color(1f, 1f, 1f, .15f), Empty = new Color32(235, 76, 64, 255);
        [SerializeField] private ItemUser user;
        private GameObject root;
        private Text loadedText, reserveText, hint;
        private RectTransform bulletRow, progress;
        private Image[] bullets = new Image[0];

        public void Configure(ItemUser itemUser) => user = itemUser;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Balas", transform, 35);
            var corner = new Vector2(1, 0);
            var box = MapUi.Rect("Balas", canvas.transform);
            root = box.gameObject;
            MapUi.Place(box, corner, corner, new Vector2(-Right - Width, Bottom), new Vector2(-Right, Bottom + 92));
            loadedText = MapUi.Label("Cargador", box, "", 54, MapUi.Paper, TextAnchor.LowerRight);
            loadedText.fontStyle = FontStyle.Bold;
            loadedText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .8f);
            MapUi.Place(loadedText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 18), new Vector2(-82, 0));
            reserveText = MapUi.Label("Reserva", box, "", 24, MapUi.Muted, TextAnchor.LowerLeft);
            reserveText.fontStyle = FontStyle.Bold;
            MapUi.Place(reserveText.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-76, 26), Vector2.zero);
            bulletRow = MapUi.Rect("Fila", box);
            MapUi.Place(bulletRow, Vector2.zero, new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 14));
            var bar = MapUi.Panel("Recarga", box, new Color(0f, 0f, 0f, .5f)).rectTransform;
            MapUi.Place(bar, Vector2.zero, new Vector2(1, 0), new Vector2(0, -10), new Vector2(0, -4));
            progress = MapUi.Panel("Avance", bar, Lit).rectTransform;
            MapUi.Place(progress, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            hint = MapUi.Label("Aviso", box, "", 18, Empty, TextAnchor.UpperRight);
            hint.fontStyle = FontStyle.Bold;
            MapUi.Place(hint.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(0, 0), new Vector2(0, 26));
            root.SetActive(false);
        }

        private void Update()
        {
            bool armed = user != null && user.TryGetHeldRounds(out _, out _, out _);
            if (root.activeSelf != armed) root.SetActive(armed);
            if (!armed) return;
            user.TryGetHeldRounds(out int loaded, out int reserve, out int magazine);
            loadedText.text = loaded.ToString();
            loadedText.color = loaded == 0 ? Empty : MapUi.Paper;
            reserveText.text = "/ " + reserve;
            Bullets(loaded, magazine);
            bool reloading = user.Reloading;
            progress.parent.gameObject.SetActive(reloading);
            progress.anchorMax = new Vector2(user.ReloadProgress, 1f);
            hint.color = Empty;
            hint.text = reloading ? "RECARGANDO…" : loaded == 0 ? (reserve > 0 ? "R · RECARGAR" : "SIN BALAS") : loaded <= magazine / 4 && reserve > 0 ? "R · RECARGAR" : "";
            if (reloading) hint.color = Lit;
        }

        // Una marca por bala del cargador, de derecha a izquierda; las gastadas quedan apagadas.
        private void Bullets(int loaded, int magazine)
        {
            if (bullets.Length != magazine)
            {
                foreach (var old in bullets) Destroy(old.gameObject);
                bullets = new Image[magazine];
                for (int i = 0; i < magazine; i++)
                {
                    bullets[i] = MapUi.Panel("Bala", bulletRow, Lit);
                    float x = -(i * (BulletWidth + BulletGap));
                    MapUi.Place(bullets[i].rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(x - BulletWidth, 0), new Vector2(x, 0));
                }
            }
            for (int i = 0; i < bullets.Length; i++) bullets[i].color = i < loaded ? Lit : Spent;
        }
    }
}
