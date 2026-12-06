using System;
using GameServerCore.Enums;

namespace LeagueSandbox.GameServer.GameObjects.AttackableUnits
{
    public enum ShieldType
    {
        Universal,
        Physical,
        Magical
    }

    /// <summary>An independently removable shield with a simulated lifetime.</summary>
    public sealed class DamageShield
    {
        private double _remainingMilliseconds;
        private bool _removed;
        public ShieldType Type { get; }
        public float RemainingAmount { get; private set; }
        public float RemainingDuration => (float)(_remainingMilliseconds / 1000.0);
        public bool IsExpired => _removed || RemainingAmount <= 0 || _remainingMilliseconds <= 0;

        internal DamageShield(float amount, float durationSeconds, ShieldType type)
        {
            if (!float.IsFinite(amount) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (!float.IsFinite(durationSeconds) || durationSeconds < 0) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            if (!Enum.IsDefined(typeof(ShieldType), type)) throw new ArgumentOutOfRangeException(nameof(type));
            Type = type;
            RemainingAmount = amount;
            _remainingMilliseconds = durationSeconds * 1000.0;
        }

        internal void Update(float diff)
        {
            _remainingMilliseconds = Math.Max(0, _remainingMilliseconds - diff);
        }

        internal void Remove() => _removed = true;

        internal float Absorb(float damage, DamageType type)
        {
            if (IsExpired || damage <= 0 ||
                (Type == ShieldType.Physical && type != DamageType.DAMAGE_TYPE_PHYSICAL) ||
                (Type == ShieldType.Magical && type != DamageType.DAMAGE_TYPE_MAGICAL)) return 0;
            var absorbed = Math.Min(RemainingAmount, damage);
            RemainingAmount -= absorbed;
            return absorbed;
        }
    }
}
