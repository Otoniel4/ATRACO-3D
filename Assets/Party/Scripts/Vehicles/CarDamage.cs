using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;

namespace Alarma.Vehicles
{
    // Daño del auto, visible y permanente hasta que vuelve a la reserva:
    // - Vidrios: cada balazo suma rajaduras que salen del impacto (líneas quebradas sobre el vidrio); con ShatterHits
    //   el vidrio estalla. Un choque fuerte raja el vidrio más cercano.
    // - Chapa: cada bala deja un agujero con rajaduras finas alrededor; un choque deja rayones, rajaduras y una abolladura.
    // - Vida: aguanta muchas balas y choques. El humo sale de a poco: gris claro, gris y al final negro, cuando el motor
    //   se apaga.
    // El punto exacto sale de la malla (CarSurface). Las marcas cuelgan del auto (sin escala, no se deforman) y las de las
    // puertas siguen a la puerta.
    public sealed class CarDamage : MonoBehaviour, IShotSurface
    {
        private const float GlassThrough = 1f, CrackThrough = .75f, BodyThrough = .3f, PaneMargin = .3f;
        private const int ShatterHits = 4, MaxMarks = 90;
        private const float CrashMin = 4f, CrashDamagePerSpeed = 7f, CrashCrack = 7f, DentFrom = 5f, ShardSeconds = 3f;
        private static readonly Color CrackLine = new Color(.9f, .94f, .96f), ShardColor = new Color(.62f, .82f, .88f, .8f);
        private static readonly Color Hole = new Color(.06f, .06f, .07f), BareMetal = new Color(.62f, .64f, .66f);
        private static readonly Color Scratch = new Color(.84f, .85f, .86f), Rift = new Color(.1f, .1f, .11f);
        [SerializeField, Min(1f), Tooltip("Vida: una pistola quita 25 y la de un policía 12; un choque a 50 km/h, unos 70.")]
        private float maxHealth = 1200f;
        private readonly List<Pane> panes = new List<Pane>();
        private readonly Queue<GameObject> marks = new Queue<GameObject>();
        private readonly List<Follow> follows = new List<Follow>();
        private readonly List<(MeshFilter filter, Mesh original)> dented = new List<(MeshFilter, Mesh)>();
        private CarSurface surface;
        private DrivableCar car;
        private CarCrash crash;
        private float health;
        private CarSmoke smoke;

        private sealed class Pane
        {
            public Renderer Renderer;
            public Material[] Original;
            public readonly List<GameObject> Cracks = new List<GameObject>();
            public int Hits;
            public bool Broken => Hits >= ShatterHits;
        }

        // Marca sobre una pieza que se mueve (puerta): se recoloca cada cuadro en el mismo lugar de la pieza.
        private struct Follow
        {
            public Transform Mark, Target;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        public bool Wrecked => health <= 0f;

        private void Awake()
        {
            car = GetComponent<DrivableCar>();
            crash = GetComponent<CarCrash>();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                if (IsGlass(renderer)) panes.Add(new Pane { Renderer = renderer, Original = renderer.sharedMaterials });
            surface = new CarSurface(transform);
        }

        // Nuevo al salir de la reserva: vidrios sanos, sin marcas ni abolladuras, sin humo y con el motor andando.
        private void OnEnable()
        {
            health = maxHealth;
            foreach (var pane in panes)
            {
                pane.Hits = 0; pane.Renderer.enabled = true; pane.Renderer.sharedMaterials = pane.Original;
                ClearCracks(pane);
            }
            while (marks.Count > 0) { var mark = marks.Dequeue(); if (mark != null) Destroy(mark); }
            follows.Clear();
            foreach (var (filter, original) in dented) if (filter != null) { Destroy(filter.sharedMesh); filter.sharedMesh = original; }
            dented.Clear();
            if (smoke != null) { Destroy(smoke.gameObject); smoke = null; }
            car?.Repair();
            if (crash != null) crash.Crashed += OnCrash;
        }

        private void OnDisable() { if (crash != null) crash.Crashed -= OnCrash; }

        private void LateUpdate()
        {
            for (int i = follows.Count - 1; i >= 0; i--)
            {
                var follow = follows[i];
                if (follow.Mark == null || follow.Target == null) { follows.RemoveAt(i); continue; }
                follow.Mark.SetPositionAndRotation(follow.Target.TransformPoint(follow.Position), follow.Target.rotation * follow.Rotation);
            }
        }

        public float Shot(Vector3 point, Vector3 direction, float damage)
        {
            Hurt(damage);
            direction = direction.sqrMagnitude > .0001f ? direction.normalized : -transform.forward;
            if (surface.Cast(point - direction * 1.2f, direction, 4f, out var hit))
            {
                var hitPane = panes.Find(p => p.Renderer == hit.Renderer);
                if (hitPane != null)
                {
                    bool open = hitPane.Broken;
                    HitGlass(hitPane, hit.Point, hit.Normal, direction, 1);
                    return open ? GlassThrough : CrackThrough;
                }
                BulletHole(hit);
                return BodyThrough;
            }
            // Sin malla legible: el vidrio más cercano al punto de la caja.
            var pane = PaneAt(point);
            if (pane == null) return BodyThrough;
            bool wasOpen = pane.Broken;
            HitGlass(pane, pane.Renderer.bounds.ClosestPoint(point), -direction, direction, 1);
            return wasOpen ? GlassThrough : CrackThrough;
        }

        private void OnCrash(Vector3 point, float impact)
        {
            if (impact < CrashMin) return;
            Hurt((impact - CrashMin) * CrashDamagePerSpeed);
            Vector3 center = transform.TransformPoint(surface.LocalCenter);
            Vector3 outward = Vector3.ProjectOnPlane(point - center, Vector3.up);
            if (outward.sqrMagnitude < .0001f) outward = transform.forward;
            outward.Normalize();
            Vector3 height = Vector3.up * Mathf.Clamp(point.y - center.y, -.3f, .3f);
            if (surface.Cast(point + outward * 1.5f + height, -outward, 3f, out var hit) && !panes.Exists(p => p.Renderer == hit.Renderer))
            {
                Scrape(hit, impact);
                if (impact >= DentFrom) Dent(hit, impact);
            }
            if (impact < CrashCrack) return;
            var pane = Nearest(point);
            if (pane == null) return;
            Vector3 at = pane.Renderer.bounds.ClosestPoint(point);
            if (surface.Cast(at + outward * .6f, -outward, 1.5f, out var glass) && glass.Renderer == pane.Renderer)
                HitGlass(pane, glass.Point, glass.Normal, -outward, impact >= CrashCrack * 2f ? 2 : 1);
        }

        private void Hurt(float amount)
        {
            if (health <= 0f || amount <= 0f) return;
            health = Mathf.Max(0f, health - amount);
            float left = health / maxHealth;
            if (left < CarSmoke.StartsAt && smoke == null) smoke = CarSmoke.Create(transform, EngineLocal());
            smoke?.Show(left);
            if (health <= 0f) car?.Wreck();
        }

        private Vector3 EngineLocal()
        {
            var box = GetComponent<BoxCollider>();
            // El frente del modelo mira hacia +Z en Unity: el capó.
            return box != null ? box.center + new Vector3(0f, box.size.y * .3f, box.size.z * .36f) : new Vector3(0f, 1f, 1.5f);
        }

        // ---- Vidrios ----

        private void HitGlass(Pane pane, Vector3 point, Vector3 normal, Vector3 direction, int hits)
        {
            if (pane.Broken) return;
            pane.Hits = Mathf.Min(ShatterHits, pane.Hits + hits);
            if (pane.Broken)
            {
                pane.Renderer.enabled = false;
                ClearCracks(pane);
                Shatter(pane.Renderer.bounds, direction);
                GameSounds.Play(SoundCue.GlassBreak, pane.Renderer.bounds.center);
                return;
            }
            Fog(pane);
            int cracks = Random.Range(2, 4) + pane.Hits;
            for (int i = 0; i < cracks; i++) Fracture(pane, point, normal, Random.Range(.18f, .5f));
            GameSounds.Play(SoundCue.Breakage, point);
        }

        // Cada rajadura es una línea quebrada que sale del impacto y avanza en tramos cortos que cambian un poco de
        // rumbo; si se sale del vidrio (la comprueba contra la malla) se corta ahí.
        private void Fracture(Pane pane, Vector3 start, Vector3 normal, float length)
        {
            Vector3 heading = Vector3.ProjectOnPlane(Random.onUnitSphere, normal);
            if (heading.sqrMagnitude < .001f) return;
            heading.Normalize();
            Vector3 from = start;
            float left = length;
            while (left > .02f)
            {
                float step = Mathf.Min(left, Random.Range(.05f, .11f));
                heading = (Quaternion.AngleAxis(Random.Range(-35f, 35f), normal) * heading).normalized;
                Vector3 to = from + heading * step;
                if (!surface.Cast(to + normal * .08f, -normal, .2f, out var on) || on.Renderer != pane.Renderer) break;
                to = on.Point;
                var line = Strip((from + to) * .5f + normal * .004f, to - from, normal, Vector3.Distance(from, to), Random.Range(.0025f, .004f), CrackLine);
                pane.Cracks.Add(Attach(line, pane.Renderer.transform));
                from = to;
                left -= step;
            }
        }

        // El vidrio rajado pierde transparencia de a poco.
        private static void Fog(Pane pane)
        {
            float k = pane.Hits / (float)ShatterHits;
            foreach (var material in pane.Renderer.materials) // copias propias: no se raja el vidrio de todos los autos
            {
                Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                Color original = color;
                color = Color.Lerp(original, new Color(.85f, .9f, .92f, original.a), k * .35f);
                color.a = Mathf.Min(.8f, original.a + .08f);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                else material.color = color;
            }
        }

        private void ClearCracks(Pane pane)
        {
            foreach (var crack in pane.Cracks) if (crack != null) Destroy(crack);
            pane.Cracks.Clear();
        }

        // Pedacitos de vidrio que saltan hacia donde iba la bala y caen.
        private static void Shatter(Bounds bounds, Vector3 direction)
        {
            for (int i = 0; i < 14; i++)
            {
                Vector3 at = bounds.center + Vector3.Scale(bounds.extents, new Vector3(Random.Range(-.8f, .8f), Random.Range(-.6f, .6f), Random.Range(-.8f, .8f)));
                var shard = Piece("Vidrio roto", at, Random.rotation, new Vector3(Random.Range(.03f, .09f), .005f, Random.Range(.03f, .09f)), ShardColor, Shapes.Cube);
                var body = shard.AddComponent<Rigidbody>();
                body.mass = .05f;
                body.linearVelocity = direction * Random.Range(1f, 3f) + Random.insideUnitSphere * 1.2f;
                Destroy(shard, ShardSeconds);
            }
        }

        // ---- Chapa ----

        // Agujero oscuro con el borde de metal pelado y dos a cuatro rajaduras finas que salen de él.
        private void BulletHole(CarSurface.Hit hit)
        {
            Vector3 face = hit.Point + hit.Normal * .003f;
            Keep(Attach(Disc(face, hit.Normal, .028f, BareMetal), hit.Renderer.transform));
            Keep(Attach(Disc(face + hit.Normal * .002f, hit.Normal, .015f, Hole), hit.Renderer.transform));
            int rifts = Random.Range(2, 5);
            for (int i = 0; i < rifts; i++)
            {
                Vector3 along = Vector3.ProjectOnPlane(Random.onUnitSphere, hit.Normal).normalized;
                float length = Random.Range(.04f, .11f);
                Keep(Attach(Strip(face + along * (.02f + length * .5f), along, hit.Normal, length, .003f, Rift), hit.Renderer.transform));
            }
        }

        // Rayones claros casi horizontales y rajaduras oscuras quebradas, más cuanto más fuerte fue el choque.
        private void Scrape(CarSurface.Hit hit, float impact)
        {
            Vector3 tangent = Vector3.Cross(hit.Normal, Vector3.up);
            if (tangent.sqrMagnitude < .01f) tangent = transform.right;
            tangent.Normalize();
            Vector3 up = Vector3.Cross(tangent, hit.Normal);
            int count = Mathf.Clamp(Mathf.RoundToInt(impact * .7f), 3, 12);
            for (int i = 0; i < count; i++)
            {
                Vector3 along = Quaternion.AngleAxis(Random.Range(-10f, 10f), hit.Normal) * tangent;
                Vector3 at = hit.Point + hit.Normal * .004f + tangent * Random.Range(-.3f, .3f) + up * Random.Range(-.14f, .14f);
                Keep(Attach(Strip(at, along, hit.Normal, Random.Range(.2f, .65f), Random.Range(.005f, .012f), Scratch), hit.Renderer.transform));
            }
            int rifts = Mathf.Clamp(Mathf.RoundToInt(impact * .25f), 1, 5);
            for (int i = 0; i < rifts; i++)
            {
                Vector3 from = hit.Point + hit.Normal * .005f + tangent * Random.Range(-.2f, .2f) + up * Random.Range(-.1f, .1f);
                Vector3 heading = Quaternion.AngleAxis(Random.Range(0f, 360f), hit.Normal) * tangent;
                for (int k = 0; k < 4; k++)
                {
                    heading = Quaternion.AngleAxis(Random.Range(-40f, 40f), hit.Normal) * heading;
                    float step = Random.Range(.04f, .09f);
                    Keep(Attach(Strip(from + heading * step * .5f, heading, hit.Normal, step, .004f, Rift), hit.Renderer.transform));
                    from += heading * step;
                }
            }
        }

        // Hunde la chapa alrededor del golpe (más hondo cuanto más fuerte): mueve los vértices cercanos hacia adentro.
        private void Dent(CarSurface.Hit hit, float impact)
        {
            var filter = hit.Renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return;
            if (!dented.Exists(d => d.filter == filter))
            {
                var original = filter.sharedMesh;
                filter.sharedMesh = Instantiate(original);
                dented.Add((filter, original));
            }
            var mesh = filter.sharedMesh;
            var vertices = mesh.vertices;
            Matrix4x4 toWorld = filter.transform.localToWorldMatrix, toLocal = filter.transform.worldToLocalMatrix;
            float depth = Mathf.Clamp((impact - DentFrom) * .008f, .015f, .1f), radius = Mathf.Clamp(impact * .03f, .2f, .45f);
            Vector3 push = -hit.Normal * depth;
            bool moved = false;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 world = toWorld.MultiplyPoint3x4(vertices[i]);
                float distance = Vector3.Distance(world, hit.Point);
                if (distance >= radius) continue;
                float falloff = 1f - distance / radius;
                vertices[i] = toLocal.MultiplyPoint3x4(world + push * (falloff * falloff * (3f - 2f * falloff)));
                moved = true;
            }
            if (!moved) return;
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        // ---- Marcas ----

        // La marca cuelga del auto (sin escala: no se estira ni se tuerce). Si la pieza se mueve (una puerta), la sigue.
        private GameObject Attach(GameObject mark, Transform target)
        {
            mark.transform.SetParent(transform, true);
            if (target != null && Moves(target))
                follows.Add(new Follow
                {
                    Mark = mark.transform, Target = target,
                    Position = target.InverseTransformPoint(mark.transform.position),
                    Rotation = Quaternion.Inverse(target.rotation) * mark.transform.rotation,
                });
            return mark;
        }

        private bool Moves(Transform part)
        {
            for (var t = part; t != null && t != transform; t = t.parent)
                if (t.name.StartsWith("Door_", System.StringComparison.Ordinal)) return true;
            return false;
        }

        private void Keep(GameObject mark)
        {
            marks.Enqueue(mark);
            while (marks.Count > MaxMarks) { var old = marks.Dequeue(); if (old != null) Destroy(old); }
        }

        private enum Shapes { Cube, Cylinder }
        private static Mesh cube, cylinder;
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();

        private static GameObject Strip(Vector3 center, Vector3 along, Vector3 normal, float length, float width, Color color)
            => Piece("Marca", center, Quaternion.LookRotation(along, normal), new Vector3(width, .0015f, length), color, Shapes.Cube);

        private static GameObject Disc(Vector3 center, Vector3 normal, float radius, Color color)
            => Piece("Marca", center, Quaternion.FromToRotation(Vector3.up, normal), new Vector3(radius * 2f, .0008f, radius * 2f), color, Shapes.Cylinder);

        private static GameObject Piece(string name, Vector3 position, Quaternion rotation, Vector3 size, Color color, Shapes shape)
        {
            // Mallas internas de Unity: crear un primitivo temporal y destruirlo falla dentro de OnCollisionEnter.
            if (cube == null) { cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx"); }
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = shape == Shapes.Cube ? cube : cylinder;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Flat(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static Material Flat(Color color)
        {
            if (Materials.TryGetValue(color, out var material)) return material;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (color.a < 1f && material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            Materials.Add(color, material);
            return material;
        }

        // ---- Búsquedas de respaldo ----

        private Pane PaneAt(Vector3 point)
        {
            Pane best = null;
            float bestDistance = PaneMargin * PaneMargin;
            foreach (var pane in panes)
            {
                if (pane.Broken) continue;
                float distance = (pane.Renderer.bounds.ClosestPoint(point) - point).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = pane; }
            }
            return best;
        }

        private Pane Nearest(Vector3 point)
        {
            Pane best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (var pane in panes)
            {
                if (pane.Broken) continue;
                float distance = (pane.Renderer.bounds.ClosestPoint(point) - point).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = pane; }
            }
            return best;
        }

        private static bool IsGlass(Renderer renderer)
        {
            if (renderer is ParticleSystemRenderer) return false;
            foreach (var material in renderer.sharedMaterials)
                if (material != null && material.name.Contains("CarGlass")) return true;
            return false;
        }
    }
}
