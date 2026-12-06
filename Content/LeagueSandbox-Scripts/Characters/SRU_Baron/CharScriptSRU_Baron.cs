using System;
using System.Collections.Generic;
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
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptSRU_Baron : ICharScript
    {
        private Monster _owner;
        private readonly Vector2 _front = Vector2.Normalize(new Vector2(-271.065f, -363.462f));
        private readonly List<Pending> _pending = new List<Pending>();
        private readonly List<Particle> _effects = new List<Particle>();
        private int _attacks, _cycle, _special;
        private float _corruption;
        private bool _wasInCombat;
        private class Pending { public float Delay; public Action Hit; }
        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            _owner = (Monster)owner;
            SetStatus(owner, StatusFlags.CanMove, false);
            AddBuff("ResistantSkin", 0, 1, null, owner, owner, true);
            ApiEventManager.OnDeath.AddListener(this, owner, OnDeath, true);
            ApiEventManager.OnHitUnit.AddListener(this, owner, Attack);
        }
        public bool IsRear(Vector2 position) => Vector2.Dot(position - _owner.Position, _front) < 0;
        private bool Enemy(AttackableUnit unit) => unit != null && !unit.IsDead && unit.Team != _owner.Team
            && (unit is Champion || (unit is Minion minion && minion.Owner is Champion))
            && unit.Status.HasFlag(StatusFlags.Targetable) && unit.GetIsTargetableToTeam(_owner.Team);
        private IEnumerable<AttackableUnit> Enemies(Vector2 center, float radius) => GetUnitsInRangeOld(center, radius, true).Where(Enemy);
        private void Corrode(AttackableUnit unit, int count)
        {
            var old = unit.GetBuffWithName("BaronCorrosion420");
            int stacks = (old == null || old.Elapsed() ? 0 : old.StackCount) + count;
            AddBuff("BaronCorrosion420", 8, (byte)Math.Min(100, stacks), null, unit, _owner);
        }
        private void Damage(AttackableUnit unit, float damage, DamageType type)
        {
            if (Enemy(unit)) unit.TakeDamage(_owner, damage, type, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
        }
        private void Attack(DamageData hit)
        {
            if (_owner.IsDead || !Enemy(hit.Target) || hit.DamageSource != DamageSource.DAMAGE_SOURCE_ATTACK) return;
            bool rear = IsRear(hit.Target.Position);
            bool melee = !rear && Vector2.DistanceSquared(hit.Target.Position, _owner.Position) <= 250f * 250f;
            hit.Damage *= rear ? 1.15f : melee ? 1.3f : 1f;
            AddBuff("VoraciousCorrosion420", 15, 1, null, hit.Target, _owner);
            Corrode(hit.Target, rear ? 1 : 2);
            if (melee)
                foreach (var other in Enemies(hit.Target.Position, 350).Where(x => x != hit.Target).ToArray())
                    Damage(other, _owner.Stats.AttackDamage.Total * 1.3f, DamageType.DAMAGE_TYPE_PHYSICAL);
            if (rear)
                foreach (var other in Enemies(_owner.Position, 900).Where(x => x != hit.Target && IsRear(x.Position)).ToArray())
                { Damage(other, 1.15f * _owner.Stats.AttackDamage.Total, DamageType.DAMAGE_TYPE_PHYSICAL); AddBuff("BaronRearStun420", 1, 1, null, other, _owner); }
            if (++_attacks >= (_cycle % 2 == 0 ? 4 : 5))
            { _attacks = 0; _cycle++; Special(hit.Target.Position); }
        }
        private void Schedule(float milliseconds, Action callback) => _pending.Add(new Pending { Delay = milliseconds, Hit = callback });
        private Particle[] Cue(string name, Vector2 position, Vector2 direction, float duration)
        {
            // These are public client effects from Baron's 4.20 preloads. A
            // team-specific copy retains ordinary sight/terrain filtering even
            // though the caster is neutral; each observer receives one copy.
            var cues = new[] { TeamId.TEAM_BLUE, TeamId.TEAM_PURPLE }.Select(team =>
                AddParticle(_owner, null, name, position, duration,
                    direction: new Vector3(direction.X, 0, direction.Y),
                    teamOnly: team, flags: FXFlags.GivenDirection)).ToArray();
            _effects.AddRange(cues);
            return cues;
        }
        private void RemoveCues(IEnumerable<Particle> cues)
        {
            foreach (var cue in cues) { RemoveParticle(cue); _effects.Remove(cue); }
        }
        private void ClearEncounter()
        {
            _pending.Clear();
            foreach (var effect in _effects) RemoveParticle(effect);
            _effects.Clear();
        }
        private void Special(Vector2 target)
        {
            var damage = _owner.Stats.AttackDamage.Total;
            switch (_special++ % 3)
            {
                case 0:
                    var tailWarning = Cue("sru_baron_tail_target.troy", target, _front, .75f);
                    Schedule(750, () => {
                        RemoveCues(tailWarning);
                        foreach (var unit in Enemies(target, 250).ToArray())
                        { Damage(unit, .75f * damage, DamageType.DAMAGE_TYPE_MAGICAL); unit.ApplyKnockup(1.25f, _owner); Corrode(unit, 1); }
                    });
                    break;
                case 1:
                    var direction = target - _owner.Position;
                    if (direction.LengthSquared() < 1) direction = _front;
                    direction = Vector2.Normalize(direction);
                    var breathWarning = Cue("sru_baron_deathbreath_warn.troy", _owner.Position, direction, .75f);
                    Schedule(750, () => {
                        RemoveCues(breathWarning);
                        foreach (var unit in Enemies(_owner.Position, 1500).ToArray())
                        {
                            var delta = unit.Position - _owner.Position; var along = Vector2.Dot(delta, direction);
                            if (along < 0 || along > 1500 || (delta - direction * along).LengthSquared() > 140 * 140) continue;
                            Damage(unit, .5f * damage, DamageType.DAMAGE_TYPE_MAGICAL); Corrode(unit, 2);
                            AddBuff("BaronAcidBurn420", 3, 1, null, unit, _owner);
                        }
                    });
                    break;
                default:
                    for (int i = -1; i <= 1; i++)
                    {
                        var center = target + new Vector2(i * 250, 0);
                        var poolWarning = Cue("sru_baron_acidball_indicator.troy", center, _front, .75f);
                        Schedule(750, () => {
                            RemoveCues(poolWarning);
                            Cue("sru_baron_acidball_pool.troy", center, _front, 3.05f);
                            foreach (var unit in Enemies(center, 200).ToArray()) { Damage(unit, .4f * damage, DamageType.DAMAGE_TYPE_MAGICAL); Corrode(unit, 1); }
                        });
                        for (int tick = 0; tick < 12; tick++)
                            Schedule(750 + tick * 250, () => { foreach (var unit in Enemies(center, 200).ToArray()) AddBuff("BaronAcidSlow420", .3f, 1, null, unit, _owner); });
                    }
                    break;
            }
        }
        public void OnUpdate(float diff)
        {
            if (_owner == null || _owner.IsDead) return;
            MapScripts.Map11.MonsterDataTable.UpdateBaronStats(_owner, ApiMapFunctionManager.GameTime());
            _owner.FaceDirection(new Vector3(_front.X, 0, _front.Y));
            var ai = _owner.AIScript as AIScripts.EpicMonsterAI420;
            bool fighting = ai != null && ai.IsInCombat;
            if (!fighting)
            {
                if (_wasInCombat) { _attacks = _cycle = _special = 0; _corruption = 0; ClearEncounter(); }
                _wasInCombat = false; return;
            }
            _wasInCombat = true;
            _effects.RemoveAll(effect => effect.IsToRemove());
            foreach (var pending in _pending.ToArray())
            { pending.Delay -= diff; if (pending.Delay <= 0) { _pending.Remove(pending); pending.Hit(); } }
            _corruption += diff;
            while (_corruption >= 500)
            {
                _corruption -= 500;
                var target = Enemies(_owner.Position, 900).OrderBy(x => x.GetBuffWithName("BaronCorrosion420")?.StackCount ?? 0)
                    .ThenBy(x => Vector2.DistanceSquared(x.Position, _owner.Position)).ThenBy(x => x.NetId).FirstOrDefault();
                if (target != null) { Damage(target, 30, DamageType.DAMAGE_TYPE_MAGICAL); Corrode(target, 1); }
            }
        }
        public void OnDeath(DeathData death)
        {
            ClearEncounter(); MapScripts.Map11.ObjectiveRewards.OnBaronDeath(death);
            foreach (var unit in GetUnitsInRangeOld(death.Unit.Position, 1000, true))
                if (unit is Monster monster && monster.Model == "SRU_BaronSpawn")
                    monster.TakeDamage(monster, 100000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_INTERNALRAW, false);
            ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }
}
