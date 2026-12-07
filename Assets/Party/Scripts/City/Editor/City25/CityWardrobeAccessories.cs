using System;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEditor;
using UnityEngine;
using Ring = Alarma.City.Editor.CityUniformGeometry.Ring;

namespace Alarma.City.Editor
{
    internal static class CityWardrobeAccessories
    {
        internal static Transform Headwear(string style, string key, Animator avatar, Transform frame,
            Vector3[] cloud, string output, Material cloth, Material trim)
        {
            var head = avatar.GetBoneTransform(HumanBodyBones.Head);
            if (!head) throw new InvalidOperationException($"{avatar.name}: falta la cabeza para {style}.");
            string objectName = style == "cofia" ? "Cofia de trabajo" : CommercialUniform.CasualAccessoryPrefix + style;
            string path = $"{output}/Materials/Vestuario_{key}_{style}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                Vector3 origin = frame.InverseTransformPoint(head.position);
                var shape = new CityUniformGeometry(2);
                if (style == "lentes") Glasses(shape, avatar, frame);
                else Hat(shape, style, origin, cloud);
                mesh = shape.Build(objectName);
                AssetDatabase.CreateAsset(mesh, path);
            }
            return Attach(objectName, mesh, new[] { cloth, trim }, frame, head);
        }

        internal static Transform Badge(Transform frame, Transform chest, Vector3 anchor, string output, Material face, Material edge)
        {
            string path = $"{output}/Materials/Vestuario_Credencial.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                var shape = new CityUniformGeometry(2);
                shape.Box(Vector3.zero, new Vector3(.061f, .037f, .006f), .0026f, 1);
                shape.Box(new Vector3(0f, -.001f, .0036f), new Vector3(.054f, .029f, .0016f), .0005f, 0);
                shape.Box(new Vector3(.017f, -.001f, .0047f), new Vector3(.009f, .012f, .0010f), .0004f, 1);
                shape.Box(new Vector3(-.009f, .003f, .0047f), new Vector3(.023f, .0024f, .0010f), .0004f, 1);
                shape.Box(new Vector3(-.012f, -.004f, .0047f), new Vector3(.017f, .0020f, .0010f), .0004f, 1);
                mesh = shape.Build("Credencial de trabajo");
                AssetDatabase.CreateAsset(mesh, path);
            }
            return Attach(mesh.name, mesh, new[] { face, edge }, frame, chest, anchor);
        }

        internal static Vector3[] ReadSkin(SkinnedMeshRenderer skin, Transform frame)
        {
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked);
                Matrix4x4 toFrame = frame.worldToLocalMatrix * skin.localToWorldMatrix;
                return baked.vertices.Select(vertex => toFrame.MultiplyPoint3x4(vertex)).ToArray();
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        internal static Material Textile(string output, string name, string hex)
        {
            string path = $"{output}/Materials/Vestuario_{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            if (!ColorUtility.TryParseHtmlString("#" + hex, out Color color))
                throw new InvalidOperationException($"Color de vestuario inválido: {name}.");
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .24f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void Hat(CityUniformGeometry shape, string style, Vector3 head, Vector3[] cloud)
        {
            float top = cloud.Max(vertex => vertex.y);
            var crown = cloud.Where(vertex => vertex.y > top - .084f && Mathf.Abs(vertex.x - head.x) < .15f).ToArray();
            if (crown.Length == 0) throw new InvalidOperationException("El modelo no tiene geometría en la coronilla.");
            float minZ = crown.Min(vertex => vertex.z), maxZ = crown.Max(vertex => vertex.z);
            float width = Mathf.Clamp(crown.Max(vertex => Mathf.Abs(vertex.x - head.x)) + .011f, .086f, .118f);
            float depth = Mathf.Clamp((maxZ - minZ) * .5f + .010f, .083f, .128f);
            bool cook = style == "cofia", brim = style == "gorra";
            var band = new Vector3(head.x, top - (cook ? .044f : brim ? .074f : .075f), (minZ + maxZ) * .5f);
            float height = cook ? .109f : brim ? .078f : .107f;
            shape.Loft(new[] { Row(0f, .98f), Row(.020f, 1.035f), Row(height * .55f, 1.02f),
                Row(height * .83f, cook ? .99f : .82f), Row(height, cook ? .88f : .36f), Row(height + .003f, .16f) }, 24, 0);
            shape.Loft(new[] { Row(-.003f, 1.01f), Row(.017f, 1.055f) }, 24, 1, close: false);
            if (brim) shape.Visor(band, width, depth, .067f, 1);

            Ring Row(float lift, float scale) => new Ring(band + Vector3.up * lift, width * scale, depth * scale);
        }

        private static void Glasses(CityUniformGeometry shape, Animator avatar, Transform frame)
        {
            Vector3 left = frame.InverseTransformPoint(avatar.GetBoneTransform(HumanBodyBones.LeftEye).position);
            Vector3 right = frame.InverseTransformPoint(avatar.GetBoneTransform(HumanBodyBones.RightEye).position);
            float gap = Mathf.Abs(left.x - right.x), width = gap * .82f, height = .024f;
            float depth = Mathf.Max(left.z, right.z) + .023f;
            float center = (left.x + right.x) * .5f;
            foreach (Vector3 eye in new[] { left, right })
            {
                var rim = new Vector3(eye.x, eye.y + .001f, depth);
                float side = Mathf.Sign(eye.x - center);
                foreach (float edge in new[] { -1f, 1f })
                {
                    shape.Box(rim + Vector3.up * (height * .5f * edge), new Vector3(width, .0032f, .0045f), .001f, 0);
                    shape.Box(rim + Vector3.right * (width * .5f * edge), new Vector3(.0032f, height, .0045f), .001f, 0);
                }
                shape.Box(rim + new Vector3(side * width * .5f, .007f, -.036f), new Vector3(.0038f, .0044f, .072f), .001f, 0);
            }
            shape.Box(new Vector3(center, (left.y + right.y) * .5f + .007f, depth),
                new Vector3(gap - width + .006f, .0032f, .0045f), .001f, 1);
        }

        private static Transform Attach(string name, Mesh mesh, Material[] materials, Transform frame, Transform joint, Vector3 anchor = default)
        {
            var item = new GameObject(name) { layer = frame.gameObject.layer };
            item.transform.SetPositionAndRotation(frame.TransformPoint(anchor), frame.rotation);
            item.transform.SetParent(joint, true);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return item.transform;
        }
    }
}
