// LeagueSandbox, GPL-3.0. Historic unit health comes from bundled 4.20 unit data.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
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
    public sealed class WardLifetime420 : IBuffGameScript
    {
        private Minion _ward;
        private Region _trueSight;
        private float _age;
        private bool _pink;
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { IsHidden = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _ward = (Minion)unit;
            ApiEventManager.OnPreTakeDamage.AddListener(this, unit, Damage);
            ApiEventManager.OnDeath.AddListener(this, unit, death => Cleanup());
        }
        public void Configure(bool pink)
        {
            _pink = pink;
            // Pink wards have 1100 sight but a distinct 1000 true-sight radius.
            if (pink) _trueSight = AddUnitPerceptionBubble(_ward, 1000, 0, _ward.Team, revealStealthed: true);
        }
        private void Damage(DamageData damage)
        {
            var attack = damage.Attacker != null && damage.Attacker.Team != _ward.Team
                && damage.DamageSource == DamageSource.DAMAGE_SOURCE_ATTACK && damage.PostMitigationDamage > 0;
            damage.Damage = damage.PostMitigationDamage = attack ? 1 : 0;
        }
        private void Cleanup() { _trueSight?.SetToRemove(); ApiEventManager.RemoveAllListenersForOwner(this); }
        public void OnUpdate(float diff)
        {
            _age += diff;
            if (!_pink && _age >= 1000) _ward.SetStatus(StatusFlags.Stealthed, true);
            if (_ward.IsToRemove() || _ward.IsDead) Cleanup();
        }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            Cleanup();
            _ward.SetToRemove();
        }
    }
    public sealed class WardSweep420 : IBuffGameScript
    {
        private ObjAIBase _owner;
        private Vector2 _center;
        private float _radius;
        private bool _configured;
        private readonly List<Buff> _disabled = new List<Buff>();
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { IsHidden = true, BuffAddType = BuffAddType.STACKS_AND_OVERLAPS, MaxStacks = 254, PersistsThroughDeath = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell) { _owner = (ObjAIBase)unit; }
        public void Configure(Vector2 center, float radius) { _center = center; _radius = radius; _configured = true; Scan(); }
        private void Scan()
        {
            if (!_configured) return;
            foreach (var ward in GetUnitsInRange(_center, _radius, true).OfType<Minion>().Where(w => w.IsWard && w.Team != _owner.Team && w.Model != "VisionWard"))
            {
                if (_disabled.Any(b => b.TargetUnit == ward)) continue;
                // Target-only true sight prevents basic Lens from revealing stealth champions.
                var debuff = AddBuff("WardDisabled420", 6, 1, null, ward, _owner);
                ((WardDisabled420)debuff.BuffScript).Reveal(_owner.Team);
                _disabled.Add(debuff);
            }
        }
        public void OnUpdate(float diff) { Scan(); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            foreach (var disabled in _disabled) disabled.DeactivateBuff();
        }
    }
    public sealed class WardDisabled420 : IBuffGameScript
    {
        private sealed class DisabledVision { public int Count; public float Radius; }
        private static readonly ConditionalWeakTable<AttackableUnit, DisabledVision> States = new ConditionalWeakTable<AttackableUnit, DisabledVision>();
        private AttackableUnit _ward;
        private Region _reveal;
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { IsHidden = true, BuffAddType = BuffAddType.STACKS_AND_OVERLAPS, MaxStacks = 254 };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _ward = unit;
            var state = States.GetValue(unit, key => new DisabledVision());
            if (state.Count++ == 0) state.Radius = unit.VisionRadius;
            unit.SetVisionRadius(0);
        }
        public void Reveal(TeamId team) { _reveal = AddUnitPerceptionBubble(_ward, 0, 6, team, revealStealthed: true, revealSpecificUnitOnly: _ward); }
        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell spell)
        {
            _reveal?.SetToRemove();
            var state = States.GetValue(unit, key => new DisabledVision());
            if (--state.Count == 0) { unit.SetVisionRadius(state.Radius); States.Remove(unit); }
        }
    }
}
