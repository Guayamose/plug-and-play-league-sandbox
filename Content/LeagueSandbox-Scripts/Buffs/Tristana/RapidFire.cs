// Riot 4.20.0.315 rank table; DDragon 4.20.1 supplies the 5-second duration.
// New implementation. See docs/champions/adc-tristana.md for donor differences.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
    public class RapidFire : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            StatsModifier.AttackSpeed.PercentBaseBonus = Spells.TristanaRules.QAttackSpeed(spell.CastInfo.SpellLevel);
            unit.AddStatModifier(StatsModifier);
        }
    }
}
