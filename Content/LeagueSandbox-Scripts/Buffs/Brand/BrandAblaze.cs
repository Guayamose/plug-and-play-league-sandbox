// Brand Blaze 4.20.1: Riot Data Dragon description specifies 8% maximum health
// magical damage over 4 seconds. Researched Jorge BrandPassive and Chronobreak
// BrandAblaze (74f9720/6dcac298); written for current IBuffGameScript API.
using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Buffs
{
    public class BrandAblaze : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.STACKS_AND_OVERLAPS, MaxStacks = 254 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _source;
        private AttackableUnit _target;
        private Buff _buff;
        private Particle _particle;
        private float _tick;
        private float _window;
        public void Refresh() { _window = 4000; }
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            _source = buff.SourceUnit;
            _target = unit;
            _buff = buff;
            _window = 4000;
            _particle = AddParticleTarget(_source, unit, "BrandFireMark.troy", unit, 4);
        }
        public void OnUpdate(float diff)
        {
            if (_target == null || _target.IsDead || _target.IsToRemove()) { _buff.DeactivateBuff(); return; }
            var active = Math.Min(diff, _window);
            _window -= active;
            _tick += active;
            while (_tick >= 1000 && !_target.IsDead)
            {
                _tick -= 1000;
                var damage = _target.Stats.HealthPoints.Total * .02f;
                // Converted legacy neutral cap (80 per second); official JSON doesn't specify it.
                if (_target.Team == TeamId.TEAM_NEUTRAL) damage = Math.Min(damage, 80);
                _target.TakeDamage(_source, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PERIODIC, false);
            }
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        { if (_particle != null) RemoveParticle(_particle); }
    }

    public class BrandSearStun : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.STUN, BuffAddType = BuffAddType.STACKS_AND_OVERLAPS, MaxStacks = 254 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        {
            buff.SetStatusEffect(StatusFlags.Stunned, true);
            if (unit is LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI.Champion victim
                && buff.SourceUnit is LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI.Champion contributor)
                victim.RecordAssistContribution(contributor);
        }
    }
}
