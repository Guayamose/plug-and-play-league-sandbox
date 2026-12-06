// Adapted from LeagueSandbox Annie scripts (Jorge 74f9720). Values: Riot Data Dragon 4.20.1.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using GameServerLib.GameObjects.AttackableUnits;
namespace Buffs
{
    internal class MoltenShield : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Spell _spell;
        private AttackableUnit _unit;
        private float _baseDamage;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            _spell = ownerSpell; _unit = unit;
            _baseDamage = 10 + 10 * ownerSpell.CastInfo.SpellLevel;
            StatsModifier.Armor.FlatBonus = _baseDamage;
            StatsModifier.MagicResist.FlatBonus = _baseDamage;
            unit.AddStatModifier(StatsModifier);
            ApiEventManager.OnTakeDamage.AddListener(this, unit, Hit, false);
        }
        private void Hit(DamageData data)
        {
            if (!data.IsAutoAttack || data.DamageSource != DamageSource.DAMAGE_SOURCE_ATTACK
                || data.Attacker == null || data.Attacker is BaseTurret || data.Attacker.Team == _unit.Team
                || data.Attacker.IsDead) return;
            data.Attacker.TakeDamage(_spell.CastInfo.Owner, _baseDamage + .2f * _spell.CastInfo.Owner.Stats.AbilityPower.Total,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_REACTIVE, false, _spell);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        { ApiEventManager.RemoveAllListenersForOwner(this); }
    }
}
