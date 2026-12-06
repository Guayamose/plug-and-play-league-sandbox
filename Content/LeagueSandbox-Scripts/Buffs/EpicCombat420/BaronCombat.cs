using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
    public class BaronCorrosion420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.SHRED, BuffAddType = BuffAddType.REPLACE_EXISTING, MaxStacks = 100 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.Armor.FlatBonus = -.5f * buff.StackCount;
            StatsModifier.MagicResist.FlatBonus = -.5f * buff.StackCount;
            unit.AddStatModifier(StatsModifier);
        }
    }
    public class VoraciousCorrosion420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            ApiEventManager.OnPreDealDamage.AddListener(this, unit, damage =>
            {
                if (!buff.Elapsed() && damage.Target == buff.SourceUnit && damage.DamageType != DamageType.DAMAGE_TYPE_TRUE)
                    damage.Damage *= .5f;
            });
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }
    public class BaronAcidSlow420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        { StatsModifier.MoveSpeed.PercentBonus = -.5f; unit.AddStatModifier(StatsModifier); }
    }
    public class BaronRearStun420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.STUN, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { buff.SetStatusEffect(StatusFlags.Stunned, true); }
    }
    public class BaronAcidBurn420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.DAMAGE, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff; private AttackableUnit _unit; private float _remaining = 3;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { _buff = buff; _unit = unit; }
        public void OnUpdate(float diff)
        {
            if (_unit.IsDead || _buff.SourceUnit.IsDead || _remaining <= 0) return;
            var seconds = Math.Min(_remaining, diff / 1000f); _remaining -= seconds;
            _unit.TakeDamage(_buff.SourceUnit, _buff.SourceUnit.Stats.AttackDamage.Total * seconds / 3,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PERIODIC, false);
        }
    }
}
