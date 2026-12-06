using System;
using System.Linq;
using System.Numerics;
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
    public sealed class KrugStoneFist420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffAddType = BuffAddType.REPLACE_EXISTING, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private ObjAIBase _owner;
        private Spell _spell;
        private int _untilStun;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _buff = buff; _owner = (ObjAIBase)unit; _spell = spell;
            ApiEventManager.OnHitUnit.AddListener(this, _owner, Hit);
        }
        private void Hit(DamageData hit)
        {
            if (_owner.IsDead || !hit.IsAutoAttack || hit.PostMitigationDamage <= 0 || hit.Target.Team == _owner.Team) return;
            if (hit.Target is BaseTurret)
            {
                // Consume before bonus damage to make reentrant on-hit effects safe.
                _buff.DeactivateBuff();
                hit.Target.TakeDamage(_owner, 50 + 15 * _owner.Stats.Level,
                    DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_PROC, false);
                return;
            }
            // Champion and ward attacks do not spend a monster/minion stun charge.
            if (!(hit.Target is Minion minion) || minion.IsWard) return;
            if (_untilStun-- == 0)
            {
                // 4.20 is first/fifth, not the first/sixth introduced in 4.21.
                _untilStun = 3;
                if (hit.Target.Model != "SRU_Baron" && hit.Target.Model != "SRU_Dragon")
                    AddBuff("Stun", 1.5f, 1, _spell, hit.Target, _owner);
            }
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
    }

    public sealed class Toadstool420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffAddType = BuffAddType.REPLACE_EXISTING, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _owner;
        private Spell _spell;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _owner = (ObjAIBase)unit; _spell = spell;
            ApiEventManager.OnTakeDamage.AddListener(this, unit, Damage);
        }
        private void Damage(DamageData hit)
        {
            if (_owner.IsDead || !hit.IsAutoAttack || hit.PostMitigationDamage <= 0
                || hit.Attacker == null || hit.Attacker.IsDead || hit.Attacker.Team == _owner.Team) return;
            var poison = hit.Attacker.GetBuffWithName("ToadstoolPoison420");
            if (poison != null && !poison.Elapsed() && poison.SourceUnit == _owner) poison.ResetTimeElapsed(3);
            else AddBuff("ToadstoolPoison420", 3, 1, _spell, hit.Attacker, _owner);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
    }

    public sealed class ToadstoolPoison420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.DAMAGE, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private AttackableUnit _target;
        private ObjAIBase _owner;
        private Buff _buff;
        private float _tick, _perTick;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _target = unit; _owner = buff.SourceUnit; _buff = buff;
            _perTick = (6 + 6 * Math.Clamp((int)_owner.Stats.Level, 1, 18)) / 3f;
        }
        public void OnUpdate(float diff)
        {
            var before = _buff.TimeElapsed - diff / 1000f;
            _tick += Math.Max(0, Math.Min(diff, (_buff.Duration - before) * 1000));
            while (_tick >= 1000 && !_target.IsDead)
            {
                _tick -= 1000;
                _target.TakeDamage(_owner, _perTick, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PERIODIC, false);
            }
        }
    }

    public sealed class RazorSharp420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffAddType = BuffAddType.REPLACE_EXISTING, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Buff _buff;
        private ObjAIBase _owner;
        private Spell _spell;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { _owner = (ObjAIBase)unit; _buff = buff; _spell = spell; }
        public void OnUpdate(float diff)
        {
            if (_owner.IsDead || _buff.TimeElapsed >= _buff.Duration) return;
            // Preserve the historical pre-6.1 1250 detection radius. A disabled,
            // dead or friendly ward cannot trigger it; team vision is irrelevant.
            if (!GetUnitsInRange(_owner.Position, 1250, true).OfType<Minion>().Any(w => w.IsWard
                && w.Team != _owner.Team && w.Team != TeamId.TEAM_NEUTRAL && !w.IsToRemove() && w.VisionRadius > 0
                && Vector2.DistanceSquared(_owner.Position, w.Position) <= 1250 * 1250)) return;
            AddBuff("RazorSharpSight420", 10, 1, _spell, _owner, _owner);
            _buff.DeactivateBuff();
        }
    }

    public sealed class RazorSharpSight420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffAddType = BuffAddType.REPLACE_EXISTING, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Region _sight;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _sight = AddUnitPerceptionBubble(unit, 750, 0, unit.Team, revealStealthed: true);
            // These are preloaded by the original RazorBeakAlert client script.
            AddParticleTarget((ObjAIBase)unit, unit, "sru_junglebuff_raptor_alert.troy", unit, 10);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell) => _sight?.SetToRemove();
    }

    public sealed class RiftSpirit420 : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { IsHidden = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private Minion _spirit;
        private Buff _buff;
        private Champion _target;
        private Region _reveal;
        private float _remaining = 90000;
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _spirit = (Minion)unit; _buff = buff;
            ApiEventManager.OnDeath.AddListener(this, unit, d => _buff.DeactivateBuff());
        }
        public void OnUpdate(float diff)
        {
            if (_spirit.IsDead || _spirit.IsToRemove()) { _buff.DeactivateBuff(); return; }
            _remaining -= diff;
            if (_remaining <= 0) { _buff.DeactivateBuff(); return; }
            if (_target == null)
            {
                _target = GetUnitsInRange(_spirit.Position, 450, true).OfType<Champion>()
                    .Where(c => c.Team != _spirit.Team && UnitHasVision(_spirit, c)).OrderBy(c => c.NetId).FirstOrDefault();
                if (_target == null) return;
                _remaining = Math.Min(_remaining, 10000);
                _reveal = AddUnitPerceptionBubble(_target, 0, 0, _spirit.Team, revealSpecificUnitOnly: _target);
            }
            if (_target.IsDead || _target.IsToRemove()) { _buff.DeactivateBuff(); return; }
            _spirit.SetPathTrueEnd(_target.Position);
            _spirit.UpdateMoveOrder(OrderType.MoveTo, false);
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _reveal?.SetToRemove(); _spirit.SetToRemove(); ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }
}
