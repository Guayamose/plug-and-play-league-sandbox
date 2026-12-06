// Adaptation of Chronobreak Converted LeonaSunlight/LeonaSunlightPassive (AGPL-3.0).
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
    public class LeonaSunlight : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private Particle _particle;
        private bool _consumed;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _buff = buff;
            _particle = AddParticleTarget(buff.SourceUnit, unit, unit is Champion ? "Leona_Sunlight_Champion" : "Leona_Sunlight", unit, 3.5f);
            ApiEventManager.OnTakeDamage.AddListener(this, unit, OnDamage);
            ApiEventManager.OnDeath.AddListener(this, unit, OnDeath);
        }
        private void OnDamage(DamageData damage)
        {
            var caster = _buff.SourceUnit;
            if (_consumed || _buff.Elapsed() || damage.Damage <= 0 || damage.DamageResultType == DamageResultType.RESULT_MISS ||
                !(damage.Attacker is Champion ally) || ally == caster || ally.Team != caster.Team || _buff.TargetUnit.IsDead) return;
            _consumed = true;
            _buff.DeactivateBuff();
            var level = Math.Max(1, Math.Min(18, (int)caster.Stats.Level));
            _buff.TargetUnit.TakeDamage(ally, 20 + 15 * ((level - 1) / 2), DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PROC, false);
        }
        private void OnDeath(DeathData data) { _buff.DeactivateBuff(); }
        public void OnUpdate(float diff) { if (_buff.TargetUnit.IsDead) _buff.DeactivateBuff(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            if (_particle != null) RemoveParticle(_particle);
        }
    }
    public class LeonaSunlightPassive : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.AURA, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private int _lastLevel;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { _buff = buff; UpdateTip(); }
        private void UpdateTip()
        {
            var level = Math.Max(1, Math.Min(18, (int)_buff.TargetUnit.Stats.Level));
            if (_lastLevel == level) return;
            _lastLevel = level;
            _buff.SetToolTipVar(2, 20 + 15 * ((level - 1) / 2));
        }
        public void OnUpdate(float diff) { UpdateTip(); }
    }
}
