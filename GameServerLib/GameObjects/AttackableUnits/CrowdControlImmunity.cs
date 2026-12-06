using System;

namespace LeagueSandbox.GameServer.GameObjects.AttackableUnits
{
    public enum CrowdControlImmunityType
    {
        Displacement,
        All
    }

    /// <summary>A scoped immunity; disposing one source preserves other sources.</summary>
    public sealed class CrowdControlImmunity : IDisposable
    {
        private Action _remove;
        public CrowdControlImmunityType Type { get; }
        internal CrowdControlImmunity(CrowdControlImmunityType type, Action remove)
        {
            Type = type;
            _remove = remove;
        }
        public void Dispose()
        {
            var remove = _remove;
            _remove = null;
            remove?.Invoke();
        }
    }
}
