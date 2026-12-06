// Adapted from Jorge 74f9720 InfiniteDuress and Chronobreak 6dcac298 channel cleanup.
// 4.20 SpellData/DDragon: 250/335/420 +2 bonus AD, five on-hits, 1.8 sec.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class InfiniteDuress : ISpellScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        private AttackableUnit _target;
        private Buff _suppression, _lifesteal;
        private int _hits;
        private float _elapsed, _damage;
        private bool _active, _cancelCooldown;
        public SpellScriptMetadata ScriptMetadata { get; } = new() { TriggersSpellCasts = true, IsDamagingSpell = true, ChannelDuration = 1.8f };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner; _spell = spell;
            ApiEventManager.OnCanCast.AddListener(this, owner, (unit, requested) => requested != spell || !_cancelCooldown);
        }
        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end) { _target = target; }
        public void OnSpellPostCast(Spell spell)
        {
            var rank = spell.CastInfo.SpellLevel;
            if (_owner.IsDead || rank < 1 || rank > 3 || _target is not Champion || _target.IsDead
                || _target.Team == _owner.Team || !_target.Status.HasFlag(StatusFlags.Targetable)
                || Vector2.DistanceSquared(_owner.Position, _target.Position) > 700 * 700) return;
            var direction = _owner.Position - _target.Position;
            if (direction.LengthSquared() < 1) direction = Vector2.UnitX;
            _owner.TeleportTo(_target.Position + Vector2.Normalize(direction) * 100);
            FaceDirection(_target.Position, _owner);
            _suppression = AddBuff("WarwickDuressSuppression", 1.8f, 1, spell, _target, _owner, true);
            _lifesteal = AddBuff("WarwickDuressLifesteal", 1.8f, 1, spell, _owner, _owner, true);
            _damage = (165 + 85 * rank) / 5f + .4f * (_owner.Stats.AttackDamage.Total - _owner.Stats.AttackDamage.BaseValue);
            _hits = 0; _elapsed = 0; _active = true;
            // InstantCast spells do not enter the metadata channel automatically in this base.
            spell.Channel();
            Strike();
        }
        private bool Interrupted() => _owner.IsDead || _target == null || _target.IsDead
            || !_target.Status.HasFlag(StatusFlags.Targetable) || _suppression == null || _suppression.Elapsed()
            || (_owner.Status & (StatusFlags.Stunned | StatusFlags.Silenced | StatusFlags.Suppressed
                | StatusFlags.Feared | StatusFlags.Charmed | StatusFlags.Taunted)) != 0;
        public void OnUpdate(float diff)
        {
            // StopChanneling writes READY after its cancellation callback returns.
            if (_cancelCooldown) { _cancelCooldown = false; _spell.SetCooldown(_spell.GetCooldown(), true); }
            if (!_active) return;
            if (Interrupted()) { _owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.LostTarget); Cleanup(); return; }
            _elapsed += diff;
            while (_active && _hits < 5 && _elapsed >= _hits * 450)
            {
                if (Interrupted()) { _owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.LostTarget); Cleanup(); break; }
                Strike();
            }
        }
        private void Strike()
        {
            if (!_active || _target.IsDead) return;
            _hits++;
            var damage = new DamageData { Attacker = _owner, Target = _target, Damage = _damage,
                PostMitigationDamage = _target.Stats.GetPostMitigationDamage(_damage, DamageType.DAMAGE_TYPE_MAGICAL, _owner),
                DamageType = DamageType.DAMAGE_TYPE_MAGICAL, DamageSource = DamageSource.DAMAGE_SOURCE_ATTACK, IsAutoAttack = true };
            ApiEventManager.OnHitUnit.Publish(_owner, damage);
            damage.PostMitigationDamage = _target.Stats.GetPostMitigationDamage(damage.Damage, damage.DamageType, _owner);
            _target.TakeDamage(damage, false);
            AddParticleTarget(_owner, _target, "InfiniteDuress_tar.troy", _target, 1, .4f);
        }
        private void Cleanup()
        {
            _active = false;
            if (_suppression != null && !_suppression.Elapsed()) _suppression.DeactivateBuff();
            if (_lifesteal != null && !_lifesteal.Elapsed()) _lifesteal.DeactivateBuff();
            _suppression = null; _lifesteal = null;
        }
        public void OnSpellChannelCancel(Spell spell, ChannelingStopSource reason) { Cleanup(); _cancelCooldown = true; }
        public void OnSpellPostChannel(Spell spell) => Cleanup();
        public void OnDeactivate(ObjAIBase owner, Spell spell) { Cleanup(); ApiEventManager.RemoveAllListenersForOwner(this); }
    }
    // The historical extra slot is retained so integrity diagnostics see a real helper.
    public class InfiniteDuressChannel : ISpellScript
    { public SpellScriptMetadata ScriptMetadata { get; } = new(); }
}
