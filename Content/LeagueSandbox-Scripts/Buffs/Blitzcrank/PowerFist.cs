using GameServerLib.GameObjects.AttackableUnits;
// Adapted from Jorge/Chronobreak PowerFist, preserving the 4.20 consume/expiry cooldown.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    internal class PowerFist : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private Spell _spell;
        private ObjAIBase _owner;
        private bool _consumed;
        private Particle _particle;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            _buff = buff; _spell = ownerSpell; _owner = unit as ObjAIBase;
            SealSpellSlot(_owner, SpellSlotType.SpellSlots, 2, SpellbookType.SPELLBOOK_CHAMPION, true);
            _owner.CancelAutoAttack(true);
            ApiEventManager.OnHitUnit.AddListener(this, _owner, Hit);
            ApiEventManager.OnCanCast.AddListener(this, _owner, CanCast);
            _particle = AddParticleTarget(_owner, unit, "Powerfist_buf.troy", unit, buff.Duration, bone: "R_hand");
        }
        private bool CanCast(AttackableUnit unit, Spell spell) => spell != _spell;
        private void Hit(DamageData data)
        {
            if (_consumed || _owner.IsDead || !data.IsAutoAttack || data.Target == null || data.Target.IsDead || data.Target.Team == _owner.Team || !data.Target.GetIsTargetableToTeam(_owner.Team)) return;
            _consumed = true;
            data.Damage += _owner.Stats.AttackDamage.Total;
            data.PostMitigationDamage = data.Target.Stats.GetPostMitigationDamage(data.Damage, data.DamageType, _owner);
            if (data.Target is Champion || data.Target is Minion) AddBuff("PowerFistSlow", 1f, 1, _spell, data.Target, _owner);
            _buff.DeactivateBuff();
        }
        public void OnUpdate(float diff) { if (_owner.IsDead) _buff.DeactivateBuff(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            SealSpellSlot(_owner, SpellSlotType.SpellSlots, 2, SpellbookType.SPELLBOOK_CHAMPION, false);
            _spell.SetCooldown(10 - _spell.CastInfo.SpellLevel);
            if (_particle != null) RemoveParticle(_particle);
        }
    }
    internal class PowerFistSlow : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.KNOCKUP, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Particle _particle;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            unit.ApplyKnockup(buff.Duration, buff.SourceUnit);
            _particle = AddParticleTarget(buff.SourceUnit, unit, "Powerfist_tar.troy", unit, buff.Duration);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell) { if (_particle != null) RemoveParticle(_particle); }
    }
}
