using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Alarma.DevBridge.Editor
{
    // Diagnóstico del puente: cada cuadro compara el largo de los segmentos del esqueleto (brazo, antebrazo, muslo,
    // pierna, columna, cuello, hombros) de todos los humanoides con el largo que tenían al empezar. Un hueso que se
    // estira o se encoge más de un 2 % delata una animación o un IK roto.
    internal static class StretchMonitor
    {
        private static readonly (HumanBodyBones from, HumanBodyBones to)[] Segments =
        {
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm), (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
            (HumanBodyBones.Hips, HumanBodyBones.Spine), (HumanBodyBones.Spine, HumanBodyBones.Chest),
            (HumanBodyBones.Neck, HumanBodyBones.Head), (HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg),
        };

        private sealed class Body
        {
            public Animator animator;
            public Transform[] a, b;
            public float[] rest, worst;
            public float[] worstRatio;
        }

        private static readonly List<Body> bodies = new();

        internal static void Start()
        {
            bodies.Clear();
            foreach (var animator in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!animator.isHuman || animator.avatar == null) continue;
                var body = new Body { animator = animator, a = new Transform[Segments.Length], b = new Transform[Segments.Length],
                    rest = new float[Segments.Length], worstRatio = Enumerable.Repeat(1f, Segments.Length).ToArray() };
                for (int i = 0; i < Segments.Length; i++)
                {
                    body.a[i] = animator.GetBoneTransform(Segments[i].from);
                    body.b[i] = animator.GetBoneTransform(Segments[i].to);
                    body.rest[i] = Length(body, i);
                }
                bodies.Add(body);
            }
            EditorApplication.update -= Sample;
            EditorApplication.update += Sample;
        }

        private static float Length(Body body, int i)
            => body.a[i] && body.b[i] ? Vector3.Distance(body.a[i].position, body.b[i].position) / Mathf.Max(1e-4f, body.animator.transform.lossyScale.y) : 0f;

        private static void Sample()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Sample; return; }
            foreach (var body in bodies)
            {
                if (!body.animator || !body.animator.isActiveAndEnabled) continue;
                for (int i = 0; i < Segments.Length; i++)
                {
                    if (body.rest[i] <= 1e-4f) continue;
                    float ratio = Length(body, i) / body.rest[i];
                    if (Mathf.Abs(ratio - 1f) > Mathf.Abs(body.worstRatio[i] - 1f)) body.worstRatio[i] = ratio;
                }
            }
        }

        internal static string Report()
        {
            var text = new StringBuilder("estiramiento: " + bodies.Count + " humanoides\n");
            var rows = bodies.Where(b => b.animator)
                .SelectMany(b => Enumerable.Range(0, Segments.Length).Select(i => (b, i, dev: Mathf.Abs(b.worstRatio[i] - 1f))))
                .OrderByDescending(r => r.dev).Take(15);
            foreach (var (b, i, dev) in rows)
                text.AppendLine($"  {b.animator.transform.root.name}/{b.animator.name} {Segments[i].from}->{Segments[i].to}: x{b.worstRatio[i]:F3}");
            int broken = bodies.Count(b => b.animator && b.worstRatio.Any(r => Mathf.Abs(r - 1f) > .02f));
            text.Append("con algún segmento fuera de ±2 %: " + broken);
            return text.ToString();
        }
    }
}
