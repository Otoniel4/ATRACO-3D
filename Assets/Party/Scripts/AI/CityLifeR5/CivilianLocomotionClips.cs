using UnityEngine;

namespace Alarma.AI.CityLife
{
    public sealed class CivilianLocomotionClips : ScriptableObject
    {
        [SerializeField] private CivilianLocomotion.Clip idle, walk, sprint;
        internal CivilianLocomotion.Clip Idle => idle;
        internal CivilianLocomotion.Clip Walk => walk;
        internal CivilianLocomotion.Clip Sprint => sprint;

        public void Configure(CivilianLocomotion.Clip idle, CivilianLocomotion.Clip walk, CivilianLocomotion.Clip sprint)
        {
            this.idle = idle;
            this.walk = walk;
            this.sprint = sprint;
        }
    }
}
