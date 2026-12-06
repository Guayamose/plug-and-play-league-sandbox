// Adapted from LeagueSandbox Annie scripts, Jorge 74f9720. Riot Data Dragon 4.20.1 values.
using System;
using System.Collections.Generic;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    internal class InfernalGuardianBurning : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Pet _pet;
        private Spell _spell;
        private float _elapsed;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            _pet = unit as Pet; _spell = ownerSpell;
            if (_pet == null) return;
            var rank = ownerSpell.CastInfo.SpellLevel;
            StatsModifier.HealthPoints.FlatBonus = 300 + 900 * rank - unit.Stats.HealthPoints.Total;
            StatsModifier.AttackDamage.FlatBonus = 55 + 25 * rank - unit.Stats.AttackDamage.Total;
            StatsModifier.Armor.FlatBonus = 10 + 20 * rank - unit.Stats.Armor.Total;
            StatsModifier.MagicResist.FlatBonus = 10 + 20 * rank - unit.Stats.MagicResist.Total;
            unit.AddStatModifier(StatsModifier);
            unit.Stats.CurrentHealth = unit.Stats.HealthPoints.Total;
        }
        public void OnUpdate(float diff)
        {
            if (_pet == null || _pet.IsDead || _pet.IsToRemove()) return;
            _elapsed += diff / 1000;
            while (_elapsed >= .25f)
            {
                _elapsed -= .25f;
                var seen = new HashSet<uint>();
                foreach (var target in GetUnitsInRange(_pet.Position, 350, true))
                {
                    if (!seen.Add(target.NetId) || !_spell.SpellData.IsValidTarget(_pet.Owner, target)) continue;
                    target.TakeDamage(_pet.Owner, (35 + .2f * _pet.Owner.Stats.AbilityPower.Total) * .25f,
                        DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PET, false, _spell);
                }
            }
        }
    }
}
