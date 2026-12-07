using System;
using System.Collections.Generic;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal sealed class CityBusinessUniforms
    {
        private readonly string output;
        private readonly CityWardrobeCatalog catalog;

        internal CityBusinessUniforms(string output, CityWardrobeCatalog catalog)
        {
            this.output = output;
            this.catalog = catalog;
        }

        internal bool Dress(GameObject person, string business, string role)
        {
            var avatar = person.GetComponentInChildren<Animator>(true);
            string model = CityRenderpeoplePilot.ModelId(avatar);
            if (model == null) return false;

            var uniform = catalog.ForPost(business, role);
            var skin = avatar.GetComponentInChildren<SkinnedMeshRenderer>(true);
            CityRenderpeoplePilot.Dress(skin, CityRenderpeoplePilot.BuildMaterial(model, uniform.id, output));
            CommercialUniform.HideCasualAccessories(avatar);

            Transform frame = person.transform;
            Vector3[] cloud = CityWardrobeAccessories.ReadSkin(skin, frame);
            Transform chest = avatar.GetBoneTransform(HumanBodyBones.Chest);
            var left = Local(HumanBodyBones.LeftUpperArm);
            var right = Local(HumanBodyBones.RightUpperArm);
            var shoulders = (left + right) * .5f;
            float width = Mathf.Abs(right.x - left.x);
            Vector3 badgePoint = shoulders + new Vector3(-width * .24f, -.106f, 0f);
            badgePoint.z = Surface(badgePoint, .045f) + .014f;
            var accent = CityWardrobeAccessories.Textile(output, uniform.id + "_Credencial", uniform.badge);
            var trim = CityWardrobeAccessories.Textile(output, "Borde_Credencial", "232834");
            var pieces = new List<CommercialUniform.Piece>();
            if (!string.IsNullOrEmpty(uniform.apron))
            {
                float fit = Mathf.Clamp(width / .33f, .88f, 1.10f);
                var apronPoint = shoulders - Vector3.up * .235f;
                apronPoint.z = ApronDepth(apronPoint, fit);
                var apronTrim = CityWardrobeAccessories.Textile(output, "Costura_Delantal", "524747");
                var apron = Apron(frame, chest, apronPoint, fit, uniform, apronTrim);
                pieces.Add(new CommercialUniform.Piece(HumanBodyBones.Chest, apron));
                badgePoint = apronPoint + new Vector3(-.044f, .123f, .043f) * fit;
            }
            var badge = CityWardrobeAccessories.Badge(frame, chest, badgePoint, output, accent, trim);
            pieces.Add(new CommercialUniform.Piece(HumanBodyBones.Chest, badge));
            if (!string.IsNullOrEmpty(uniform.headwear))
            {
                var white = CityWardrobeAccessories.Textile(output, "Cofia_Tela", "E4DCCE");
                var band = CityWardrobeAccessories.Textile(output, "Cofia_Banda", "C3BAAB");
                var hat = CityWardrobeAccessories.Headwear(uniform.headwear, model, avatar, frame, cloud, output, white, band);
                pieces.Add(new CommercialUniform.Piece(HumanBodyBones.Head, hat));
            }
            person.AddComponent<CommercialUniform>().Configure(skin, pieces.ToArray());
            return true;

            Vector3 Local(HumanBodyBones bone) => frame.InverseTransformPoint(avatar.GetBoneTransform(bone).position);

            float Surface(Vector3 point, float halfWidth)
            {
                var sample = cloud.Where(vertex => Mathf.Abs(vertex.x - point.x) < halfWidth &&
                        Mathf.Abs(vertex.y - point.y) < .037f)
                    .Select(vertex => vertex.z).OrderBy(depth => depth).ToArray();
                return sample.Length == 0 ? shoulders.z + .12f : sample[sample.Length * 19 / 20];
            }

            float ApronDepth(Vector3 anchor, float fit)
            {
                // Los cortes siguen el borde curvo del FBX desde el bajo del delantal hasta el pecho.
                float depth = float.NegativeInfinity;
                foreach (var (height, halfWidth) in new[] { (-.23f, .14f), (-.17f, .155f), (0f, .143f), (.16f, .094f) })
                {
                    for (int lane = -1; lane <= 1; lane++)
                    {
                        float across = .78f * lane;
                        var point = anchor + new Vector3(across * halfWidth, height, 0f) * fit;
                        float clothFront = (.036f - .021f * Mathf.Abs(across)) * fit;
                        depth = Mathf.Max(depth, Surface(point, .025f) - clothFront + .012f);
                    }
                }
                return depth;
            }
        }

        private Transform Apron(Transform frame, Transform chest, Vector3 anchor, float fit,
            CityWardrobeCatalog.Uniform uniform, Material edge)
        {
            string modelPath = City25RestaurantWork.PathFor("DelantalComida");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath)
                ?? throw new InvalidOperationException("Falta el delantal del personal en " + modelPath);
            var apron = (GameObject)PrefabUtility.InstantiatePrefab(model, chest);
            apron.name = "Delantal de trabajo";
            apron.transform.SetPositionAndRotation(frame.TransformPoint(anchor), frame.rotation * model.transform.localRotation);
            apron.transform.localScale *= fit;
            var fabric = CityWardrobeAccessories.Textile(output, uniform.id + "_Delantal", uniform.apron);
            foreach (var renderer in apron.GetComponentsInChildren<MeshRenderer>(true))
                renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                    material && material.name.Contains("Borde", StringComparison.OrdinalIgnoreCase) ? edge : fabric).ToArray();
            return apron.transform;
        }
    }
}
