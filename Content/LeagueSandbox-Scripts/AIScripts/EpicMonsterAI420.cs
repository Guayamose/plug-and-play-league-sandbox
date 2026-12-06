using System;
using System.Linq;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace AIScripts
{
    // Epic encounters never inherit a normal camp's instant full-health reset.
    public class EpicMonsterAI420 : IAIScript
    {
        public AIScriptMetaData AIScriptMetaData { get; set; } = new AIScriptMetaData();
        public bool IsInCombat { get; private set; }
        public bool IsResetting { get; private set; }
        private Monster _owner;
        private Vector2 _home;
        private float _scan, _empty;
        private bool _baron;

        public void OnActivate(ObjAIBase owner)
        {
            _owner = (Monster)owner; _home = owner.Position; _baron = owner.Model == "SRU_Baron";
            ApiEventManager.OnTakeDamage.AddListener(this, owner, Damage);
            ApiEventManager.OnDeath.AddListener(this, owner, death => ApiEventManager.RemoveAllListenersForOwner(this));
        }
        private bool Legal(AttackableUnit unit)
        {
            return unit != null && !unit.IsDead && unit.Team != _owner.Team
                && (unit is Champion || (unit is Minion minion && minion.Owner is Champion))
                && unit.Status.HasFlag(StatusFlags.Targetable) && unit.GetIsTargetableToTeam(_owner.Team)
                && !UnitIsProtectionActive(unit) && UnitHasVision(_owner, unit);
        }
        private void Damage(DamageData damage)
        {
            if (_owner.IsDead || IsResetting || damage.PostMitigationDamage <= 0 || !Legal(damage.Attacker)) return;
            IsInCombat = true; _empty = 0;
            if (!Legal(_owner.TargetUnit)) _owner.SetTargetUnit(damage.Attacker, true);
        }
        public void OnUpdate(float diff)
        {
            if (_owner == null || _owner.IsDead) return;
            if (IsResetting)
            {
                _owner.SetTargetUnit(null);
                _owner.Stats.CurrentHealth = Math.Min(_owner.Stats.HealthPoints.Total,
                    _owner.Stats.CurrentHealth + _owner.Stats.HealthPoints.Total * .125f * diff / 1000f);
                if (!_baron && Vector2.DistanceSquared(_owner.Position, _home) > 25f * 25f)
                    _owner.SetPathTrueEnd(_home);
                else if (_owner.Stats.CurrentHealth >= _owner.Stats.HealthPoints.Total)
                { IsResetting = false; _empty = 0; }
                return;
            }
            if (!IsInCombat) return;
            _scan -= diff;
            if (_scan > 0) return;
            _scan = 250;
            float radius = _baron ? 1000f : 1150f;
            var nearest = GetUnitsInRangeOld(_home, radius, true).Where(Legal)
                .OrderBy(x => Vector2.DistanceSquared(x.Position, _owner.Position)).ThenBy(x => x.NetId).FirstOrDefault();
            if (nearest == null || (!_baron && Vector2.DistanceSquared(_home, _owner.Position) > 850f * 850f))
            {
                _owner.SetTargetUnit(null); _empty += 250;
                if (_empty >= 1000) { IsInCombat = false; IsResetting = true; }
                return;
            }
            _empty = 0;
            // Baron always chooses the closest tank, allowing deliberate aggro swaps.
            if (_owner.TargetUnit != nearest) _owner.SetTargetUnit(nearest, true);
        }
    }
}
