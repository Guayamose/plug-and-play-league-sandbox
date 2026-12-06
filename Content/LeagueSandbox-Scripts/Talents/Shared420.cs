using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

namespace Talents
{
    public abstract class SharedFlatTalent : ITalentScript
    {
        protected abstract void Configure(StatsModifier modifier, byte rank);
        public void OnActivate(ObjAIBase owner, byte rank)
        {
            var modifier = new StatsModifier(); Configure(modifier, rank); owner.AddStatModifier(modifier);
        }
    }
    public class Talent_4112 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.AttackSpeed.FlatBonus = .0125f * rank; } }
    public class Talent_4113 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.CooldownReduction.FlatBonus = .0125f * rank; } }
    public class Talent_4133 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.AbilityPower.FlatBonus = 6; } }
    public class Talent_4143 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.AbilityPower.PercentBonus = new[] { .02f, .035f, .05f }[rank - 1]; } }
    public class Talent_4152 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.ArmorPenetration.PercentBonus = .02f * rank; m.MagicPenetration.PercentBonus = .02f * rank; } }
    public class Talent_4212 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.HealthRegeneration.FlatBonus = .2f * rank; } }
    public class Talent_4233 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.Armor.FlatBonus = new[] { 2f, 3.5f, 5f }[rank - 1]; } }
    public class Talent_4234 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.MagicResist.FlatBonus = new[] { 2f, 3.5f, 5f }[rank - 1]; } }
    public class Talent_4242 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.SlowResistPercent = .1f; } }
    public class Talent_4331 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.GoldPerSecond.FlatBonus = .1f * rank; } }
    public class Talent_4333 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.LifeSteal.FlatBonus = .01f * rank; m.SpellVamp.FlatBonus = .01f * rank; } }
    public class Talent_4343 : SharedFlatTalent { protected override void Configure(StatsModifier m, byte rank) { m.ManaPoints.PercentBonus = new[] { .02f, .035f, .05f }[rank - 1]; } }
    public class Talent_4342 : ITalentScript { public void OnActivate(ObjAIBase owner, byte rank) { owner.Stats.Gold += 40; } }
}
