using System;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.Core.Editor;
using UnityEditor;
using UnityEngine;
using Ring = Alarma.City.Editor.CityUniformGeometry.Ring;

namespace Alarma.City.Editor
{
    internal static class CityServiceUniform
    {
        private const int Cloth = 0, Trim = 1, Metal = 2, Polymer = 3, Lens = 4;

        // Prenda, accesorios y gorra sobre el cuerpo. «tactical» (solo policía) suma un chaleco de placas con cargadores.
        internal static void Fit(GameObject uniform, SkinnedMeshRenderer skin, string destination, bool police, bool glasses, bool tactical = false)
        {
            Transform frame = uniform.transform;
            var avatar = uniform.GetComponentInChildren<Animator>(true);
            Transform Bone(HumanBodyBones id) => avatar.GetBoneTransform(id)
                ?? throw new InvalidOperationException($"{uniform.name}: falta {id} para colocar el uniforme.");
            Transform hips = Bone(HumanBodyBones.Hips), spine = Bone(HumanBodyBones.Spine);
            Transform chest = Bone(HumanBodyBones.Chest), head = Bone(HumanBodyBones.Head);
            Vector3 hip = Local(hips), left = Local(Bone(HumanBodyBones.LeftUpperArm)), right = Local(Bone(HumanBodyBones.RightUpperArm));
            float shoulder = (left.y + right.y) * .5f;
            float width = Mathf.Abs(right.x - left.x) * .5f;
            float centerX = (left.x + right.x) * .5f;
            float collar = shoulder + .018f;
            float waist = hip.y + .045f;
            if (width < .12f || width > .26f || collar - waist < .30f || collar - waist > .57f)
                throw new InvalidOperationException($"{uniform.name}: proporciones incompatibles con el uniforme.");

            // Solo el tronco: con los brazos en la nube, su cara interna contaba como ancho del torso y el chaleco
            // llegaba hasta ellos, así que el brazo lo atravesaba al bajar pegado al cuerpo.
            var cloud = TorsoVertices.Read(avatar, skin, frame.worldToLocalMatrix).ToArray();
            var materials = Materials(destination, police);
            // Por uniforme y no por material: varias variantes comparten el material del mismo cuerpo.
            string asset = destination + "/Materials/" + uniform.name;
            float chestLine = Mathf.Lerp(waist, shoulder, .76f);
            // El ancho de la prenda sigue al torso medido en la malla (nunca más que la proporción de antes): así los
            // brazos quedan por fuera del chaleco y no atraviesan la tela cuando bajan pegados al cuerpo.
            float midLine = Mathf.Lerp(waist, shoulder, .43f);
            Ring waistRing = At(waist, Fitted(waist, width * .79f), .66f);
            Ring midRing = At(midLine, Fitted(midLine, width * .80f), .66f);
            Ring chestRing = At(chestLine, Fitted(chestLine, width * (police ? .92f : .85f)), .61f);
            Ring armhole = At(shoulder - .043f, Fitted(shoulder - .043f, width * (police ? .93f : .86f)), .65f);
            Ring upper = At(shoulder - .012f, Fitted(shoulder - .012f, width * (police ? .83f : .76f)), .71f);
            float neckWidth = width * (police ? .48f : .45f);
            var neck = new Ring(new Vector3(centerX, collar, Local(head).z - .011f), neckWidth, .070f);
            var hem = new Ring(waistRing.Center - Vector3.up * .014f, waistRing.Width * .95f, waistRing.Depth * .95f, .68f);

            var coat = new CityUniformGeometry(materials.Length);
            coat.Loft(new[] { hem, waistRing, midRing, chestRing, armhole, upper, neck }, 28, Cloth, close: false);
            coat.Loft(new[]
            {
                new Ring(neck.Center - Vector3.up * .010f, neck.Width * 1.09f, neck.Depth * 1.04f),
                new Ring(neck.Center + Vector3.up * (police ? .018f : .011f), neck.Width * .92f, neck.Depth * .92f)
            }, 20, police ? Trim : Cloth, close: false);
            var chestFront = chestRing.Center + Vector3.forward * chestRing.Depth;
            if (tactical)
            {
                // Chaleco de placas sobre la chaqueta: panel frontal, banda reflectante y tres portacargadores. Va en la misma
                // malla con piel que la chaqueta: pegado rígido al pecho se separaba cuando la columna se doblaba.
                var outline = new[] { waistRing, midRing, chestRing, armhole, upper };
                // Frente real de la chaqueta a esa altura, interpolado entre sus anillos: se inclina con la barriga y se
                // curva hacia el cuello, así que la placa (una pieza lisa) lo sigue en vez de ser una caja recta.
                float FrontAt(float y)
                {
                    for (int k = 1; k < outline.Length; k++)
                        if (y <= outline[k].Center.y)
                        {
                            float t = Mathf.InverseLerp(outline[k - 1].Center.y, outline[k].Center.y, y);
                            return Mathf.Lerp(outline[k - 1].Center.z + outline[k - 1].Depth, outline[k].Center.z + outline[k].Depth, t);
                        }
                    return upper.Center.z + upper.Depth;
                }
                float plateTop = chestLine + .02f, plateBottom = Mathf.Lerp(waist, shoulder, .30f);
                const int Rows = 7;
                var slab = new Ring[Rows];
                for (int k = 0; k < Rows; k++)
                {
                    float y = Mathf.Lerp(plateBottom, plateTop, k / (Rows - 1f));
                    slab[k] = new Ring(new Vector3(centerX, y, FrontAt(y) - .002f), width * .59f, .014f, .25f);
                }
                coat.Loft(slab, 24, Polymer);
                float stripe = Mathf.Lerp(plateBottom, plateTop, .66f);
                coat.Box(new Vector3(centerX, stripe, FrontAt(stripe) + .014f), new Vector3(width * 1.12f, .022f, .004f), .001f, Trim);
                for (int slot = -1; slot <= 1; slot++)
                {
                    float y = plateBottom + .045f;
                    var pouch = new Vector3(centerX + slot * width * .36f, y, FrontAt(y) + .024f);
                    coat.Box(pouch, new Vector3(width * .30f, .075f, .026f), .004f, Polymer);
                    coat.Box(pouch + new Vector3(0f, .030f, .014f), new Vector3(width * .31f, .018f, .006f), .002f, Cloth);
                }
            }
            var garment = coat.Build(police ? "Chaqueta estructurada" : "Chaleco envolvente");
            Dress(garment);

            var wearable = new CityUniformGeometry(materials.Length);
            var front = chestRing.Center + Vector3.forward * chestRing.Depth;
            if (police)
            {
                // Bolsillos con solapa, botones y una placa pequeña sobre la tela.
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = front + Vector3.right * (side * width * .47f) - Vector3.up * .023f - Vector3.forward * .005f;
                    wearable.Box(p, new Vector3(.082f, .082f, .027f), .005f, Cloth);
                    wearable.Box(p + new Vector3(0f, .025f, .012f), new Vector3(.083f, .027f, .010f), .003f, Trim);
                    wearable.Box(p + new Vector3(0f, .021f, .022f), new Vector3(.009f, .009f, .005f), .002f, Metal);
                }
                Shield(wearable, front + new Vector3(-width * .47f, .054f, .005f), .020f, .028f);
            }
            else
            {
                // Bordes ámbar elevados en hombros y bolsillos de seguridad.
                var rails = new[] { -1f, 1f };
                foreach (float side in rails)
                {
                    wearable.Box(front + new Vector3(side * chestRing.Width * .80f, .035f, -.010f),
                        new Vector3(.022f, .147f, .020f), .003f, Trim);
                    var pocket = front + new Vector3(side * width * .30f, -.116f, -.013f);
                    wearable.Box(pocket, new Vector3(.066f, .077f, .026f), .006f, Polymer);
                    wearable.Box(pocket + new Vector3(0f, .023f, .011f), new Vector3(.064f, .014f, .007f), .002f, Trim);
                }
                var clearance = NewChild(chest, "Frente de vigilancia", front + Vector3.forward * .030f);
                clearance.hideFlags = HideFlags.HideInHierarchy;
            }
            // Micrófono de hombro: el cable del radio sube al lado contrario.
            var mic = front + new Vector3(-chestRing.Width * .72f, .082f, -.014f);
            wearable.Box(mic, new Vector3(.024f, .034f, .020f), .004f, Polymer);
            wearable.Box(mic + new Vector3(0f, .006f, .011f), new Vector3(.016f, .010f, .004f), .001f, Metal);
            var radio = front + new Vector3(chestRing.Width * (police ? .76f : .48f), .069f, -.011f);
            wearable.Box(radio, new Vector3(.033f, .054f, .029f), .004f, Polymer);
            wearable.Box(radio + new Vector3(.009f, .039f, 0f), new Vector3(.006f, .044f, .006f), .002f, Polymer);
            wearable.Box(radio + new Vector3(0f, .006f, .015f), new Vector3(.024f, .012f, .006f), .002f, Metal);
            Rigid(wearable.Build("Bolsillos, insignia y radio"), chest);

            var belt = new CityUniformGeometry(materials.Length);
            Ring beltFit = At(waist - .028f, width * .80f, .66f);
            beltFit = new Ring(beltFit.Center, beltFit.Width * 1.035f, beltFit.Depth + .012f, .64f);
            belt.Loft(new[] { new Ring(beltFit.Center - Vector3.up * .019f, beltFit.Width, beltFit.Depth, beltFit.Shape),
                new Ring(beltFit.Center + Vector3.up * .019f, beltFit.Width, beltFit.Depth, beltFit.Shape) }, 24, Polymer, close: false);
            belt.Box(beltFit.Center + Vector3.forward * (beltFit.Depth + .006f), new Vector3(.044f, .031f, .014f), .003f, Metal);
            if (police) // funda de la pistola; el guardia no lleva pistola: en ese costado cuelga su porra
                belt.Box(beltFit.Center + new Vector3(beltFit.Width * .94f, -.051f, beltFit.Depth * .38f),
                    new Vector3(.049f, .106f, .056f), .008f, Polymer);
            // Equipo del cinturón: esposas atrás, linterna al costado izquierdo y, según el oficio, portacargadores y funda
            // de pistola al costado derecho (policía) o el aro de la porra en ese costado (seguridad).
            // Punto sobre el frente del cinturón: «around» es la fracción del ancho hacia el costado «side» (-1 izquierda).
            // El aro de la porra va en el costado derecho: se desenfunda con la mano derecha sin cruzar el chaleco.
            const float BatonRing = .95f;
            Vector3 OnBelt(float side, float around, float lift, float thickness)
            {
                float z = Mathf.Sqrt(Mathf.Max(0f, 1f - around * around)) * beltFit.Depth;
                return beltFit.Center + new Vector3(side * around * beltFit.Width, lift, z + thickness * .5f);
            }
            var cuffs = beltFit.Center + new Vector3(beltFit.Width * .42f, 0f, -beltFit.Depth * .92f - .016f);
            belt.Box(cuffs, new Vector3(.070f, .044f, .032f), .006f, Polymer);
            belt.Box(cuffs + new Vector3(0f, .016f, -.012f), new Vector3(.072f, .014f, .010f), .002f, Metal);
            var torch = beltFit.Center + new Vector3(-beltFit.Width * .94f, -.035f, beltFit.Depth * .30f);
            belt.Box(torch, new Vector3(.030f, .120f, .030f), .010f, Polymer);
            belt.Box(torch + new Vector3(0f, .066f, 0f), new Vector3(.036f, .020f, .036f), .004f, Metal);
            if (police)
                for (int pair = 0; pair < 2; pair++)
                    belt.Box(OnBelt(-1f, .38f + pair * .17f, -.006f, .026f), new Vector3(.032f, .060f, .026f), .004f, Polymer);
            else
                belt.Box(OnBelt(1f, BatonRing, -.020f, .020f), new Vector3(.020f, .018f, .040f), .004f, Metal);
            Rigid(belt.Build("Cinturón de servicio"), hips);
            // Donde cuelga la porra enfundada (GuardAssets la pone ahí); el guardia la saca con la mano derecha.
            if (!police) NewChild(hips, "Funda_Porra", OnBelt(1f, BatonRing, -.020f, .036f) + Vector3.right * .022f);

            AddCap();
            var wrist = Bone(HumanBodyBones.RightHand);
            var grip = NewChild(wrist, "Grip_R6_Uniforme", Vector3.zero);
            var palm = RigBones.PalmPose(wrist);
            grip.SetPositionAndRotation(palm.position, palm.rotation);

            Vector3 Local(Transform bone) => frame.InverseTransformPoint(bone.position);

            // Medio ancho del torso a esa altura: los vértices dentro de los hombros, sin los brazos (están más afuera).
            float Fitted(float height, float limit)
            {
                var sides = cloud.Where(v => Mathf.Abs(v.y - height) < .02f && Mathf.Abs(v.x - centerX) < width * .97f)
                    .Select(v => Mathf.Abs(v.x - centerX)).OrderBy(x => x).ToArray();
                if (sides.Length < 12) return limit;
                return Mathf.Clamp(sides[sides.Length * 97 / 100] - .004f, width * .62f, limit);
            }

            Ring At(float height, float halfWidth, float shape)
            {
                var slice = cloud.Where(v => Mathf.Abs(v.y - height) < .035f && Mathf.Abs(v.x - centerX) <= halfWidth * .69f)
                    .Select(v => v.z).OrderBy(z => z).ToArray();
                // Extremos casi completos (percentil 1 y 99): omóplatos y barriga quedan dentro de la tela.
                int low = slice.Length / 100, high = Mathf.Max(0, slice.Length * 99 / 100 - 1);
                float center = slice.Length < 8 ? Local(spine).z : (slice[low] + slice[high]) * .5f;
                float depth = slice.Length < 8 ? .13f : (slice[high] - slice[low]) * .5f;
                // Holgura justa sobre la camisa: con más el chaleco parecía una tabla separada del cuerpo.
                return new Ring(new Vector3(centerX, height, center), halfWidth + .010f, Mathf.Max(.075f, depth) + .010f,
                    Mathf.Max(shape, .72f));
            }

            Transform NewChild(Transform parent, string name, Vector3 position)
            {
                var child = new GameObject(name).transform;
                child.SetPositionAndRotation(frame.TransformPoint(position), frame.rotation);
                child.SetParent(parent, true);
                return child;
            }

            void Rigid(Mesh mesh, Transform parent)
            {
                var item = NewChild(parent, mesh.name, Vector3.zero);
                AssetDatabase.CreateAsset(mesh, asset + "_" + mesh.name.Replace(' ', '_') + ".asset");
                item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                item.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
            }

            void Dress(Mesh mesh)
            {
                var bones = new[] { hips, spine, chest };
                var item = NewChild(frame, mesh.name, Vector3.zero);
                mesh.bindposes = bones.Select(bone => bone.worldToLocalMatrix * item.localToWorldMatrix).ToArray();
                mesh.boneWeights = mesh.vertices.Select(v =>
                {
                    float t = Mathf.InverseLerp(waist, collar, v.y);
                    int index = t < .44f ? 0 : 1;
                    float blend = index == 0 ? Mathf.SmoothStep(0f, 1f, t / .44f)
                        : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.44f, .78f, t));
                    return new BoneWeight { boneIndex0 = index, weight0 = 1f - blend, boneIndex1 = index + 1, weight1 = blend };
                }).ToArray();
                AssetDatabase.CreateAsset(mesh, asset + "_Prenda3D.asset");
                var cloth = item.gameObject.AddComponent<SkinnedMeshRenderer>();
                cloth.bones = bones;
                cloth.rootBone = frame;
                cloth.sharedMesh = mesh;
                cloth.sharedMaterials = materials;
                var bounds = mesh.bounds;
                bounds.Expand(.16f);
                cloth.localBounds = bounds;
            }

            void AddCap()
            {
                float top = cloud.Max(p => p.y);
                Vector3 h = Local(head);
                var scalp = cloud.Where(p => p.y >= top - .085f && Mathf.Abs(p.x - h.x) < .16f).ToArray();
                if (scalp.Length == 0) throw new InvalidOperationException($"{uniform.name}: no se encontró la coronilla.");
                float frontZ = scalp.Max(p => p.z), backZ = scalp.Min(p => p.z);
                float hatWidth = Mathf.Clamp(scalp.Max(p => Mathf.Abs(p.x - h.x)) + .008f, .087f, .119f);
                float hatDepth = Mathf.Clamp((frontZ - backZ) * .5f + .009f, .084f, .127f);
                Vector3 band = new Vector3(h.x, top - .067f, (frontZ + backZ) * .5f);
                var cap = new CityUniformGeometry(materials.Length);
                float height = police ? .083f : .078f;
                cap.Loft(new[] { Hat(0f, 1f), Hat(.018f, 1.02f), Hat(.035f, police ? 1.09f : 1.01f),
                    Hat(height * .79f, police ? .97f : .76f), Hat(height, police ? .67f : .36f), Hat(height + .004f, .17f) }, 24, Cloth);
                cap.Loft(new[] { Hat(.003f, 1.005f), Hat(.014f, 1.033f) }, 24, Trim, close: false);
                cap.Visor(band, hatWidth, hatDepth, police ? .068f : .080f, Polymer);
                Shield(cap, band + new Vector3(0f, .036f, hatDepth * 1.06f), police ? .020f : .014f, .021f);
                if (glasses) AddGlasses(cap);
                Rigid(cap.Build(police ? "Gorra policial" : "Gorra de seguridad"), head);

                Ring Hat(float lift, float scale) => new Ring(band + Vector3.up * lift, hatWidth * scale,
                    hatDepth * scale, police ? .82f : 1f);
            }

            // Lentes oscuros de seguridad: cristales grandes y brillantes con marco fino.
            void AddGlasses(CityUniformGeometry cap)
            {
                Vector3 a = Local(Bone(HumanBodyBones.LeftEye)), b = Local(Bone(HumanBodyBones.RightEye));
                float gap = Mathf.Abs(a.x - b.x);
                float frontDepth = Mathf.Max(a.z, b.z) + .024f;
                float lensWidth = gap * .92f;
                foreach (Vector3 eye in new[] { a, b })
                {
                    var lens = new Vector3(eye.x, eye.y - .003f, frontDepth);
                    cap.Box(lens + Vector3.forward * .001f, new Vector3(lensWidth, .036f, .006f), .005f, Lens);
                    cap.Box(lens + Vector3.up * .019f, new Vector3(lensWidth + .004f, .005f, .008f), .001f, Polymer);
                    float side = Mathf.Sign(eye.x - (a.x + b.x) * .5f);
                    var temple = lens + new Vector3(side * lensWidth * .46f, .005f, -.036f);
                    cap.Box(temple, new Vector3(.007f, .008f, .067f), .002f, Polymer);
                }
                var bridge = (a + b) * .5f;
                bridge.z = frontDepth + .001f;
                cap.Box(bridge, new Vector3(gap - lensWidth + .004f, .005f, .005f), .001f, Polymer);
            }
        }

        private static void Shield(CityUniformGeometry mesh, Vector3 center, float radius, float height)
        {
            mesh.Loft(new[]
            {
                new Ring(center - Vector3.up * (height * .5f), radius * .24f, .003f),
                new Ring(center - Vector3.up * (height * .28f), radius * .65f, .004f),
                new Ring(center + Vector3.up * (height * .34f), radius, .005f, .65f),
                new Ring(center + Vector3.up * (height * .5f), radius * .86f, .003f)
            }, 10, Metal);
        }

        private static Material[] Materials(string destination, bool police)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit) throw new InvalidOperationException("Falta URP Lit para los uniformes.");
            string role = police ? "Policía" : "Seguridad";
            return new[]
            {
                Build(role + "_Tela", police ? new Color(.065f, .145f, .245f) : new Color(.085f, .10f, .096f), .25f, 0f, true),
                Build(role + "_Ribete", police ? new Color(.035f, .074f, .13f) : new Color(.77f, .57f, .20f), .32f, 0f, false),
                Build(role + "_Insignia", police ? new Color(.55f, .65f, .71f) : new Color(.65f, .48f, .23f), .46f, .61f, false),
                Build("Equipo_Polimero", new Color(.055f, .065f, .073f), .32f, 0f, false),
                Build("Lente_Oscuro", new Color(.012f, .014f, .018f), .93f, .35f, false)
            };

            Material Build(string name, Color color, float smoothness, float metal, bool textile)
            {
                string path = destination + "/Materials/" + name + ".mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing) return existing;
                var material = new Material(lit) { name = name, enableInstancing = true };
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", smoothness);
                material.SetFloat("_Metallic", metal);
                if (textile)
                {
                    var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(City25SurfaceLook.Root + "/Textil_Normal.png");
                    material.SetTexture("_BumpMap", normal);
                    material.SetFloat("_BumpScale", .27f);
                    if (normal) material.EnableKeyword("_NORMALMAP");
                }
                AssetDatabase.CreateAsset(material, path);
                return material;
            }
        }
    }
}
