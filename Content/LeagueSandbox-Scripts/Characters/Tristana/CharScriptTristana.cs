// SPDX-License-Identifier: AGPL-3.0-only
// Data: Riot 4.20.0.315 / DDragon 4.20.1. Behavioral reference:
// Chronobreak 6dcac298 (AGPL v3), Characters/Tristana/Scripts/CharScriptTristana.cs.
// Reimplemented for this server's events; provenance and differences: adc-tristana.md.
using System.Collections.Generic;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptTristana : ICharScript
    {
        private ObjAIBase _owner;
        private readonly StatsModifier _range = new StatsModifier();
        private readonly Dictionary<AttackableUnit, DamageData> _lastDamage = new Dictionary<AttackableUnit, DamageData>();
        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            _owner = owner;
            ApiEventManager.OnLevelUp.AddListener(this, owner, UpdateRange);
            ApiEventManager.OnKill.AddListener(this, owner, ResetJump);
            ApiEventManager.OnAssist.AddListener(this, owner, ResetJump);
            ApiEventManager.OnPreDealDamage.AddListener(this, owner, TrackDamage);
            UpdateRange(owner);
        }
        private void UpdateRange(AttackableUnit unit)
        {
            _owner.RemoveStatModifier(_range);
            _range.Range.FlatBonus = 9 * (_owner.Stats.Level - 1);
            _owner.AddStatModifier(_range);
            // Draw a Bead also extends the two targeted spell ranges.
            if (_owner.Stats.Level > 1)
            {
                _owner.Spells[2].SetOverrideCastRange(_owner.Stats.Range.Total);
                _owner.Spells[3].SetOverrideCastRange(_owner.Stats.Range.Total);
            }
        }
        private void TrackDamage(DamageData damage)
        {
            if (damage.Target == null) return;
            ApiEventManager.OnDeath.RemoveListener(this, damage.Target, Explode);
            if (damage.IsAutoAttack)
            {
                _lastDamage[damage.Target] = damage;
                // The target's real death resolves both champions and minions;
                // also release records when somebody else finishes the target.
                ApiEventManager.OnDeath.AddListener(this, damage.Target, Explode);
            }
            else _lastDamage.Remove(damage.Target);
        }
        private void ResetJump(DeathData death)
        {
            if (death.Unit is Champion && death.Unit.Team != _owner.Team && !_owner.IsDead
                && _owner.Spells[1].CastInfo.SpellLevel > 0) _owner.Spells[1].SetCooldown(0, true);
        }
        private void Explode(DeathData death)
        {
            ApiEventManager.OnDeath.RemoveListener(this, death.Unit, Explode);
            if (!_lastDamage.TryGetValue(death.Unit, out var damage)) return;
            _lastDamage.Remove(death.Unit);
            var rank = _owner.Spells[2].CastInfo.SpellLevel;
            if (rank < 1 || !damage.IsAutoAttack || death.Killer != _owner || death.Unit.Team == _owner.Team) return;
            if (!(death.Unit is Champion) && !(death.Unit is Minion)) return;
            if (death.Unit is Minion minion && minion.IsWard) return;
            foreach (var target in GetUnitsInRange(death.Unit.Position, 300, true))
            {
                if (!Spells.TristanaRules.Enemy(_owner, target)) continue;
                target.TakeDamage(_owner, Spells.TristanaRules.EPassive(rank, _owner.Stats.AbilityPower.Total),
                    DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
            }
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell = null)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            owner.RemoveStatModifier(_range);
            owner.Spells[2].SetOverrideCastRange(0);
            owner.Spells[3].SetOverrideCastRange(0);
            _lastDamage.Clear();
        }
    }
}

