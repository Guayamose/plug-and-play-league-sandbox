using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

namespace ItemPassives
{
    // Values independently checked against Riot Data Dragon 4.20.1 item.json.
    // One script per item ID makes these item-specific UNIQUE passives nonstacking.
    public abstract class SharedStatPassive : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        protected abstract void Configure();
        public void OnActivate(ObjAIBase owner) { Configure(); owner.AddStatModifier(StatsModifier); }
    }
    public class ItemID_3031 : SharedStatPassive { protected override void Configure() { StatsModifier.CriticalDamage.FlatBonus = .5f; } }
    public class ItemID_3089 : SharedStatPassive { protected override void Configure() { StatsModifier.AbilityPower.PercentBonus = .3f; } }
    public class ItemID_3035 : SharedStatPassive { protected override void Configure() { StatsModifier.ArmorPenetration.PercentBonus = .35f; } }
    public class ItemID_3135 : SharedStatPassive { protected override void Configure() { StatsModifier.MagicPenetration.PercentBonus = .35f; } }
    // Sorcerer's Shoes3020 already imports its15flat penetration from the bundled data hash.
    public class ItemID_3136 : SharedStatPassive { protected override void Configure() { StatsModifier.MagicPenetration.FlatBonus = 15; } }
    public class ItemID_3134 : SharedStatPassive { protected override void Configure() { StatsModifier.ArmorPenetration.FlatBonus = 10; StatsModifier.CooldownReduction.FlatBonus = .1f; } }
    public class ItemID_3142 : SharedStatPassive { protected override void Configure() { StatsModifier.ArmorPenetration.FlatBonus = 20; StatsModifier.CooldownReduction.FlatBonus = .1f; } }
    public class ItemID_3067 : SharedStatPassive { protected override void Configure() { StatsModifier.CooldownReduction.FlatBonus = .1f; } }
    public class ItemID_3108 : SharedStatPassive { protected override void Configure() { StatsModifier.CooldownReduction.FlatBonus = .1f; } }
    public class ItemID_3024 : SharedStatPassive { protected override void Configure() { StatsModifier.CooldownReduction.FlatBonus = .1f; } }
    public class ItemID_3158 : SharedStatPassive { protected override void Configure() { StatsModifier.CooldownReduction.FlatBonus = .15f; } }
    public class ItemID_3111 : SharedStatPassive { protected override void Configure() { StatsModifier.Tenacity.FlatBonus = .35f; StatsModifier.TenacityGroup = "ItemTenacity"; } }
    // Remaining listed effects on these IDs are explicitly partial in the inventory.
    public class ItemID_3174 : SharedStatPassive { protected override void Configure() { StatsModifier.CooldownReduction.FlatBonus = .2f; } }
}
