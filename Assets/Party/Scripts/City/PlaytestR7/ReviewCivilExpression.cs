using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Usa los controles faciales que trae la malla CC5.
    [DisallowMultipleComponent]
    public sealed class ReviewCivilExpression : MonoBehaviour
    {
        private const float CloseTime = .075f, OpenTime = .115f;
        private readonly List<(SkinnedMeshRenderer renderer, int lips, int leftLid, int rightLid)> channels = new();
        [SerializeField] private Transform jaw;
        [SerializeField] private Quaternion relaxedJaw;
        [SerializeField] private float relaxedLids;
        [SerializeField] private float lipClosure = 12f;
        private float blinkAt;

        public void UseNeutralJaw(Transform bone, float eyelids = 0f, float lips = 12f)
        {
            jaw = bone;
            if (jaw != null) relaxedJaw = jaw.localRotation;
            relaxedLids = eyelids;
            lipClosure = lips;
        }

        private void Awake()
        {
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null || !renderer.enabled) continue;
                int lips = FindChannel(mesh, "A37_Mouth_Close");
                if (lips < 0) lips = FindChannel(mesh, "Mouth_Close");
                int both = FindChannel(mesh, "Eyes_Blink");
                int left = both >= 0 ? both : FindChannel(mesh, "Eye_Blink_L");
                int right = both >= 0 ? -1 : FindChannel(mesh, "Eye_Blink_R");
                if (lips >= 0 || left >= 0 || right >= 0) channels.Add((renderer, lips, left, right));
            }
            if (channels.Count == 0)
            {
                Debug.LogWarning("[Civil CC5 mapa] La malla carece de controles faciales.", this);
                enabled = false;
            }
            blinkAt = Time.time + 2.1f;
        }

        private void LateUpdate()
        {
            if (jaw != null) jaw.localRotation = relaxedJaw;
            float elapsed = Time.time - blinkAt;
            float eyelids = relaxedLids;
            if (elapsed >= CloseTime + OpenTime)
                blinkAt = Time.time + UnityEngine.Random.Range(2.8f, 5.6f);
            else if (elapsed >= 0f)
                eyelids = Mathf.SmoothStep(relaxedLids, 100f, elapsed < CloseTime
                    ? elapsed / CloseTime : 1f - (elapsed - CloseTime) / OpenTime);

            foreach (var channel in channels)
            {
                if (channel.lips >= 0) channel.renderer.SetBlendShapeWeight(channel.lips, lipClosure);
                if (channel.leftLid >= 0) channel.renderer.SetBlendShapeWeight(channel.leftLid, eyelids);
                if (channel.rightLid >= 0) channel.renderer.SetBlendShapeWeight(channel.rightLid, eyelids);
            }
        }

        private static int FindChannel(Mesh mesh, string name)
        {
            int channel = mesh.GetBlendShapeIndex(name);
            if (channel >= 0) return channel;
            string suffix = "." + name;
            for (int i = 0; i < mesh.blendShapeCount; i++)
                if (mesh.GetBlendShapeName(i).EndsWith(suffix, StringComparison.Ordinal)) return i;
            return -1;
        }
    }
}
