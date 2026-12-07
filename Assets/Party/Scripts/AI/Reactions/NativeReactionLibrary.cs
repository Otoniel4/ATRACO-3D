using Alarma.AI.CityLife;
using UnityEngine;

namespace Alarma.AI.Reactions
{
    public sealed class NativeReactionLibrary : ScriptableObject
    {
        [SerializeField] private CivilianLocomotion.Clip[] poses;

        public void Configure(CivilianLocomotion.Clip[] clips) => poses = clips;
        internal CivilianLocomotion.Clip Get(ReactionPose pose) => poses[(int)pose];

        internal bool TryGet(ReactionPose pose, out CivilianLocomotion.Clip clip)
        {
            clip = poses != null && (uint)pose < (uint)poses.Length ? Get(pose) : default;
            return clip != null && clip.Duration > 0f;
        }
    }
}
