using System;
using System.Collections.Generic;
using System.Linq;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.Content;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;

namespace LeagueSandbox.GameServer.GameObjects.StatsNS
{
    public class Stats
    {
        public ulong SpellsEnabled { get; private set; }
        public ulong SummonerSpellsEnabled { get; private set; }

        public ActionState ActionState { get; private set; }
        public PrimaryAbilityResourceType ParType { get; private set; }

        public bool IsMagicImmune { get; set; }
        public bool IsInvulnerable { get; set; }
        public bool IsPhysicalImmune { get; set; }
        public bool IsLifestealImmune { get; set; }
        public bool IsTargetable { get; set; }
        public SpellDataFlags IsTargetableToTeam { get; set; }

        public float AttackSpeedFlat { get; set; }
        public float HealthPerLevel { get; set; }
        public float ManaPerLevel { get; set; }
        public float ArmorPerLevel { get; set; }
        public float MagicResistPerLevel { get; set; }
        public float HealthRegenerationPerLevel { get; set; }
        public float ManaRegenerationPerLevel { get; set; }
        public float GrowthAttackSpeed { get; set; }
        public float[] ManaCost { get; }

        public Stat AbilityPower { get; }
        public Stat Armor { get; }
        public Stat ArmorPenetration { get; }
        public Stat AttackDamage { get; }
        public Stat AttackDamagePerLevel { get; set; }
        public Stat AttackSpeedMultiplier { get; set; }
        public Stat CooldownReduction { get; }
        public float EffectiveCooldownReduction => Math.Clamp(CooldownReduction.Total, 0, Math.Max(0, -GlobalData.GlobalCharacterDataConstants.PercentCooldownModMinimum));
        public Stat CriticalChance { get; }
        public Stat CriticalDamage { get; }
        public Stat ExpGivenOnDeath { get; }
        public Stat GoldPerGoldTick { get; }
        public Stat GoldGivenOnDeath { get; }
        public Stat HealthPoints { get; }
        public Stat HealthRegeneration { get; }
        public Stat LifeSteal { get; }
        public Stat MagicResist { get; }
        public Stat MagicPenetration { get; }
        public Stat ManaPoints { get; }
        public Stat ManaRegeneration { get; }
        public Stat MoveSpeed { get; }
        public Stat Range { get; }
        public Stat Size { get; }
        public Stat SpellVamp { get; }
        public Stat Tenacity { get; }
        public Stat AcquisitionRange { get; set; }

        public float Gold { get; set; }
        public byte Level { get; set; }
        public float Experience { get; set; }
        public float Points { get; set; }
        public float SlowResistPercent { get; set; }
        public float MultiplicativeSpeedBonus { get; set; }
        public float DeathTimeReduction { get; set; }
        public float SummonerCooldownReduction { get; set; }
        public float ItemCooldownReduction { get; set; }
        public float TrinketCastRangeBonus { get; set; }
        public float RecallChannelReduction { get; set; }
        public float LowHealthSelfHealingBonus { get; set; }
        private readonly Dictionary<string, List<StatsModifier>> _tenacityGroups = new Dictionary<string, List<StatsModifier>>();
        private readonly List<float> _crowdControlDurationReductions = new List<float>();
        private readonly List<int> _healthPotionUpgrades = new List<int>();
        public float CrowdControlDurationReduction => 1 - _crowdControlDurationReductions.Aggregate(1f, (remaining, reduction) => remaining * (1 - Math.Clamp(reduction, 0, 1)));
        public int HealthPotionUpgradeItemId => _healthPotionUpgrades.LastOrDefault();
        public float SelfHealingMultiplier => CurrentHealth < HealthPoints.Total * .25f ? 1 + Math.Max(0, LowHealthSelfHealingBonus) : 1;
        private List<float> _slows = new List<float>();
        private readonly List<float> _healingReductions = new List<float>();
        private readonly Dictionary<object, (float Amount, bool SelfOnly)> _healingAmplifications
            = new Dictionary<object, (float Amount, bool SelfOnly)>(ReferenceEqualityComparer.Instance);
        public float HealingReceivedMultiplier => GetHealingReceivedMultiplier(false);
        public float GetHealingReceivedMultiplier(bool selfHealing)
        {
            var amplification = _healingAmplifications.Values
                .Where(source => selfHealing || !source.SelfOnly)
                .Select(source => source.Amount).DefaultIfEmpty(0).Max();
            return (1 + amplification)
                * (1 - (_healingReductions.Count == 0 ? 0 : Math.Clamp(_healingReductions.Max(), 0, 1)));
        }

        /// <summary>Registers a received-healing amplifier. Reusing a source replaces it; only the strongest source applies.</summary>
        public void AddHealingAmplification(object source, float amount, bool selfOnly = false)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!float.IsFinite(amount) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            _healingAmplifications[source] = (amount, selfOnly);
        }

        /// <summary>Removes only this source, leaving any other amplifier active.</summary>
        public void RemoveHealingAmplification(object source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            _healingAmplifications.Remove(source);
        }
        private readonly Dictionary<object, (string Group, float Amount)> _attackSpeedReductions
            = new Dictionary<object, (string Group, float Amount)>(ReferenceEqualityComparer.Instance);
        private float AttackSpeedReductionMultiplier => _attackSpeedReductions.Values
            .GroupBy(source => source.Group, StringComparer.Ordinal)
            .Aggregate(1f, (remaining, group) => remaining * (1 - group.Max(source => source.Amount)));

        /// <summary>Attack-speed slows use their strongest source within each named family, multiplying across families.</summary>
        public void AddAttackSpeedReduction(object source, string group, float amount)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrEmpty(group)) throw new ArgumentException("A reduction family is required.", nameof(group));
            if (!float.IsFinite(amount) || amount < 0 || amount > 1) throw new ArgumentOutOfRangeException(nameof(amount));
            _attackSpeedReductions[source] = (group, amount);
        }

        public void RemoveAttackSpeedReduction(object source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            _attackSpeedReductions.Remove(source);
        }

        // The existing Total contract is read by attacks, casts and every replication
        // class. Keeping reductions here makes all of those consumers agree.
        private sealed class AttackSpeedStat : Stat
        {
            private readonly Stats _owner;
            public AttackSpeedStat(Stats owner) : base(1, 0, 0, 0, 0) { _owner = owner; }
            public override float Total => base.Total * _owner.AttackSpeedReductionMultiplier;
        }

        private float _currentHealth;
        private float _trueMoveSpeed;
        public float CurrentHealth
        {
            get => Math.Min(HealthPoints.Total, _currentHealth);
            set => _currentHealth = value;
        }

        private float _currentMana;
        public float CurrentMana
        {
            get => Math.Min(ManaPoints.Total, _currentMana);
            set => _currentMana = value;
        }

        public bool IsGeneratingGold { get; set; } // Used to determine if the Stats update should include generating gold. Changed in Champion.h
        public float SpellCostReduction { get; set; } //URF Buff/Lissandra's passive

        public Stats()
        {
            Level = 1;
            SpellCostReduction = 0;
            ManaCost = new float[64];
            ActionState = ActionState.CAN_ATTACK | ActionState.CAN_CAST | ActionState.CAN_MOVE | ActionState.TARGETABLE;
            IsTargetable = true;
            IsTargetableToTeam = SpellDataFlags.TargetableToAll;

            AbilityPower = new Stat();
            Armor = new Stat();
            ArmorPenetration = new Stat();
            AttackDamage = new Stat();
            AttackDamagePerLevel = new Stat();
            AttackSpeedMultiplier = new AttackSpeedStat(this);
            CooldownReduction = new Stat();
            CriticalChance = new Stat();
            CriticalDamage = new Stat();
            ExpGivenOnDeath = new Stat();
            GoldPerGoldTick = new Stat();
            GoldGivenOnDeath = new Stat();
            HealthPoints = new Stat();
            HealthRegeneration = new Stat();
            LifeSteal = new Stat();
            MagicResist = new Stat();
            MagicPenetration = new Stat();
            ManaPoints = new Stat();
            ManaRegeneration = new Stat();
            MoveSpeed = new Stat();
            Range = new Stat();
            Size = new Stat(1.0f, 0, 0, 0, 0);
            SpellVamp = new Stat();
            Tenacity = new Stat();
            AcquisitionRange = new Stat();
        }

        public void LoadStats(CharData charData)
        {
            AcquisitionRange.BaseValue = charData.AcquisitionRange;
            AttackDamagePerLevel.BaseValue = charData.DamagePerLevel;
            Armor.BaseValue = charData.Armor;
            ArmorPerLevel = charData.ArmorPerLevel;
            AttackDamage.BaseValue = charData.BaseDamage;
            // AttackSpeedFlat = GlobalAttackSpeed / CharAttackDelay
            AttackSpeedFlat = 1.0f / GlobalData.GlobalCharacterDataConstants.AttackDelay / (1.0f + charData.AttackDelayOffsetPercent);
            CriticalDamage.BaseValue = charData.CritDamageBonus;
            ExpGivenOnDeath.BaseValue = charData.ExpGivenOnDeath;
            GoldGivenOnDeath.BaseValue = charData.GoldGivenOnDeath;
            GrowthAttackSpeed = charData.AttackSpeedPerLevel;
            HealthPerLevel = charData.HpPerLevel;
            HealthPoints.BaseValue = charData.BaseHp;
            HealthRegeneration.BaseValue = charData.BaseStaticHpRegen;
            HealthRegenerationPerLevel = charData.HpRegenPerLevel;
            MagicResist.BaseValue = charData.SpellBlock;
            MagicResistPerLevel = charData.SpellBlockPerLevel;
            ManaPerLevel = charData.MpPerLevel;
            ManaPoints.BaseValue = charData.BaseMp;
            ManaRegeneration.BaseValue = charData.BaseStaticMpRegen;
            ManaRegenerationPerLevel = charData.MpRegenPerLevel;
            MoveSpeed.BaseValue = charData.MoveSpeed;
            ParType = charData.ParType;
            Range.BaseValue = charData.AttackRange;
            CalculateTrueMoveSpeed();
        }

        public void AddModifier(StatsModifier modifier)
        {
            if (modifier.CrowdControlDurationReduction > 0) _crowdControlDurationReductions.Add(modifier.CrowdControlDurationReduction);
            if (modifier.HealthPotionUpgradeItemId > 0) _healthPotionUpgrades.Add(modifier.HealthPotionUpgradeItemId);
            DeathTimeReduction += modifier.DeathTimeReduction;
            SummonerCooldownReduction += modifier.SummonerCooldownReduction;
            ItemCooldownReduction += modifier.ItemCooldownReduction;
            TrinketCastRangeBonus += modifier.TrinketCastRangeBonus;
            RecallChannelReduction += modifier.RecallChannelReduction;
            LowHealthSelfHealingBonus += modifier.LowHealthSelfHealingBonus;
            if (modifier.HealingReductionPercent > 0) _healingReductions.Add(modifier.HealingReductionPercent);
            AbilityPower.ApplyStatModifier(modifier.AbilityPower);
            Armor.ApplyStatModifier(modifier.Armor);
            ArmorPenetration.ApplyStatModifier(modifier.ArmorPenetration);
            AttackDamage.ApplyStatModifier(modifier.AttackDamage);
            AttackDamagePerLevel.ApplyStatModifier(modifier.AttackDamagePerLevel);
            AttackSpeedMultiplier.ApplyStatModifier(modifier.AttackSpeed);
            CooldownReduction.ApplyStatModifier(modifier.CooldownReduction);
            CriticalChance.ApplyStatModifier(modifier.CriticalChance);
            CriticalDamage.ApplyStatModifier(modifier.CriticalDamage);
            GoldPerGoldTick.ApplyStatModifier(GoldPerTickModifier(modifier.GoldPerSecond));
            HealthPoints.ApplyStatModifier(modifier.HealthPoints);
            HealthRegeneration.ApplyStatModifier(modifier.HealthRegeneration);
            LifeSteal.ApplyStatModifier(modifier.LifeSteal);
            MagicResist.ApplyStatModifier(modifier.MagicResist);
            MagicPenetration.ApplyStatModifier(modifier.MagicPenetration);
            ManaPoints.ApplyStatModifier(modifier.ManaPoints);
            ManaRegeneration.ApplyStatModifier(modifier.ManaRegeneration);

            if (modifier.MoveSpeed.PercentBonus < 0)
            {
                _slows.Add(modifier.MoveSpeed.PercentBonus);
            }
            else
            {
                MoveSpeed.ApplyStatModifier(modifier.MoveSpeed);
            }
            CalculateTrueMoveSpeed();

            Range.ApplyStatModifier(modifier.Range);
            Size.ApplyStatModifier(modifier.Size);
            SpellVamp.ApplyStatModifier(modifier.SpellVamp);
            ChangeTenacity(modifier, true);
            SlowResistPercent += modifier.SlowResistPercent;
            MultiplicativeSpeedBonus += modifier.MultiplicativeSpeedBonus;
        }

        public void RemoveModifier(StatsModifier modifier)
        {
            if (modifier.CrowdControlDurationReduction > 0) _crowdControlDurationReductions.Remove(modifier.CrowdControlDurationReduction);
            if (modifier.HealthPotionUpgradeItemId > 0) _healthPotionUpgrades.Remove(modifier.HealthPotionUpgradeItemId);
            DeathTimeReduction -= modifier.DeathTimeReduction;
            SummonerCooldownReduction -= modifier.SummonerCooldownReduction;
            ItemCooldownReduction -= modifier.ItemCooldownReduction;
            TrinketCastRangeBonus -= modifier.TrinketCastRangeBonus;
            RecallChannelReduction -= modifier.RecallChannelReduction;
            LowHealthSelfHealingBonus -= modifier.LowHealthSelfHealingBonus;
            if (modifier.HealingReductionPercent > 0) _healingReductions.Remove(modifier.HealingReductionPercent);
            AbilityPower.RemoveStatModifier(modifier.AbilityPower);
            Armor.RemoveStatModifier(modifier.Armor);
            ArmorPenetration.RemoveStatModifier(modifier.ArmorPenetration);
            AttackDamage.RemoveStatModifier(modifier.AttackDamage);
            AttackDamagePerLevel.RemoveStatModifier(modifier.AttackDamagePerLevel);
            AttackSpeedMultiplier.RemoveStatModifier(modifier.AttackSpeed);
            CooldownReduction.RemoveStatModifier(modifier.CooldownReduction);
            CriticalChance.RemoveStatModifier(modifier.CriticalChance);
            CriticalDamage.RemoveStatModifier(modifier.CriticalDamage);
            GoldPerGoldTick.RemoveStatModifier(GoldPerTickModifier(modifier.GoldPerSecond));
            HealthPoints.RemoveStatModifier(modifier.HealthPoints);
            HealthRegeneration.RemoveStatModifier(modifier.HealthRegeneration);
            LifeSteal.RemoveStatModifier(modifier.LifeSteal);
            MagicResist.RemoveStatModifier(modifier.MagicResist);
            MagicPenetration.RemoveStatModifier(modifier.MagicPenetration);
            ManaPoints.RemoveStatModifier(modifier.ManaPoints);
            ManaRegeneration.RemoveStatModifier(modifier.ManaRegeneration);

            if (modifier.MoveSpeed.PercentBonus < 0)
            {
                _slows.Remove(modifier.MoveSpeed.PercentBonus);
            }
            else
            {
                MoveSpeed.RemoveStatModifier(modifier.MoveSpeed);
            }
            CalculateTrueMoveSpeed();

            Range.RemoveStatModifier(modifier.Range);
            Size.RemoveStatModifier(modifier.Size);
            SpellVamp.RemoveStatModifier(modifier.SpellVamp);
            ChangeTenacity(modifier, false);
            SlowResistPercent -= modifier.SlowResistPercent;
            MultiplicativeSpeedBonus -= modifier.MultiplicativeSpeedBonus;
        }

        private static StatModifier GoldPerTickModifier(StatModifier perSecond)
        {
            var secondsPerTick = GlobalData.ChampionVariables.AmbientGoldInterval / 1000f;
            return new StatModifier
            {
                BaseValue = perSecond.BaseValue * secondsPerTick,
                BaseBonus = perSecond.BaseBonus * secondsPerTick,
                FlatBonus = perSecond.FlatBonus * secondsPerTick,
                PercentBaseBonus = perSecond.PercentBaseBonus,
                PercentBonus = perSecond.PercentBonus
            };
        }

        private static StatsModifier StrongestTenacity(List<StatsModifier> sources) => sources
            .OrderByDescending(source => ((source.Tenacity.BaseValue + source.Tenacity.BaseBonus)
                * (1 + source.Tenacity.PercentBaseBonus) + source.Tenacity.FlatBonus)
                * (1 + source.Tenacity.PercentBonus)).FirstOrDefault();

        private void ChangeTenacity(StatsModifier modifier, bool add)
        {
            if (string.IsNullOrEmpty(modifier.TenacityGroup))
            {
                if (add) Tenacity.ApplyStatModifier(modifier.Tenacity);
                else Tenacity.RemoveStatModifier(modifier.Tenacity);
                return;
            }
            if (!_tenacityGroups.TryGetValue(modifier.TenacityGroup, out var sources))
            {
                if (!add) return;
                sources = new List<StatsModifier>();
                _tenacityGroups.Add(modifier.TenacityGroup, sources);
            }
            var previous = StrongestTenacity(sources);
            if (add) sources.Add(modifier);
            else if (!sources.Remove(modifier)) return;
            if (previous != null) Tenacity.RemoveStatModifier(previous.Tenacity);
            var current = StrongestTenacity(sources);
            if (current != null) Tenacity.ApplyStatModifier(current.Tenacity);
            else _tenacityGroups.Remove(modifier.TenacityGroup);
        }

        public float GetTotalAttackSpeed()
        {
            return AttackSpeedFlat * AttackSpeedMultiplier.Total;
        }

        public float GetTrueMoveSpeed()
        {
            return _trueMoveSpeed;
        }

        public void ClearSlows()
        {
            _slows.Clear();
            CalculateTrueMoveSpeed();
        }

        public void Update(float diff)
        {
            if (HealthRegeneration.Total > 0 && CurrentHealth < HealthPoints.Total && CurrentHealth > 0)
            {
                var newHealth = CurrentHealth + HealthRegeneration.Total * diff * 0.001f * GetHealingReceivedMultiplier(true) * SelfHealingMultiplier;
                newHealth = Math.Min(HealthPoints.Total, newHealth);
                CurrentHealth = newHealth;
            }

            if ((byte)ParType > 1)
            {
                return;
            }

            if (ManaRegeneration.Total > 0 && CurrentMana < ManaPoints.Total)
            {
                var newMana = CurrentMana + ManaRegeneration.Total * diff * 0.001f;
                newMana = Math.Min(ManaPoints.Total, newMana);
                CurrentMana = newMana;
            }
        }

        public void LevelUp()
        {
            Level++;
            StatsModifier statsLevelUp = new StatsModifier();
            statsLevelUp.HealthPoints.BaseValue = GetLevelUpStatValue(HealthPerLevel);
            statsLevelUp.ManaPoints.BaseValue = GetLevelUpStatValue(ManaPerLevel);
            statsLevelUp.AttackDamage.BaseValue = GetLevelUpStatValue(AttackDamagePerLevel.BaseValue);
            statsLevelUp.AttackDamage.FlatBonus = GetLevelUpStatValue(AttackDamagePerLevel.FlatBonus);
            statsLevelUp.Armor.BaseValue = GetLevelUpStatValue(ArmorPerLevel);
            statsLevelUp.MagicResist.BaseValue = GetLevelUpStatValue(MagicResistPerLevel);
            statsLevelUp.HealthRegeneration.BaseValue = GetLevelUpStatValue(HealthRegenerationPerLevel);
            statsLevelUp.ManaRegeneration.BaseValue = GetLevelUpStatValue(ManaRegenerationPerLevel);
            statsLevelUp.AttackSpeed.PercentBaseBonus = GetLevelUpStatValue(GrowthAttackSpeed / 100.0f);
            AddModifier(statsLevelUp);

            CurrentHealth += statsLevelUp.HealthPoints.BaseValue;
            CurrentMana += statsLevelUp.ManaPoints.BaseValue;
        }

        public float GetLevelUpStatValue(float value)
        {
            return value * (0.65f + 0.035f * Level);
        }

        public bool GetSpellEnabled(byte id)
        {
            return (SpellsEnabled & 1u << id) != 0;
        }

        public void SetSpellEnabled(byte id, bool enabled)
        {
            if (enabled)
            {
                SpellsEnabled |= 1u << id;
            }
            else
            {
                SpellsEnabled &= ~(1u << id);
            }
        }

        public bool GetSummonerSpellEnabled(byte id)
        {
            return (SummonerSpellsEnabled & 16u << id) != 0;
        }

        public void SetSummonerSpellEnabled(byte id, bool enabled)
        {
            if (enabled)
            {
                SummonerSpellsEnabled |= 16u << id;
            }
            else
            {
                SummonerSpellsEnabled &= ~(16u << id);
            }
        }

        public bool GetActionState(ActionState state)
        {
            return ActionState.HasFlag(state);
        }

        public float GetPostMitigationDamage(float damage, DamageType type, AttackableUnit attacker)
        {
            if (damage <= 0f)
            {
                return 0.0f;
            }

            float stat;
            Stat penetration;
            switch (type)
            {
                case DamageType.DAMAGE_TYPE_PHYSICAL:
                    stat = Armor.Total;
                    penetration = attacker?.Stats.ArmorPenetration;
                    break;
                case DamageType.DAMAGE_TYPE_MAGICAL:
                    stat = MagicResist.Total;
                    penetration = attacker?.Stats.MagicPenetration;
                    break;
                case DamageType.DAMAGE_TYPE_TRUE:
                    return damage;
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }

            // Penetration is personal to the attacker, after target reductions.
            // It cannot turn non-negative resistance into negative resistance.
            if (stat > 0 && penetration != null)
            {
                stat = Math.Max(0, stat * (1 - Math.Clamp(penetration.PercentBonus, 0, 1)) - Math.Max(0, penetration.FlatBonus));
            }

            // Negative resistance amplifies damage; -100 is not a singularity.
            float mitigationPercent = stat >= 0
                ? 100 / (100 + stat)
                : 2 - 100 / (100 - stat);

            return damage * mitigationPercent;
        }

        public void SetActionState(ActionState state, bool enabled)
        {
            if (enabled)
            {
                ActionState |= state;
            }
            else
            {
                ActionState &= ~state;
            }
        }

        public void CalculateTrueMoveSpeed()
        {
            float speed = MoveSpeed.BaseValue + MoveSpeed.FlatBonus;
            if (speed > 490.0f)
            {
                speed = speed * 0.5f + 230.0f;
            }
            else if (speed >= 415.0f)
            {
                speed = speed * 0.8f + 83.0f;
            }
            else if (speed < 220.0f)
            {
                speed = speed * 0.5f + 110.0f;
            }

            speed = speed * (1 + MoveSpeed.PercentBonus) * (1 + MultiplicativeSpeedBonus);

            if (_slows.Count > 0)
            {
                //Only takes into account the highest slow
                speed *= 1 + _slows.Min() * (1 - SlowResistPercent);
            }

            _trueMoveSpeed = speed;
        }
    }
}
