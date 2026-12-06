using System;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

namespace LeagueSandbox.GameServer.Inventory
{
    public class ItemData : StatsModifier
    {
        private ContentFile _sourceData;
        // Meta
        public int ItemId { get; private set; }
        public string Name { get; private set; }

        // General
        public int MaxStacks { get; private set; }
        public int Price { get; private set; }
        public string ItemGroup { get; private set; }
        public bool Consumed { get; private set; }
        public bool InStore { get; private set; } = true;
        public string RequiredSpellName { get; private set; } = "";
        public bool IsBoots { get; private set; }
        public int RequiredLevel { get; private set; } = 1;
        public string SpellName { get; private set; }
        public float SellBackModifier { get; private set; }
        public string RuneColor { get; private set; } = "";

        // Recipes
        private int RecipeItem1 { get; set; }
        private int RecipeItem2 { get; set; }
        private int RecipeItem3 { get; set; }
        private int RecipeItem4 { get; set; }

        public int[] RecipeItem
        {
            get
            {
                return new int[4]
                {
                    RecipeItem1,
                    RecipeItem2,
                    RecipeItem3,
                    RecipeItem4,
                };
            }
        }

        // Not from data
        public ItemRecipe Recipe { get; private set; }
        public int TotalPrice => Recipe.TotalPrice;

        public void CreateRecipe(ItemManager manager)
        {
            Recipe = ItemRecipe.FromItemType(this, manager);
        }

        public ItemData Load(ContentFile file)
        {
            _sourceData = file;
            if (file.Values.TryGetValue("UNKNOWN_HASHES", out var runeMetadata) && runeMetadata.TryGetValue("973892934", out var runeColor)) RuneColor = runeColor;
            Name = file.Name;

            ItemId = Convert.ToInt32(file.MetaData["Id"]);
            MaxStacks = file.GetInt("Data", "MaxStack");
            Price = file.GetInt("Data", "Price");
            ItemGroup = file.GetString("Data", "ItemGroup");
            Consumed = file.GetBool("Data", "Consumed");
            InStore = file.GetBool("Data", "InStore", true);
            RequiredSpellName = file.GetString("Data", "RequiredSpellName");
            IsBoots = file.GetBool("Categories", "Boots");
            RequiredLevel = file.GetInt("Data", "RequiredLevel", 1);
            SpellName = file.GetString("Data", "SpellName");
            SellBackModifier = file.GetFloat("Data", "SellBackModifier", 0.7f);

            RecipeItem1 = file.GetInt("Data", "RecipeItem1", -1);
            RecipeItem2 = file.GetInt("Data", "RecipeItem2", -1);
            RecipeItem3 = file.GetInt("Data", "RecipeItem3", -1);
            RecipeItem4 = file.GetInt("Data", "RecipeItem4", -1);

            AbilityPower.FlatBonus = file.GetFloat("Data", "FlatMagicDamageMod");
            AbilityPower.PercentBonus = file.GetFloat("Data", "PercentMagicDamageMod");
            
            Armor.FlatBonus = file.GetFloat("Data", "FlatArmorMod");
            Armor.PercentBonus = file.GetFloat("Data", "PercentArmorMod");
            
            AttackDamage.FlatBonus = file.GetFloat("Data", "FlatPhysicalDamageMod");
            AttackDamage.PercentBonus = file.GetFloat("Data", "PercentPhysicalDamageMod");
            AttackSpeed.FlatBonus = file.GetFloat("Data", "PercentAttackSpeedMod");

            CriticalChance.FlatBonus = file.GetFloat("Data", "FlatCritChanceMod");
            CriticalDamage.FlatBonus = file.GetFloat("Data", "FlatCritDamageMod");
            CriticalDamage.PercentBonus = file.GetFloat("Data", "PercentCritDamageMod");

            HealthPoints.FlatBonus = file.GetFloat("Data", "FlatHPPoolMod");
            HealthPoints.PercentBonus = file.GetFloat("Data", "PercentHPPoolMod");
            HealthRegeneration.FlatBonus = file.GetFloat("Data", "FlatHPRegenMod");
            HealthRegeneration.PercentBaseBonus = file.GetFloat("Data", "PercentBaseHPRegenMod");
            
            LifeSteal.FlatBonus = file.GetFloat("Data", "PercentLifeStealMod");
            
            ManaPoints.FlatBonus = file.GetFloat("Data", "FlatMPPoolMod");
            ManaPoints.PercentBonus = file.GetFloat("Data", "PercentMPPoolMod");
            ManaRegeneration.FlatBonus = file.GetFloat("Data", "FlatMPRegenMod");
            ManaRegeneration.PercentBaseBonus = file.GetFloat("Data", "PercentBaseMPRegenMod");
            
            MagicPenetration.FlatBonus = file.GetFloat("Data", "FlatMagicPenetrationMod") + file.GetFloat("Data", "rFlatMagicPenetrationMod");
            MagicPenetration.PercentBonus = file.GetFloat("Data", "rPercentMagicPenetrationMod");
            ArmorPenetration.FlatBonus = file.GetFloat("Data", "rFlatArmorPenetrationMod");
            ArmorPenetration.PercentBonus = file.GetFloat("Data", "rPercentArmorPenetrationMod");
            // These admitted 4.20 items have ordinary per-copy CDR. Other item
            // UNIQUE passives remain script-owned; do not import their generic field.
            var ordinaryCooldownMod = ItemId == 3165 ? -.2f
                : ItemId == 3065 ? -.1f
                : ItemId == 3190 ? file.GetFloat("Data", "PercentCooldownMod") : 0;
            CooldownReduction.FlatBonus = -file.GetFloat("Data", "rPercentCooldownMod", ordinaryCooldownMod);
            DeathTimeReduction = file.GetFloat("Data", "rPercentTimeDeadMod");
            SpellVamp.FlatBonus = file.GetFloat("Data", "PercentSpellVampMod");
            GoldPerSecond.FlatBonus = file.GetFloat("Data", "rFlatGoldPer10Mod") / 10;
            ManaPoints.FlatBonus += file.GetFloat("Data", "FlatEnergyPoolMod");
            ManaRegeneration.FlatBonus += file.GetFloat("Data", "FlatEnergyRegenMod");
            MagicResist.FlatBonus = file.GetFloat("Data", "FlatSpellBlockMod");
            MagicResist.PercentBonus = file.GetFloat("Data", "PercentSpellBlockMod");
            
            MoveSpeed.FlatBonus = file.GetFloat("Data", "FlatMovementSpeedMod");
            MoveSpeed.PercentBonus = file.GetFloat("Data", "PercentMovementSpeedMod");
            // Doran's Shield regeneration is absent from its local data.
            if (ItemId == 1054) HealthRegeneration.FlatBonus += 1.2f;
            

            //itemInfo.SafeGetFloat("Data", "PercentEXPBonus"); // TODO

            return this;
        }

        public StatsModifier GetRuneLevelModifier(byte level)
        {
            var modifier = new StatsModifier();
            float Growth(string key) => _sourceData.GetFloat("Data", key) * level;
            modifier.AbilityPower.FlatBonus = Growth("rFlatMagicDamageModPerLevel");
            modifier.AttackDamage.FlatBonus = Growth("rFlatPhysicalDamageModPerLevel");
            modifier.Armor.FlatBonus = Growth("rFlatArmorModPerLevel");
            modifier.MagicResist.FlatBonus = Growth("rFlatSpellBlockModPerLevel");
            modifier.HealthPoints.FlatBonus = Growth("rFlatHPModPerLevel");
            modifier.ManaPoints.FlatBonus = Growth("rFlatMPModPerLevel") + Growth("rFlatEnergyModPerLevel");
            modifier.HealthRegeneration.FlatBonus = Growth("rFlatHPRegenModPerLevel");
            modifier.ManaRegeneration.FlatBonus = Growth("rFlatMPRegenModPerLevel") + Growth("rFlatEnergyRegenModPerLevel");
            modifier.AttackSpeed.FlatBonus = Growth("rPercentAttackSpeedModPerLevel");
            modifier.MoveSpeed.FlatBonus = Growth("rFlatMovementSpeedModPerLevel");
            modifier.MoveSpeed.PercentBonus = Growth("rPercentMovementSpeedModPerLevel");
            modifier.CriticalChance.FlatBonus = Growth("rFlatCritChanceModPerLevel");
            modifier.CriticalDamage.FlatBonus = Growth("rFlatCritDamageModPerLevel");
            modifier.ArmorPenetration.FlatBonus = Growth("rFlatArmorPenetrationModPerLevel");
            modifier.ArmorPenetration.PercentBonus = Growth("rPercentArmorPenetrationModPerLevel");
            modifier.MagicPenetration.FlatBonus = Growth("rFlatMagicPenetrationModPerLevel");
            modifier.MagicPenetration.PercentBonus = Growth("rPercentMagicPenetrationModPerLevel");
            modifier.CooldownReduction.FlatBonus = -Growth("rPercentCooldownModPerLevel");
            modifier.DeathTimeReduction = Growth("rPercentTimeDeadModPerLevel");
            return modifier;
        }
    }

}
