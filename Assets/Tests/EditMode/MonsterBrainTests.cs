using NUnit.Framework;
using ProjectJ.Core.AI;

namespace ProjectJ.Tests.EditMode
{
    public class MonsterBrainTests
    {
        private static readonly MonsterTuning Tuning = new MonsterTuning { AggroRange = 6f, AttackRange = 1.5f, LeashRange = 12f };

        private static MonsterSenses Senses(bool hasTarget = true, float toTarget = 100f, float fromHome = 0f, bool dead = false) =>
            new MonsterSenses { HasTarget = hasTarget, DistanceToTarget = toTarget, DistanceFromHome = fromHome, IsDead = dead };

        [Test]
        public void Dead_AlwaysDead()
        {
            Assert.AreEqual(MonsterState.Dead, MonsterBrain.Decide(MonsterState.Attack, Senses(dead: true), Tuning));
        }

        [Test]
        public void TargetOutsideAggro_StaysIdle()
        {
            Assert.AreEqual(MonsterState.Idle, MonsterBrain.Decide(MonsterState.Idle, Senses(toTarget: 10f), Tuning));
        }

        [Test]
        public void Provoked_ChasesEvenOutsideAggro()
        {
            var s = Senses(toTarget: 10f);
            s.Provoked = true;
            Assert.AreEqual(MonsterState.Chase, MonsterBrain.Decide(MonsterState.Idle, s, Tuning));
            s.DistanceFromHome = 13f;
            Assert.AreEqual(MonsterState.Return, MonsterBrain.Decide(MonsterState.Chase, s, Tuning), "the leash still wins");
        }

        [Test]
        public void TargetInsideAggro_Chases()
        {
            Assert.AreEqual(MonsterState.Chase, MonsterBrain.Decide(MonsterState.Idle, Senses(toTarget: 5f), Tuning));
        }

        [Test]
        public void TargetInAttackRange_Attacks()
        {
            Assert.AreEqual(MonsterState.Attack, MonsterBrain.Decide(MonsterState.Chase, Senses(toTarget: 1f), Tuning));
        }

        [Test]
        public void AlreadyChasing_KeepsChasingBeyondAggroUntilLeash()
        {
            Assert.AreEqual(MonsterState.Chase, MonsterBrain.Decide(MonsterState.Chase, Senses(toTarget: 9f, fromHome: 8f), Tuning));
        }

        [Test]
        public void BeyondLeash_Returns()
        {
            Assert.AreEqual(MonsterState.Return, MonsterBrain.Decide(MonsterState.Chase, Senses(toTarget: 2f, fromHome: 13f), Tuning));
        }

        [Test]
        public void Returning_IgnoresTargetUntilHome()
        {
            Assert.AreEqual(MonsterState.Return, MonsterBrain.Decide(MonsterState.Return, Senses(toTarget: 1f, fromHome: 3f), Tuning));
            Assert.AreEqual(MonsterState.Idle, MonsterBrain.Decide(MonsterState.Return, Senses(toTarget: 1f, fromHome: 0.2f), Tuning));
        }

        [Test]
        public void NoTarget_AwayFromHome_Returns()
        {
            Assert.AreEqual(MonsterState.Return, MonsterBrain.Decide(MonsterState.Chase, Senses(hasTarget: false, fromHome: 4f), Tuning));
        }
    }
}
