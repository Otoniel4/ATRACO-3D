using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Player.Items
{
    // Animación de recarga de un arma con cargador, en tiempo normalizado 0–1:
    // inclina el arma de costado y el cargador vacío baja por la empuñadura y cae al piso; la mano izquierda suelta el
    // arma, baja a la cintura, saca un cargador nuevo, lo sube hasta la empuñadura y lo empuja adentro; al final toma la
    // corredera, tira de ella atrás y la suelta, y vuelve al agarre de apoyo. Mueve las piezas «Magazine» y «Slide» del
    // modelo si las tiene (build_weapons.py); sin cargador, solo inclina el arma y la mano tira de la corredera.
    internal sealed class ReloadMotion
    {
        private const float DropAt = .18f, InsertFrom = .48f, InsertTo = .64f, RackFrom = .74f, RackTo = .93f;
        private const float GrabAt = .29f; // la mano llega a la cintura y toma el cargador nuevo
        private const float MagazineTravel = .12f, SlideTravel = .035f, DroppedSeconds = 6f, PalmBelow = .025f;
        private readonly ItemActionContext context;
        private readonly Transform magazine, slide;
        private readonly Renderer[] magazineLooks;
        private readonly Transform fresh; // el cargador nuevo en la mano izquierda
        private readonly Vector3[] magazineCorners, slideCorners; // esquinas en el espacio del modelo, en reposo
        private bool dropped;

        public ReloadMotion(ItemActionContext actionContext)
        {
            context = actionContext;
            magazine = context.Part("Magazine");
            slide = context.Part("Slide");
            magazineLooks = magazine != null ? magazine.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
            if (magazine != null) context.Rest(magazine);
            if (slide != null) context.Rest(slide);
            magazineCorners = Corners(magazine);
            slideCorners = Corners(slide);
            if (magazine != null) fresh = FreshMagazine();
        }

        // Pose del arma y de la mano izquierda (se suma a la de sostener) y movimiento de las piezas.
        public ActionPose Step(float t)
        {
            // «Espacio de trabajo» de los instructores de tiro: el arma sube desde la cadera hasta frente al pecho, cerca del
            // cuerpo y a la altura donde se ve sin bajar la cabeza, con el cañón algo arriba y la culata girada hacia la mano
            // izquierda para que el cargador entre derecho. Al final vuelve a la postura de sostener.
            float up = Ease(0f, .14f, t) * (1f - Ease(.88f, 1f, t));
            float rack = Mathf.Sin(Mathf.Clamp01((t - RackFrom) / (RackTo - RackFrom)) * Mathf.PI);
            float push = Ease(.42f, .5f, t) * (1f - Ease(.68f, .76f, t));
            float kick = push * Mathf.Sin(Mathf.Clamp01((t - InsertTo + .04f) / .08f) * Mathf.PI); // la palma encaja el cargador
            float out01 = MagazineOut(t);
            MoveParts(t, out01, rack);
            var pose = new ActionPose
            {
                Offset = new Vector3(-.05f, .17f, -.06f) * up + new Vector3(0f, .015f * kick, .03f * rack),
                Euler = new Vector3(-24f, 0f, -25f) * up,
                Lean = new Vector3(4f, 0f, 0f) * up,
            };
            if (magazine == null)
            {
                pose.LeftHand = Mathf.Max(push, rack);
                return pose;
            }
            // La mano izquierda trabaja toda la recarga: cintura, empuñadura, corredera y vuelta al apoyo.
            pose.LeftHand = Ease(0f, .1f, t) * (1f - Ease(.95f, 1f, t));
            pose.Pouch = Ease(.14f, GrabAt, t) * (1f - Ease(.33f, .46f, t));
            pose.LeftOnItemWeight = Ease(.18f, .3f, t) * (1f - Ease(.93f, 1f, t));
            pose.LeftOnItem = LeftPoint(t, out01, rack);
            bool holding = t >= GrabAt && t < InsertFrom;
            fresh.gameObject.SetActive(holding);
            pose.LeftHeld = holding ? fresh : null;
            return pose;
        }

        // Cuánto salió el cargador (0 adentro, 1 afuera): sale, queda afuera (es el nuevo que trae la mano) y entra.
        private static float MagazineOut(float t)
            => t < DropAt ? Ease(.1f, DropAt, t) : t < InsertFrom ? 1f : 1f - Ease(InsertFrom, InsertTo, t);

        // Dónde va la palma izquierda, en el espacio del modelo: debajo del cargador mientras lo empuja y después atrás
        // de la corredera, siguiéndola cuando tira de ella.
        private Vector3 LeftPoint(float t, float out01, float rack)
        {
            Vector3 down = ModelDown(), back = -ModelForward();
            Vector3 bottom = Farthest(magazineCorners, down) + down * (MagazineTravel * out01 + PalmBelow);
            if (slideCorners.Length == 0) return bottom;
            Vector3 rear = Farthest(slideCorners, back) - back * .012f - down * .01f;
            Vector3 grip = rear + back * (SlideTravel * rack);
            return Vector3.Lerp(bottom, grip, Ease(InsertTo, RackFrom, t));
        }

        private void MoveParts(float t, float out01, float rack)
        {
            if (magazine != null)
            {
                var rest = context.Rest(magazine);
                magazine.localPosition = rest.position + magazine.parent.InverseTransformDirection(GripDown()) * (MagazineTravel * out01);
                if (t >= DropAt && !dropped) { dropped = true; DropCopy(); }
                bool visible = t < DropAt || t >= InsertFrom;
                foreach (var look in magazineLooks) look.enabled = visible;
            }
            if (slide != null)
            {
                var rest = context.Rest(slide);
                slide.localPosition = rest.position + slide.parent.InverseTransformDirection(-context.Forward) * (SlideTravel * rack);
            }
        }

        // Hacia dónde sale el cargador: de la corredera (arriba) a la base de la empuñadura.
        private Vector3 GripDown()
        {
            if (slide == null) return -context.Model.up;
            Vector3 from = slide.parent.TransformPoint(context.Rest(slide).position);
            Vector3 to = magazine.parent.TransformPoint(context.Rest(magazine).position);
            Vector3 along = Vector3.ProjectOnPlane(to - from, context.Forward);
            return along.sqrMagnitude > 1e-6f ? along.normalized : -context.Model.up;
        }

        private Vector3 ModelDown() => context.Model.InverseTransformDirection(GripDown()).normalized;
        private Vector3 ModelForward() => context.Model.InverseTransformDirection(context.Forward).normalized;

        // Punto de la pieza más lejano en esa dirección, en el centro de la cara (espacio del modelo).
        private static Vector3 Farthest(Vector3[] corners, Vector3 direction)
        {
            Vector3 center = Vector3.zero;
            float reach = float.NegativeInfinity;
            foreach (var corner in corners) { center += corner; reach = Mathf.Max(reach, Vector3.Dot(corner, direction)); }
            center /= corners.Length;
            return center + direction * (reach - Vector3.Dot(center, direction));
        }

        // Esquinas de las mallas de una pieza en el espacio del modelo (pieza en reposo).
        private Vector3[] Corners(Transform part)
        {
            if (part == null) return System.Array.Empty<Vector3>();
            var corners = new List<Vector3>();
            foreach (var filter in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var bounds = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                    corners.Add(context.Model.InverseTransformPoint(filter.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)))));
            }
            return corners.ToArray();
        }

        // Copia del cargador que la mano izquierda trae de la cintura. Cuelga del arma para conservar su orientación;
        // HeldItemView la pone en la palma.
        private Transform FreshMagazine()
        {
            var copy = Object.Instantiate(magazine.gameObject, magazine.parent, false);
            copy.name = "Cargador nuevo";
            var rest = context.Rest(magazine);
            copy.transform.SetLocalPositionAndRotation(rest.position, rest.rotation);
            foreach (var look in copy.GetComponentsInChildren<Renderer>(true)) look.enabled = true;
            copy.SetActive(false);
            return copy.transform;
        }

        // El cargador vacío cae al piso con física y desaparece después de un rato.
        private void DropCopy()
        {
            var copy = Object.Instantiate(magazine.gameObject, magazine.position, magazine.rotation);
            copy.name = "Cargador vacío";
            copy.transform.localScale = magazine.lossyScale;
            foreach (var look in copy.GetComponentsInChildren<Renderer>(true)) look.enabled = true;
            copy.AddComponent<BoxCollider>();
            var body = copy.AddComponent<Rigidbody>();
            body.mass = .15f;
            body.linearVelocity = GripDown() * .8f;
            body.angularVelocity = Random.insideUnitSphere * 6f;
            Object.Destroy(copy, DroppedSeconds);
        }

        // Al terminar o cortarse: piezas en su lugar, el cargador a la vista y sin copia en la mano.
        public void Release()
        {
            if (magazine != null) { magazine.localPosition = context.Rest(magazine).position; foreach (var look in magazineLooks) look.enabled = true; }
            if (slide != null) slide.localPosition = context.Rest(slide).position;
            if (fresh != null) Object.Destroy(fresh.gameObject);
        }

        private static float Ease(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
    }
}
