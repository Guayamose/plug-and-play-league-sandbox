// Adaptation of Chronobreak Converted LeonaSolarBarrier/2 (AGPL-3.0).
using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    public class LeonaSolarBarrier : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _owner;
        private Buff _buff;
        private Spell _spell;
        private Particle _particle;
        private int _rank;
        private bool _exploded;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _owner = (ObjAIBase)unit; _buff = buff; _spell = spell; _rank = spell.CastInfo.SpellLevel;
            UpdateDefenses();
            _particle = AddParticleTarget(_owner, unit, "Leona_SolarBarrier_buf", unit, 6);
            ApiEventManager.OnDeath.AddListener(this, unit, OnDeath);
        }
        private void UpdateDefenses()
        {
            var unit = _owner;
            // Recompute with this buff removed, avoiding recursive amplification.
            StatsModifier.Armor.FlatBonus = 10 + 10 * _rank + .2f * Math.Max(0, unit.Stats.Armor.Total - unit.Stats.Armor.BaseValue);
            StatsModifier.MagicResist.FlatBonus = 10 + 10 * _rank + .2f * Math.Max(0, unit.Stats.MagicResist.Total - unit.Stats.MagicResist.BaseValue);
            unit.AddStatModifier(StatsModifier);
        }
        public void OnUpdate(float diff)
        {
            if (_owner.IsDead) { _buff.DeactivateBuff(); return; }
            _owner.RemoveStatModifier(StatsModifier);
            UpdateDefenses();
            if (_exploded || _buff.TimeElapsed < 3) return;
            _exploded = true;
            var hit = false;
            foreach (var target in GetUnitsInRange(_owner.Position, 450, true))
            {
                if (!Spells.LeonaRules.Enemy(_owner, target) || System.Numerics.Vector2.DistanceSquared(_owner.Position, target.Position) > 450 * 450) continue;
                hit = true;
                target.TakeDamage(_owner, 10 + 50 * _rank + .4f * _owner.Stats.AbilityPower.Total,
                    DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                Spells.LeonaRules.Mark(_spell, target);
            }
            AddParticle(_owner, null, hit ? "Leona_SolarBarrier_nova" : "Leona_SolarBarrier_nova_whiff", _owner.Position, lifetime: 1);
            if (!hit) _buff.DeactivateBuff();
        }
        private void OnDeath(DeathData data) { _buff.DeactivateBuff(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            if (_particle != null) RemoveParticle(_particle);
        }
    }
}
