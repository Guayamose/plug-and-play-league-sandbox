// Logic adapted from Chronobreak AGPL-3.0 (6dcac298), SeismicShardBuff,
// ObduracyBuff and LandslideDebuff. API/lifetimes rewritten for this engine.
// Formula data provenance: docs/champions/top-malphite.md.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    public abstract class MalphiteTimedBuff : IBuffGameScript
    {
        protected AttackableUnit Unit;
        protected Buff Self;
        public abstract BuffScriptMetaData BuffMetaData { get; }
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public virtual void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { Unit = unit; Self = buff; }
        public void OnUpdate(float diff) { if (Unit.IsDead) Self.DeactivateBuff(); }
    }
    public class SeismicShardBuff : MalphiteTimedBuff
    {
        public override BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public override void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            base.OnActivate(unit, buff, spell);
            var ratio = .11f + .03f * spell.CastInfo.SpellLevel; var amount = unit.GetMoveSpeed() * ratio;
            StatsModifier.MoveSpeed.PercentBonus = -ratio;
            unit.AddStatModifier(StatsModifier);
            var speed = AddBuff("SeismicShardSpeed", 4, 1, spell, buff.SourceUnit, buff.SourceUnit);
            if (speed != null && speed.BuffScript is SeismicShardSpeed boost) boost.SetAmount(amount);
        }
    }
    public class SeismicShardSpeed : MalphiteTimedBuff
    {
        public override BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.HASTE, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public void SetAmount(float amount)
        {
            StatsModifier.MoveSpeed.FlatBonus = amount;
            Unit.AddStatModifier(StatsModifier);
        }
    }
    public class MalphiteDamageBuff : MalphiteTimedBuff
    {
        public override BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public override void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            base.OnActivate(unit, buff, spell);
            var bonus = .15f + .05f * spell.CastInfo.SpellLevel;
            StatsModifier.AttackDamage.FlatBonus = unit.Stats.AttackDamage.Total * bonus;
            StatsModifier.Armor.FlatBonus = unit.Stats.Armor.Total * bonus;
            unit.AddStatModifier(StatsModifier);
            AddParticleTarget(buff.SourceUnit, unit, "Malphite_Enrage_glow.troy", unit, buff.Duration);
        }
    }
    public class LandslideDebuff : MalphiteTimedBuff
    {
        public override BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public override void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            base.OnActivate(unit, buff, spell);
            StatsModifier.AttackSpeed.PercentBonus = -(.25f + .05f * spell.CastInfo.SpellLevel);
            unit.AddStatModifier(StatsModifier);
        }
    }
}



