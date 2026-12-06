using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// 밀쳐내기: slides a combatant away from the source over a short time. Moves through the CharacterController, so walls stop
    /// it, and never leaves the raid arena. Raid bosses are filtered out before this is reached (<see cref="CombatService.ApplyStatus"/>).
    /// </summary>
    public sealed class KnockbackMotion : MonoBehaviour
    {
        /// <summary>Seconds a push takes.</summary>
        public const float Duration = 0.2f;

        private CharacterController _body;
        private Vector3 _direction;
        private float _remaining, _speed;

        public static void Begin(Combatant target, Combatant source, float distance)
        {
            if (target == null || target.IsDead || distance <= 0f) return;
            var body = target.GetComponent<CharacterController>();
            if (body == null || !body.enabled) return;
            Vector3 dir = source != null ? CombatService.FlatDirection(source.transform.position, target.transform.position) : Vector3.zero;
            if (dir == Vector3.zero) dir = source != null ? source.Facing : -target.Facing;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return;
            if (!target.TryGetComponent<KnockbackMotion>(out var motion)) motion = target.gameObject.AddComponent<KnockbackMotion>();
            motion._body = body;
            motion._direction = dir.normalized;
            motion._remaining = distance;
            motion._speed = distance / Duration;
        }

        /// <summary>True while a push is under way.</summary>
        public bool IsActive => _remaining > 0f;

        private void Update()
        {
            if (_remaining <= 0f || _body == null || !_body.enabled) return;
            float step = Mathf.Min(_remaining, _speed * Time.deltaTime);
            Vector3 before = transform.position;
            if (!RaidHazard.InsideArena(before + _direction * step))
            {
                _remaining = 0f;
                return;
            }
            _body.Move(_direction * step);
            float moved = Vector3.Distance(new Vector3(before.x, 0f, before.z), new Vector3(transform.position.x, 0f, transform.position.z));
            _remaining = moved < step * 0.5f ? 0f : _remaining - step; // blocked by a wall: the push ends
        }
    }
}
