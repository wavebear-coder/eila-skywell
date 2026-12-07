using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>각성 퀘스트: opening notices and completing a stage (1차 = Lv.30 레이드, 2차 = 전용 인스턴스 보스).</summary>
    public sealed partial class PrototypeBootstrap
    {
        public AwakeningTrialController AwakeningTrial { get; private set; }

        private static readonly Color AwakeningColor = new Color(1f, 0.82f, 0.3f);

        private PlayerProgression PlayerGrowth => Player != null ? Player.GetComponent<PlayerProgression>() : null;

        /// <summary>Stage (1 · 2) whose quest the playing character can do now, or 0.</summary>
        public int PendingAwakening
        {
            get
            {
                var p = PlayerGrowth;
                return p != null ? AwakeningRules.PendingStage(p.Progress) : 0;
            }
        }

        public static string AwakeningGoal(int stage) =>
            stage >= 2 ? "각성의 시험 보스 처치 (메뉴 ▸ 각성)" : "Lv.30 이상 레이드 1회 클리어";

        /// <summary>Completes <paramref name="stage"/> if its quest is open. False otherwise.</summary>
        public bool TryAwaken(int stage)
        {
            var p = PlayerGrowth;
            if (p == null || stage != PendingAwakening || !p.Awaken(stage)) return false;
            Notice?.Invoke($"{stage}차 각성! 「{AwakeningCatalog.Name(p.Class.Id, stage)}」 — {AwakeningCatalog.Passive(p.Class.Id, stage)}", AwakeningColor);
            DamageNumberSpawner.ShowText(p.transform.position + Vector3.up * 0.6f, $"{stage}차 각성!", AwakeningColor, 1.5f, 2f);
            GroundEffect.Spawn(p.transform.position, 4f, AwakeningColor, 1.2f);
            AnnounceAwakeningQuest();
            MarkDirty();
            return true;
        }

        private void AnnounceAwakeningQuest()
        {
            int stage = PendingAwakening;
            if (stage > 0) Notice?.Invoke($"[각성] {stage}차 각성 퀘스트: {AwakeningGoal(stage)}", AwakeningColor);
        }

        private void OnAwakeningLevelUp(int level)
        {
            int stage = PendingAwakening;
            if (stage > 0 && level == AwakeningRules.LevelOf(stage)) AnnounceAwakeningQuest();
        }
    }
}
