using System.Collections.Generic;

using System;
using System.Linq;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

namespace LeagueSandbox.GameServer.Inventory
{
    public class RuneCollection
    {
        public Dictionary<int, int> Runes { get; }
        private Champion _initializedOwner;
        private readonly List<StatsModifier> _levelModifiers = new List<StatsModifier>();

        public RuneCollection()
        {
            Runes = new Dictionary<int, int>();
        }

        public void Add(int runeSlotId, int runeId)
        {
            if (runeSlotId < 1 || runeSlotId > 30) throw new ArgumentOutOfRangeException(nameof(runeSlotId));
            Runes.Add(runeSlotId, runeId);
        }

        public void Initialize(Champion owner, ItemManager manager)
        {
            if (_initializedOwner == owner) return;
            if (_initializedOwner != null) throw new InvalidOperationException("A rune page cannot be shared across champions.");
            foreach (var rune in Runes)
            {
                if (rune.Key < 1 || rune.Key > 30 || rune.Value < 5000 || manager.SafeGetItemType(rune.Value) == null)
                    throw new InvalidOperationException($"Unknown or invalid rune {rune.Value} in slot {rune.Key}.");
                var expectedColor = rune.Key <= 9 ? "Red" : rune.Key <= 18 ? "Yellow" : rune.Key <= 27 ? "Blue" : "Black";
                if (!string.Equals(manager.GetItemType(rune.Value).RuneColor, expectedColor, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Rune {rune.Value} does not match {expectedColor} slot {rune.Key}.");
            }
            _initializedOwner = owner;
            var missingHealth = owner.Stats.HealthPoints.Total - owner.Stats.CurrentHealth;
            var missingMana = owner.Stats.ManaPoints.Total - owner.Stats.CurrentMana;
            foreach (var rune in Runes.OrderBy(x => x.Key))
            {
                var data = manager.GetItemType(rune.Value);
                owner.Inventory.SetExtraItem((byte)(14 + rune.Key - 1), data);
                owner.AddStatModifier(data);
            }
            UpdateLevelModifiers(owner, manager);
            owner.Stats.CurrentHealth = owner.Stats.HealthPoints.Total - missingHealth;
            owner.Stats.CurrentMana = owner.Stats.ManaPoints.Total - missingMana;
            ApiEventManager.OnLevelUp.AddListener(this, owner, _ => UpdateLevelModifiers(owner, manager));
        }

        private void UpdateLevelModifiers(Champion owner, ItemManager manager)
        {
            var oldHealth = owner.Stats.HealthPoints.Total;
            var oldMana = owner.Stats.ManaPoints.Total;
            var health = owner.Stats.CurrentHealth;
            var mana = owner.Stats.CurrentMana;
            foreach (var previous in _levelModifiers) owner.RemoveStatModifier(previous);
            _levelModifiers.Clear();
            foreach (var rune in Runes.Values)
            {
                var modifier = manager.GetItemType(rune).GetRuneLevelModifier(owner.Stats.Level);
                owner.AddStatModifier(modifier);
                _levelModifiers.Add(modifier);
            }
            owner.Stats.CurrentHealth = health + owner.Stats.HealthPoints.Total - oldHealth;
            owner.Stats.CurrentMana = mana + owner.Stats.ManaPoints.Total - oldMana;
        }
    }
}
