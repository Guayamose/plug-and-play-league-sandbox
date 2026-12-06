// Adapted from Jorge 74f9720 (CharScriptWarwick/WarwickPassive).
// Formula and impact timing corrected for the pre-rework 4.20 kit.
using System;
using System.Collections.Generic;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

namespace CharScripts
{
    public class CharScriptWarwick : ICharScript
    {
        private ObjAIBase _owner;
        private readonly Dictionary<AttackableUnit, (int stacks, float remaining)> _stacks = new();
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner;
            ApiEventManager.OnHitUnit.AddListener(this, owner, OnHit);
        }
        private void OnHit(DamageData hit)
        {
            if (_owner.IsDead || !hit.IsAutoAttack || hit.Target is not ObjAIBase || hit.Target is BaseTurret || hit.Target.IsDead
                || hit.Target.Team == _owner.Team || hit.DamageResultType == DamageResultType.RESULT_MISS
                || hit.DamageResultType == DamageResultType.RESULT_DODGE) return;
            var target = hit.Target;
            var count = _stacks.TryGetValue(target, out var old) ? Math.Min(3, old.stacks + 1) : 1;
            _stacks[target] = (count, 4000);
            // The historical curve grows by .5 through level 9, then by 1.
            var level = Math.Clamp((int)_owner.Stats.Level, 1, 18);
            var damage = (level <= 9 ? 2.5f + .5f * level : level - 2f) * count;
            var result = target.TakeDamage(_owner, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PROC, false);
            _owner.TakeHeal(_owner, result.HealthDamage);
        }
        public void OnUpdate(float diff)
        {
            if (_owner.IsDead) { _stacks.Clear(); return; }
            foreach (var target in _stacks.Keys.ToArray())
            {
                var value = _stacks[target];
                if (target.IsDead || value.remaining <= diff) _stacks.Remove(target);
                else _stacks[target] = (value.stacks, value.remaining - diff);
            }
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            _stacks.Clear();
        }
    }
}
