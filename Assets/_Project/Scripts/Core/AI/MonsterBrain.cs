namespace ProjectJ.Core.AI
{
    public enum MonsterState
    {
        Idle,
        Chase,
        Attack,
        Return,
        Dead,
    }

    public struct MonsterSenses
    {
        public bool IsDead;
        public bool HasTarget;
        public float DistanceToTarget;
        public float DistanceFromHome;
        /// <summary>Hit by an enemy recently: fights back even from outside its aggro range (ranged attackers).</summary>
        public bool Provoked;
    }

    public struct MonsterTuning
    {
        public float AggroRange;
        public float AttackRange;
        /// <summary>Max distance from spawn before giving up the chase.</summary>
        public float LeashRange;

        public static MonsterTuning Default => new MonsterTuning { AggroRange = 6f, AttackRange = 1.5f, LeashRange = 12f };
    }

    /// <summary>Pure state decision for a basic melee monster. The controller acts on the result.</summary>
    public static class MonsterBrain
    {
        private const float HomeTolerance = 0.5f;

        public static MonsterState Decide(MonsterState current, MonsterSenses senses, MonsterTuning tuning)
        {
            if (senses.IsDead) return MonsterState.Dead;

            if (current == MonsterState.Return)
            {
                return senses.DistanceFromHome <= HomeTolerance ? MonsterState.Idle : MonsterState.Return;
            }

            if (senses.DistanceFromHome > tuning.LeashRange) return MonsterState.Return;

            if (!senses.HasTarget)
            {
                return senses.DistanceFromHome > HomeTolerance ? MonsterState.Return : MonsterState.Idle;
            }

            if (senses.DistanceToTarget <= tuning.AttackRange) return MonsterState.Attack;

            bool engaged = current == MonsterState.Chase || current == MonsterState.Attack;
            if (engaged || senses.Provoked || senses.DistanceToTarget <= tuning.AggroRange) return MonsterState.Chase;

            return MonsterState.Idle;
        }
    }
}
