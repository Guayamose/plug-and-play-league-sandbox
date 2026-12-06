using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    internal class Burning : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; set; } = new BuffScriptMetaData
        {
            BuffType = BuffType.DAMAGE,
            BuffAddType = BuffAddType.REPLACE_EXISTING,
        };

        public StatsModifier StatsModifier { get; private set; } = new StatsModifier();

        Buff thisBuff;
        AttackableUnit Unit;
        double elapsedMilliseconds;
        double nextTick = 1000;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            thisBuff  = buff;
            Unit = unit;
        }

        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            ApiEventManager.OnDeath.RemoveListener(this);
        }

        public void OnUpdate(float diff)
        {
            if(thisBuff == null || thisBuff.SourceUnit == null || Unit == null) return;
            var beforeUpdate = thisBuff.TimeElapsed - diff / 1000f;
            elapsedMilliseconds += System.Math.Max(0, System.Math.Min(diff, (thisBuff.Duration - beforeUpdate) * 1000));
            while (elapsedMilliseconds >= nextTick)
            {
                nextTick += 1000;
                Unit.TakeDamage(thisBuff.SourceUnit, (2f + 3f * thisBuff.SourceUnit.Stats.Level) / 3f, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_PERIODIC, false);
            }
        }
    }
    internal class CrestOfCindersSlow420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.SLOW, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            var source = buff.SourceUnit;
            var slow = source.Stats.Level < 6 ? .05f : source.Stats.Level < 11 ? .075f : .1f;
            StatsModifier.MoveSpeed.PercentBonus = -(source.IsMelee ? slow : slow / 2);
            unit.AddStatModifier(StatsModifier);
        }
    }
}
