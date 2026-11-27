using System.Collections.Generic;

namespace ProjectJ.Core.Combat
{
    /// <summary>
    /// 침입 경고 state. A new 침입 asks the player (교전 · 귀환 · 무시) and holds 자동 사냥 until answered; no answer within
    /// <see cref="PvpRules.InvasionAnswerSeconds"/> counts as 무시. Being hit afterwards asks again, without holding
    /// 자동 사냥 (반격 keeps working). The same opponent coming back soon (구역 경계 오가기) doesn't ask again.
    /// </summary>
    public sealed class InvasionPrompt
    {
        private enum State
        {
            Hidden,
            Asking,
            AskingAgain,
            Quiet,
        }

        private struct Memory
        {
            public float AskedAt;
            /// <summary>A hit before this time does not ask again.</summary>
            public float QuietUntil;
        }

        private readonly Dictionary<string, Memory> _memory = new Dictionary<string, Memory>();
        private State _state = State.Hidden;
        private string _opponent;
        private float _deadline;

        /// <summary>The warning is on screen.</summary>
        public bool Visible => _state == State.Asking || _state == State.AskingAgain;
        /// <summary>자동 사냥 waits for the answer.</summary>
        public bool HoldsAutoHunt => _state == State.Asking;

        /// <summary>Call every frame with the current invader (null = no 침입).</summary>
        public void Tick(string opponent, float now)
        {
            if (opponent != _opponent)
            {
                _opponent = opponent;
                _state = State.Hidden;
                if (opponent == null) return;
                if (_memory.TryGetValue(opponent, out var m) && now - m.AskedAt < PvpRules.InvasionRewarnSeconds)
                {
                    _state = State.Quiet;
                    return;
                }
                _memory[opponent] = new Memory { AskedAt = now };
                Ask(State.Asking, now);
                return;
            }
            if (Visible && now >= _deadline) Ignore(now);
        }

        /// <summary>The current invader swung at the player.</summary>
        public void Hit(float now)
        {
            if (_state != State.Quiet || now < _memory[_opponent].QuietUntil) return;
            Ask(State.AskingAgain, now);
        }

        /// <summary>무시 (button or timeout). Ignoring the second warning too keeps it quiet for a while.</summary>
        public void Ignore(float now)
        {
            if (!Visible) return;
            if (_state == State.AskingAgain) KeepQuiet(now);
            _state = State.Quiet;
        }

        /// <summary>교전: the player chose to fight, so the hits that follow don't ask again.</summary>
        public void Fight(float now)
        {
            if (!Visible) return;
            KeepQuiet(now);
            _state = State.Quiet;
        }

        /// <summary>귀환: a hit cancels the channel, and then asks again.</summary>
        public void Flee()
        {
            if (Visible) _state = State.Quiet;
        }

        /// <summary>The player died: forget who was already asked about.</summary>
        public void Reset()
        {
            _memory.Clear();
            _opponent = null;
            _state = State.Hidden;
        }

        private void Ask(State state, float now)
        {
            _state = state;
            _deadline = now + PvpRules.InvasionAnswerSeconds;
        }

        private void KeepQuiet(float now)
        {
            var m = _memory[_opponent];
            m.QuietUntil = now + PvpRules.InvasionRewarnSeconds;
            _memory[_opponent] = m;
        }
    }
}
