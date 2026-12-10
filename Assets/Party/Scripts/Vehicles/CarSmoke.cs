using UnityEngine;

namespace Alarma.Vehicles
{
    // Humo del motor dañado: bocanadas redondas y suaves (no cubos) que suben, crecen y se desvanecen. Empieza poco y gris
    // claro; con menos vida sale más, más grande y más oscuro (plomo), y con el motor muerto, negro y espeso.
    public sealed class CarSmoke : MonoBehaviour
    {
        // Vida (0–1) a la que empieza a humear.
        public const float StartsAt = .7f;
        private static readonly Color Light = new Color(.78f, .78f, .8f, .35f), Lead = new Color(.42f, .43f, .45f, .55f), Black = new Color(.08f, .08f, .09f, .8f);
        private static Material material;
        private ParticleSystem system;

        public static CarSmoke Create(Transform car, Vector3 local)
        {
            var go = new GameObject("Humo del motor");
            go.transform.SetParent(car, false);
            go.transform.localPosition = local;
            var smoke = go.AddComponent<CarSmoke>();
            smoke.Build();
            return smoke;
        }

        // «left»: vida que queda (0–1).
        public void Show(float left)
        {
            if (system == null) return;
            float damage = Mathf.InverseLerp(StartsAt, 0f, left); // 0 recién empieza, 1 sin vida
            var main = system.main;
            Color color = damage < .6f ? Color.Lerp(Light, Lead, damage / .6f) : Color.Lerp(Lead, Black, (damage - .6f) / .4f);
            if (left <= 0f) color = Black;
            main.startColor = new ParticleSystem.MinMaxGradient(color, color * new Color(.9f, .9f, .9f, 1f));
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(.25f, .7f, damage), Mathf.Lerp(.45f, 1.2f, damage));
            main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Lerp(1.6f, 3f, damage), Mathf.Lerp(2.2f, 4.2f, damage));
            var emission = system.emission;
            emission.rateOverTime = left <= 0f ? 26f : Mathf.Lerp(3f, 16f, damage);
        }

        private void Build()
        {
            system = gameObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World; // al andar queda una estela detrás
            main.gravityModifier = -.04f;
            main.maxParticles = 200;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .2f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .5f), new Keyframe(1f, 2.4f)));
            var rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-.6f, .6f);
            // Aparece suave y se desvanece al final.
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(.6f, .6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = .35f;
            noise.frequency = .6f;
            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Material();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            Show(StartsAt);
            system.Play();
        }

        // Material de humo con una mancha redonda de bordes suaves generada en código (sin texturas pintadas).
        private static Material Material()
        {
            if (material != null) return material;
            const int size = 64;
            var puff = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Bocanada" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f, dy = (y + .5f) / size * 2f - 1f;
                    // Borde irregular: el radio cambia un poco con el ángulo, para que no sea un círculo perfecto.
                    float angle = Mathf.Atan2(dy, dx);
                    float edge = .82f + .1f * Mathf.Sin(angle * 3f) + .06f * Mathf.Sin(angle * 7f + 1.3f);
                    float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / edge);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            puff.SetPixels32(pixels);
            puff.Apply();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            material = new Material(shader) { name = "Humo" };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", puff);
            material.mainTexture = puff;
            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f); // transparente
                material.SetFloat("_Blend", 0f);   // mezcla alfa
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return material;
        }
    }
}
