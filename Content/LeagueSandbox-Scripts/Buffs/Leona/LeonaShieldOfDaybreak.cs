// Adapted from LeagueSandbox/Jorge and Chronobreak Converted Leona (AGPL-3.0).
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    public class LeonaShieldOfDaybreak : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private Spell _spell;
        private ObjAIBase _owner;
        private Particle _particle;
        private int _rank;
        private bool _consumed;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            _buff = buff;
            _spell = ownerSpell;
            _rank = ownerSpell.CastInfo.SpellLevel;
            _owner = (ObjAIBase)unit;
            StatsModifier.Range.FlatBonus = 30;
            unit.AddStatModifier(StatsModifier);
            SealSpellSlot(_owner, SpellSlotType.SpellSlots, 0, SpellbookType.SPELLBOOK_CHAMPION, true);
            _owner.CancelAutoAttack(true);
            _particle = AddParticleTarget(_owner, unit, "Leona_ShieldOfDaybreak_cas", unit, 6, bone: "BUFFBONE_CSTM_SHIELD_TOP");
            ApiEventManager.OnHitUnit.AddListener(this, _owner, OnHit);
            ApiEventManager.OnCanCast.AddListener(this, _owner, CanCast);
            ApiEventManager.OnDeath.AddListener(this, unit, OnDeath);
        }
        private bool CanCast(AttackableUnit unit, Spell spell) { return spell != _spell; }
        private void OnHit(DamageData data)
        {
            var target = data.Target;
            if (_consumed || _buff.Elapsed() || _owner.IsDead || !data.IsAutoAttack || target == null || target.IsDead || target.Team == _owner.Team) return;
            _consumed = true;
            _buff.DeactivateBuff();
            target.TakeDamage(_owner, 10 + 30 * _rank + .3f * _owner.Stats.AbilityPower.Total,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            if (Spells.LeonaRules.Enemy(_owner, target))
            {
                AddBuff("LeonaDaybreakStun", 1.25f, 1, _spell, target, _owner);
                Spells.LeonaRules.Mark(_spell, target);
            }
            AddParticleTarget(_owner, target, "Leona_ShieldOfDaybreak_tar", target, 1);
        }
        private void OnDeath(DeathData data) { _buff.DeactivateBuff(); }
        public void OnUpdate(float diff) { if (_owner.IsDead) _buff.DeactivateBuff(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            SealSpellSlot(_owner, SpellSlotType.SpellSlots, 0, SpellbookType.SPELLBOOK_CHAMPION, false);
            _spell.SetCooldown(_spell.SpellData.Cooldown[_rank]);
            if (_particle != null) RemoveParticle(_particle);
        }
    }
}
