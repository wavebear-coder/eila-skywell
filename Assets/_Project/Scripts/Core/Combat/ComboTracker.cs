using System;

namespace ProjectJ.Core.Combat
{
    /// <summary>
    /// Blade Dancer combo (GDD §4): chaining *different* builder skills raises the stage (up to MaxStage)
    /// within a time window. A finisher consumes the stage for a damage bonus.
    /// Repeating the same builder twice in a row does not raise the stage but refreshes the window.
    /// </summary>
    public sealed class ComboTracker
    {
        public int MaxStage { get; }
        public float Window { get; }
        public float BonusPerStage { get; }

        private int _stage;
        private string _lastBuilder;
        private float _expiresAt = float.NegativeInfinity;

        public ComboTracker(int maxStage = 3, float window = 3f, float bonusPerStage = 0.5f)
        {
            if (maxStage < 1) throw new ArgumentOutOfRangeException(nameof(maxStage));
            MaxStage = maxStage;
            Window = window;
            BonusPerStage = bonusPerStage;
        }

        public int GetStage(float now)
        {
            if (now > _expiresAt) Clear();
            return _stage;
        }

        public void RegisterBuilder(string skillId, float now)
        {
            if (now > _expiresAt) Clear();

            if (_lastBuilder != skillId)
            {
                _stage = Math.Min(MaxStage, _stage + 1);
                _lastBuilder = skillId;
            }
            _expiresAt = now + Window;
        }

        /// <summary>Consumes the combo and returns the finisher multiplier: 1 + stage × BonusPerStage.</summary>
        public float ConsumeFinisher(float now)
        {
            int stage = GetStage(now);
            Clear();
            return 1f + stage * BonusPerStage;
        }

        private void Clear()
        {
            _stage = 0;
            _lastBuilder = null;
            _expiresAt = float.NegativeInfinity;
        }
    }
}
