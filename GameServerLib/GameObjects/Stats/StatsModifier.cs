
namespace LeagueSandbox.GameServer.GameObjects.StatsNS
{
    public class StatsModifier
    {
        // Stats
        public StatModifier AbilityPower { get; } = new StatModifier();
        public StatModifier AcquisitionRange { get; } = new StatModifier();
        public StatModifier Armor { get; } = new StatModifier();
        public StatModifier ArmorPenetration { get; } = new StatModifier();
        public StatModifier AttackDamage { get; } = new StatModifier();
        public StatModifier AttackDamagePerLevel { get; } = new StatModifier();
        public StatModifier AttackSpeed { get; } = new StatModifier();
        public StatModifier CooldownReduction { get; } = new StatModifier();
        public StatModifier CriticalChance { get; } = new StatModifier();
        public StatModifier CriticalDamage { get; } = new StatModifier();
        public StatModifier GoldGivenOnDeath { get; } = new StatModifier();
        /// <summary>Gold per second; converted to the configured ambient-gold tick by Stats.</summary>
        public StatModifier GoldPerSecond { get; } = new StatModifier();
        public StatModifier HealthPoints { get; } = new StatModifier();
        public StatModifier HealthRegeneration { get; } = new StatModifier();
        public StatModifier LifeSteal { get; } = new StatModifier();
        public StatModifier MagicPenetration { get; } = new StatModifier();
        public StatModifier MagicResist { get; } = new StatModifier();
        public StatModifier ManaPoints { get; } = new StatModifier();
        public StatModifier ManaRegeneration { get; } = new StatModifier();
        public StatModifier MoveSpeed { get; } = new StatModifier();
        public StatModifier Range { get; } = new StatModifier();
        public StatModifier Size { get; } = new StatModifier();
        public StatModifier SpellVamp { get; } = new StatModifier();
        public StatModifier Tenacity { get; } = new StatModifier();
        /// <summary>Optional UNIQUE name: only the strongest tenacity source in a group applies.</summary>
        public string TenacityGroup { get; set; }
        public float MultiplicativeSpeedBonus { get; set; }
        public float SlowResistPercent { get; set; }
        /// <summary>Fraction of healing prevented; overlapping reductions use the strongest.</summary>
        public float HealingReductionPercent { get; set; }
        // Positive fractions reduce cooldown/death timers or increase range/healing.
        public float DeathTimeReduction { get; set; }
        public float SummonerCooldownReduction { get; set; }
        public float ItemCooldownReduction { get; set; }
        public float TrinketCastRangeBonus { get; set; }
        public float RecallChannelReduction { get; set; }
        public float LowHealthSelfHealingBonus { get; set; }
        public float CrowdControlDurationReduction { get; set; }
        public int HealthPotionUpgradeItemId { get; set; }
    }
}
