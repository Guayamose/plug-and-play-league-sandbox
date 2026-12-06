// Adapted from LeagueSandbox fork-jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7.
// Historical values: local 4.20 SpellData and Riot Data Dragon 4.20.1.
// See tools/ChampionTests/jungle/xin/PROVENANCE.md for donor/license limitations.
using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptXinZhao : ICharScript
    {
        private ObjAIBase _owner;
        private Spell _passive;
        private Buff _challenge;
        private int _healHits;
        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            _owner = owner;
            _passive = spell;
            ApiEventManager.OnHitUnit.AddListener(this, owner, OnHit);
            ApiEventManager.OnDeath.AddListener(this, owner, OnDeath);
            ApiEventManager.OnCanCast.AddListener(this, owner, CanCast);
        }
        private bool CanCast(AttackableUnit unit, Spell spell)
        {
            if (spell == null || spell.CastInfo.SpellSlot > 3) return true;
            if (_owner.IsDead || spell.CastInfo.SpellLevel == 0) return false;
            if (spell.CastInfo.SpellSlot == 0 && _owner.GetBuffWithName("XenZhaoComboAutoFinish") is Buff q && !q.Elapsed()) return false;
            if (spell.CastInfo.SpellSlot == 2 && _owner.Status.HasFlag(StatusFlags.Rooted)) return false;
            return true;
        }
        public void Challenge(AttackableUnit target, Spell origin)
        {
            if (!XinZhaoScripts.Rules.Enemy(_owner, target)) return;
            if (_challenge != null && !_challenge.Elapsed() && _challenge.TargetUnit == target)
            {
                _challenge.ResetTimeElapsed();
                return;
            }
            _challenge?.DeactivateBuff();
            _challenge = AddBuff("XenZhaoPuncture", 3, 1, origin ?? _passive, target, _owner);
        }
        public bool IsChallenged(AttackableUnit target) => _challenge != null && !_challenge.Elapsed() && _challenge.TargetUnit == target;
        private void OnHit(DamageData hit)
        {
            if (_owner.IsDead || !hit.IsAutoAttack || hit.Attacker != _owner || hit.Target == null || hit.Target.IsDead) return;
            Challenge(hit.Target, _passive);
            var w = _owner.Spells[1];
            if (w.CastInfo.SpellLevel > 0)
            {
                _healHits++;
                if (_healHits == 3)
                {
                    _healHits = 0;
                    _owner.TakeHeal(_owner, 20 + 6 * w.CastInfo.SpellLevel + .7f * _owner.Stats.AbilityPower.Total);
                    AddParticleTarget(_owner, _owner, "xenZiou_heal_passive.troy", _owner, 1);
                }
            }
            var combo = _owner.GetBuffWithName("XenZhaoComboAutoFinish");
            if (combo != null && !combo.Elapsed() && combo.BuffScript is Buffs.XenZhaoComboAutoFinish q)
                q.Empower(hit);
            // Challenge applies before this attack's physical mitigation, including Q.
            hit.PostMitigationDamage = hit.Target.Stats.GetPostMitigationDamage(hit.Damage, hit.DamageType, _owner);
        }
        private void OnDeath(DeathData death)
        {
            _healHits = 0;
            _challenge?.DeactivateBuff();
            _challenge = null;
            _owner.RemoveBuffsWithName("XenZhaoComboAutoFinish");
            _owner.RemoveBuffsWithName("XenZhaoBattleCry");
            _owner.RemoveBuffsWithName("XenZhaoSweepArmor");
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell = null)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            _challenge?.DeactivateBuff();
        }
    }
}
namespace XinZhaoScripts
{
    public static class Rules
    {
        public static bool Enemy(ObjAIBase owner, AttackableUnit target) => target is ObjAIBase && !(target is BaseTurret) && !target.IsDead && target.Team != owner.Team && target.Status.HasFlag(StatusFlags.Targetable);
        public static bool Learned(Spell spell) => !spell.CastInfo.Owner.IsDead && spell.CastInfo.SpellLevel > 0;
    }
}


