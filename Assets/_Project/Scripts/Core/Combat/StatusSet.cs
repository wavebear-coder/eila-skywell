using System;

namespace ProjectJ.Core.Combat
{
    public enum StatusKind
    {
        None = 0,
        /// <summary>Movement speed × (1 − magnitude).</summary>
        Slow,
        /// <summary>Cannot move; can still attack.</summary>
        Root,
        /// <summary>Cannot move or act.</summary>
        Stun,
        /// <summary>Attacks from <see cref="StatusSet.Source"/> get +magnitude crit chance.</summary>
        Mark,
        /// <summary>Attack × (1 + magnitude).</summary>
        AttackUp,
        /// <summary>힘의 물약: Attack × (1 + magnitude), stacks with <see cref="AttackUp"/>.</summary>
        StrengthUp,
        /// <summary>명중의 물약: + magnitude to hit (offsets the target's evasion).</summary>
        AccuracyUp,
        /// <summary>회피의 물약: + magnitude chance to dodge attacks.</summary>
        EvasionUp,
        /// <summary>방어의 물약: Defense × (1 + magnitude).</summary>
        DefenseUp,
        /// <summary>도발: must attack <see cref="StatusSet.Source"/> (방벽수 도발의 함성). Not a control effect — never resisted.</summary>
        Taunt,
        /// <summary>밀쳐내기: pushes the target magnitude metres away from the source (one-off, no duration). Resisted like a control effect; raid bosses are immune.</summary>
        Knockback,
        /// <summary>피해 감소 (각성 스킬): incoming damage × (1 − magnitude), on top of equipment.</summary>
        DamageDown,
        /// <summary>공격 속도 증가: basic-attack interval ÷ (1 + magnitude).</summary>
        AttackSpeedUp,
        /// <summary>쿨타임 감소: cooldowns started meanwhile × (1 − magnitude), on top of equipment.</summary>
        CooldownDown,
        /// <summary>치명타 확률 증가: + magnitude crit chance.</summary>
        CritUp,
        /// <summary>반사: reflects magnitude × the damage taken back to the attacker.</summary>
        Reflect,
    }

    /// <summary>
    /// Timed status effects on one combatant (GDD §6). One instance per kind; re-applying refreshes to the
    /// longer duration and the stronger magnitude. Time is injected for testability.
    /// </summary>
    public sealed class StatusSet
    {
        private static readonly int KindCount = Enum.GetValues(typeof(StatusKind)).Length;
        private readonly float[] _until = new float[KindCount];
        private readonly float[] _magnitude = new float[KindCount];
        private readonly object[] _source = new object[KindCount];

        public void Apply(StatusKind kind, float now, float duration, float magnitude = 0f, object source = null)
        {
            if (kind == StatusKind.None || duration <= 0f) return;
            int i = (int)kind;
            bool active = now < _until[i];
            _until[i] = Math.Max(active ? _until[i] : 0f, now + duration);
            _magnitude[i] = active ? Math.Max(_magnitude[i], magnitude) : magnitude;
            _source[i] = source ?? (active ? _source[i] : null);
        }

        public bool Has(StatusKind kind, float now) => kind != StatusKind.None && now < _until[(int)kind];

        public float Magnitude(StatusKind kind, float now) => Has(kind, now) ? _magnitude[(int)kind] : 0f;

        public object Source(StatusKind kind, float now) => Has(kind, now) ? _source[(int)kind] : null;

        public float Remaining(StatusKind kind, float now) => Has(kind, now) ? _until[(int)kind] - now : 0f;

        public bool CanMove(float now) => !Has(StatusKind.Root, now) && !Has(StatusKind.Stun, now);
        public bool CanAct(float now) => !Has(StatusKind.Stun, now);
        public float SpeedFactor(float now) => Math.Max(0f, 1f - Magnitude(StatusKind.Slow, now));

        public void Clear()
        {
            Array.Clear(_until, 0, KindCount);
            Array.Clear(_magnitude, 0, KindCount);
            Array.Clear(_source, 0, KindCount);
        }
    }
}
