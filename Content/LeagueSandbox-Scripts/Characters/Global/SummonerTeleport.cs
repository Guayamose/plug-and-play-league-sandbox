// Adapted from LeagueSandbox/Jorge SummonerTeleport and Chronobreak Converted
// SummonerTeleport, Teleport_Target and TeleportCancel (AGPL-3.0 donor).
// 4.20 differences: 3.5s channel, 300s base/240s turret/200s cancellation.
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
    public class SummonerTeleport : ISpellScript, ISpellRecastScript, ISpellCastValidator
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { CooldownIsAffectedByCDR = false, ChannelDuration = 3.5f, CastTime = .001f, TriggersSpellCasts = true, NotSingleTargetSpell = true };
        private ObjAIBase _owner;
        private AttackableUnit _target;
        private bool _channeling;
        private float _elapsed;
        private Buff _targetProtection;
        private Region _wardReveal;
        private Particle _casterParticle;
        private Particle _targetParticle;

        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner;
            // Cached templates are cloned by Spell: changes are per instance.
            spell.SpellData.Flags &= ~SpellDataFlags.InstantCast;
            spell.SpellData.Flags |= SpellDataFlags.AffectDead | SpellDataFlags.AffectUntargetable;
            spell.SpellData.CantCastWhileRooted = true;
        }

        public bool CanCast(Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            if (_owner.IsDead || (_owner.Status & (StatusFlags.Rooted | StatusFlags.Netted)) != 0
                || target == null || target.Team != _owner.Team || target == _owner) return false;
            return target is BaseTurret || target is Minion && !target.IsDead && !target.IsToRemove();
        }

        public bool CanRecast(Spell spell) => _channeling && _owner.ChannelSpell == spell;
        public bool OnRecast(Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            // The converted TeleportCancel replacement has a one-second lockout.
            if (!CanRecast(spell) || _elapsed < 1f) return false;
            _owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Casting);
            return true;
        }

        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            _target = target;
            float cooldown = target is BaseTurret ? 240 : 300;
            for (int i = 0; i < spell.SpellData.Cooldown.Length; i++) spell.SpellData.Cooldown[i] = cooldown;
        }

        public void OnSpellChannel(Spell spell)
        {
            _channeling = true;
            _elapsed = 0;
            spell.SetSpellToggle(true);
            _casterParticle = AddParticleTarget(_owner, _owner, "Summoner_Teleport.troy", _owner, 3.5f);
            _targetParticle = AddParticleTarget(_owner, _target, "Teleport_target.troy", _target, 3.5f);
            if (_target is Minion minion)
            {
                _targetProtection = AddBuff("SummonerTeleportTargetProtection", 3.6f, 1, spell, _target, _owner);
                _target.RefreshBuffStatusEffects();
                if (minion.IsWard)
                    _wardReveal = AddPosPerceptionBubble(minion.Position, 0, 3.5f, TeamId.TEAM_NEUTRAL, true, minion);
            }
            ApiEventManager.OnDeath.AddListener(this, _target, TargetDied);
        }

        private void TargetDied(DeathData data)
        {
            if (!(_target is BaseTurret))
                _owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.LostTarget);
        }

        public void OnUpdate(float diff)
        {
            if (!_channeling) return;
            _elapsed += diff / 1000f;
            if (_owner.IsDead || _target == null || _target.Team != _owner.Team
                || (!(_target is BaseTurret) && (_target.IsDead || _target.IsToRemove())))
                _owner.StopChanneling(ChannelingStopCondition.Cancel, _owner.IsDead ? ChannelingStopSource.Die : ChannelingStopSource.LostTarget);
            else if ((_owner.Status & (StatusFlags.Rooted | StatusFlags.Netted | StatusFlags.Sleep)) != 0)
                _owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.StunnedOrSilencedOrTaunted);
        }

        public void OnSpellPostChannel(Spell spell)
        {
            if (_channeling && !_owner.IsDead && _target != null && _target.Team == _owner.Team
                && (_target is BaseTurret || !_target.IsDead && !_target.IsToRemove()))
            {
                _owner.TeleportTo(_target.Position);
                AddParticleTarget(_owner, _owner, "summoner_teleportarrive.troy", _owner, 1f);
            }
            Cleanup(spell);
        }

        public void OnSpellChannelCancel(Spell spell, ChannelingStopSource reason)
        { Cleanup(spell); spell.SetCooldown(200); }

        private void Cleanup(Spell spell)
        {
            _channeling = false;
            _targetProtection?.DeactivateBuff();
            _target?.RefreshBuffStatusEffects();
            _targetProtection = null;
            _wardReveal?.SetToRemove(); _wardReveal = null;
            _casterParticle?.SetToRemove(); _casterParticle = null;
            _targetParticle?.SetToRemove(); _targetParticle = null;
            spell.SetSpellToggle(false);
            ApiEventManager.RemoveAllListenersForOwner(this);
        }

        public void OnDeactivate(ObjAIBase owner, Spell spell) { Cleanup(spell); }
    }
}
