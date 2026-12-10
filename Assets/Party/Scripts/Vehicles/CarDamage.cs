using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;

namespace Alarma.Vehicles
{
    // Daño del auto, visible y permanente hasta que vuelve a la reserva:
    // - Vidrios: el primer balazo deja una grieta en telaraña desde donde pegó; el segundo lo hace estallar en pedazos.
    //   Un choque fuerte raja o rompe el más cercano al golpe.
    // - Chapa: cada bala deja un agujero con el borde pelado y cada choque, rayones donde pegó.
    // - Vida: balas y choques se la quitan; herido echa humo y sin vida el motor se apaga.
    // El punto exacto sale de la malla (CarSurface): la bala pega en la caja de la carrocería, que es más grande que el auto.
    public sealed class CarDamage : MonoBehaviour, IShotSurface
    {
        private const float GlassThrough = 1f, CrackThrough = .75f, BodyThrough = .3f, PaneMargin = .3f;
        private const float CrashDamagePerSpeed = 6f, CrashBreak = 7f, CrashScratch = 3f, SmokeAt = .35f, ShardSeconds = 3f;
        private const int MaxMarks = 70;
        private static readonly Color Cracked = new Color(.8f, .86f, .9f, .45f), CrackLine = new Color(.93f, .96f, .97f);
        private static readonly Color ShardColor = new Color(.62f, .82f, .88f, .8f), Hole = new Color(.06f, .06f, .07f);
        private static readonly Color BareMetal = new Color(.66f, .68f, .7f), Scratch = new Color(.82f, .83f, .84f), DeepScratch = new Color(.35f, .36f, .38f);
        [SerializeField, Min(1f)] private float maxHealth = 260f;
        private readonly List<Pane> panes = new List<Pane>();
        private readonly Queue<GameObject> marks = new Queue<GameObject>();
        private CarSurface surface;
        private DrivableCar car;
        private CarCrash crash;
        private float health;
        private ParticleSystem smoke;

        private sealed class Pane
        {
            public Renderer Renderer;
            public Material[] Original;
            public readonly List<GameObject> Cracks = new List<GameObject>();
            public int Hits;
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

        // Nuevo al salir de la reserva: vidrios sanos, sin marcas, sin humo y con el motor andando.
        private void OnEnable()
        {
            health = maxHealth;
            foreach (var pane in panes)
            {
                pane.Hits = 0; pane.Renderer.enabled = true; pane.Renderer.sharedMaterials = pane.Original;
                ClearCracks(pane);
            }
            while (marks.Count > 0) { var mark = marks.Dequeue(); if (mark != null) Destroy(mark); }
            if (smoke != null) { Destroy(smoke.gameObject); smoke = null; }
            car?.Repair();
            if (crash != null) crash.Crashed += OnCrash;
        }

        private void OnDisable() { if (crash != null) crash.Crashed -= OnCrash; }

        public float Shot(Vector3 point, Vector3 direction, float damage)
        {
            Hurt(damage);
            direction = direction.sqrMagnitude > .0001f ? direction.normalized : -transform.forward;
            if (surface.Cast(point - direction * 1.2f, direction, 4f, out var hit))
            {
                var hitPane = panes.Find(p => p.Renderer == hit.Renderer);
                if (hitPane != null)
                {
                    bool open = hitPane.Hits >= 2;
                    Hit(hitPane, hit.Point, hit.Normal, direction);
                    return open ? GlassThrough : CrackThrough;
                }
                BulletHole(hit);
                return BodyThrough;
            }
            // Sin malla legible: el vidrio más cercano al punto de la caja.
            var pane = PaneAt(point);
            if (pane == null) return BodyThrough;
            bool wasOpen = pane.Hits >= 2;
            Hit(pane, pane.Renderer.bounds.ClosestPoint(point), -direction, direction);
            return wasOpen ? GlassThrough : CrackThrough;
        }

        private void OnCrash(Vector3 point, float impact)
        {
            Hurt(impact * CrashDamagePerSpeed);
            if (impact >= CrashScratch) Scratches(point, impact);
            if (impact < CrashBreak) return;
            var pane = Nearest(point);
            if (pane != null) Hit(pane, pane.Renderer.bounds.center, (point - pane.Renderer.bounds.center).normalized, (pane.Renderer.bounds.center - point).normalized);
        }

        private void Hurt(float amount)
        {
            if (health <= 0f) return;
            health = Mathf.Max(0f, health - amount);
            if (health <= maxHealth * SmokeAt && smoke == null) smoke = Smoke();
            if (smoke != null)
            {
                var main = smoke.main;
                main.startColor = health <= 0f ? new Color(.12f, .12f, .13f, .85f) : new Color(.6f, .6f, .62f, .6f);
            }
            if (health <= 0f) car?.Wreck();
        }

        // ---- Vidrios ----

        private void Hit(Pane pane, Vector3 point, Vector3 normal, Vector3 direction)
        {
            if (pane.Hits >= 2) return;
            pane.Hits++;
            if (pane.Hits == 1) { Crack(pane, point, normal); return; }
            pane.Renderer.enabled = false;
            ClearCracks(pane);
            Shatter(pane.Renderer.bounds, direction);
            GameSounds.Play(SoundCue.GlassBreak, pane.Renderer.bounds.center);
        }

        // Telaraña: líneas que salen del impacto en el plano del vidrio y dos anillos cortados alrededor. El vidrio se
        // pone un poco más blanco (pierde transparencia) y las líneas siguen a la puerta si es un vidrio de puerta.
        private void Crack(Pane pane, Vector3 point, Vector3 normal)
        {
            foreach (var material in pane.Renderer.materials) // copias propias: no se agrieta el vidrio de todos los autos
            {
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Cracked);
                else material.color = Cracked;
            }
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal);
            if (up.sqrMagnitude < .01f) up = Vector3.ProjectOnPlane(transform.forward, normal);
            up.Normalize();
            Vector3 side = Vector3.Cross(normal, up);
            Vector3 face = point + normal * .006f;
            Transform holder = pane.Renderer.transform;
            int rays = Random.Range(7, 11);
            for (int i = 0; i < rays; i++)
            {
                float angle = (i + Random.Range(-.3f, .3f)) / rays * Mathf.PI * 2f, length = Random.Range(.12f, .42f);
                Vector3 along = up * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                pane.Cracks.Add(Strip(holder, face + along * length * .5f, along, normal, length, .004f, CrackLine));
            }
            foreach (float ring in new[] { .05f, .11f })
                for (int i = 0; i < 8; i++)
                {
                    if (Random.value < .3f) continue;
                    float angle = (i + .5f) / 8f * Mathf.PI * 2f;
                    Vector3 radial = up * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                    Vector3 tangent = Vector3.Cross(normal, radial);
                    pane.Cracks.Add(Strip(holder, face + radial * ring, tangent, normal, ring * .7f, .003f, CrackLine));
                }
            pane.Cracks.Add(Disc(holder, face, normal, .012f, CrackLine));
            GameSounds.Play(SoundCue.Breakage, point);
        }

        private static void ClearCracks(Pane pane)
        {
            foreach (var crack in pane.Cracks) if (crack != null) Destroy(crack);
            pane.Cracks.Clear();
        }

        // Pedacitos de vidrio que saltan hacia donde iba la bala y caen.
        private static void Shatter(Bounds bounds, Vector3 direction)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector3 at = bounds.center + Vector3.Scale(bounds.extents, new Vector3(Random.Range(-.8f, .8f), Random.Range(-.6f, .6f), Random.Range(-.8f, .8f)));
                var shard = Piece("Vidrio roto", null, at, Random.rotation, new Vector3(Random.Range(.04f, .1f), .006f, Random.Range(.04f, .1f)), ShardColor, Shapes.Cube);
                var body = shard.AddComponent<Rigidbody>();
                body.mass = .05f;
                body.linearVelocity = direction * Random.Range(1f, 3f) + Random.insideUnitSphere * 1.2f;
                Destroy(shard, ShardSeconds);
            }
        }

        // ---- Chapa ----

        // Agujero oscuro con el borde de metal pelado, pegado a la pieza que recibió el tiro (una puerta se lo lleva).
        private void BulletHole(CarSurface.Hit hit)
        {
            Vector3 face = hit.Point + hit.Normal * .003f;
            Keep(Disc(hit.Renderer.transform, face, hit.Normal, .03f, BareMetal));
            Keep(Disc(hit.Renderer.transform, face + hit.Normal * .002f, hit.Normal, .016f, Hole));
        }

        // Rayones donde pegó el choque: tiras finas casi horizontales, más cuanto más fuerte fue; algunas profundas (oscuras).
        private void Scratches(Vector3 point, float impact)
        {
            Vector3 center = transform.TransformPoint(surface.LocalCenter);
            Vector3 outward = Vector3.ProjectOnPlane(point - center, Vector3.up);
            if (outward.sqrMagnitude < .0001f) outward = transform.forward;
            outward.Normalize();
            Vector3 height = Vector3.up * Mathf.Clamp(point.y - center.y, -.3f, .3f);
            if (!surface.Cast(point + outward * 1.5f + height, -outward, 3f, out var hit) || panes.Exists(p => p.Renderer == hit.Renderer)) return;
            Vector3 tangent = Vector3.Cross(hit.Normal, Vector3.up);
            if (tangent.sqrMagnitude < .01f) tangent = transform.right;
            tangent.Normalize();
            Vector3 up = Vector3.Cross(tangent, hit.Normal);
            int count = Mathf.Clamp(Mathf.RoundToInt(impact * .8f), 3, 10);
            for (int i = 0; i < count; i++)
            {
                Vector3 along = Quaternion.AngleAxis(Random.Range(-12f, 12f), hit.Normal) * tangent;
                Vector3 at = hit.Point + hit.Normal * .004f + tangent * Random.Range(-.25f, .25f) + up * Random.Range(-.12f, .12f);
                Keep(Strip(hit.Renderer.transform, at, along, hit.Normal, Random.Range(.15f, .55f), Random.Range(.004f, .011f),
                    Random.value < .3f ? DeepScratch : Scratch));
            }
        }

        private void Keep(GameObject mark)
        {
            marks.Enqueue(mark);
            while (marks.Count > MaxMarks) { var old = marks.Dequeue(); if (old != null) Destroy(old); }
        }

        // ---- Piezas visuales (sin collider) ----

        private enum Shapes { Cube, Cylinder }
        private static Mesh cube, cylinder;
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();

        private static GameObject Strip(Transform parent, Vector3 center, Vector3 along, Vector3 normal, float length, float width, Color color)
            => Piece("Marca", parent, center, Quaternion.LookRotation(along, normal), new Vector3(width, .0015f, length), color, Shapes.Cube);

        private static GameObject Disc(Transform parent, Vector3 center, Vector3 normal, float radius, Color color)
            => Piece("Marca", parent, center, Quaternion.FromToRotation(Vector3.up, normal), new Vector3(radius * 2f, .0008f, radius * 2f), color, Shapes.Cylinder);

        private static GameObject Piece(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 size, Color color, Shapes shape)
        {
            if (cube == null) { cube = PrimitiveMesh(PrimitiveType.Cube); cylinder = PrimitiveMesh(PrimitiveType.Cylinder); }
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size;
            if (parent != null) go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = shape == Shapes.Cube ? cube : cylinder;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Flat(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(temp);
            return mesh;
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

        private ParticleSystem Smoke()
        {
            var go = new GameObject("Humo del motor");
            go.transform.SetParent(transform, false);
            var box = GetComponent<BoxCollider>();
            go.transform.localPosition = box != null ? box.center + new Vector3(0f, box.size.y * .45f, box.size.z * .35f) : new Vector3(0f, 1f, 1.5f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true; main.startLifetime = 2.5f; main.startSpeed = .9f; main.startSize = new ParticleSystem.MinMaxCurve(.4f, .9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = -.05f;
            var emission = system.emission; emission.rateOverTime = 12f;
            var shape = system.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .25f;
            var size = system.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .6f, 1, 2f));
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (shader != null) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(shader);
            system.Play();
            return system;
        }

        // El vidrio de caja más cercana al punto, si está a menos de PaneMargin (respaldo sin malla legible).
        private Pane PaneAt(Vector3 point)
        {
            Pane best = null;
            float bestDistance = PaneMargin * PaneMargin;
            foreach (var pane in panes)
            {
                if (pane.Hits >= 2) continue;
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
                if (pane.Hits >= 2) continue;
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
