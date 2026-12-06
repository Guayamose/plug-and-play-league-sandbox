// Adapted from Jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7,
// Characters/Darius/CharScipts.cs and Buffs/Darius/{Counter,DariusHemoMarker}.cs.
// Donor has no per-file copyright notice; see docs/champions/top-darius.md.
using System;
using System.Collections.Generic;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptDarius : ICharScript
    {
        private sealed class Bleed
        {
            public AttackableUnit Target;
            public int Stacks;
            public float Remaining;
            public float UntilTick = 1250;
            public Spell Spell;
        }
        private ObjAIBase _owner;
        private readonly Dictionary<uint, Bleed> _bleeds = new Dictionary<uint, Bleed>();
        private readonly StatsModifier _speed = new StatsModifier();
        private bool _speedApplied;
        private int _speedCount;

        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            _owner = owner;
            ApiEventManager.OnHitUnit.AddListener(this, owner, OnHit);
        }
        public static bool ValidVictim(ObjAIBase owner, AttackableUnit target)
        {
            return target != null && !target.IsDead && target.Team != owner.Team
                && !(target is ObjBuilding) && target.Stats.IsTargetable
                && target.GetIsTargetableToTeam(owner.Team);
        }
        public int GetHemorrhageStacks(AttackableUnit target)
        {
            Bleed bleed;
            return target != null && _bleeds.TryGetValue(target.NetId, out bleed)
                && bleed.Remaining > 0 && !target.IsDead ? bleed.Stacks : 0;
        }
        public void RemoveHemorrhage(AttackableUnit target)
        {
            if (target != null) _bleeds.Remove(target.NetId);
            RefreshSpeed();
        }
        public void ApplyHemorrhage(AttackableUnit target, Spell spell)
        {
            if (!ValidVictim(_owner, target)) return;
            Bleed bleed;
            if (!_bleeds.TryGetValue(target.NetId, out bleed))
            {
                bleed = new Bleed { Target = target };
                _bleeds.Add(target.NetId, bleed);
            }
            bleed.Stacks = Math.Min(5, bleed.Stacks + 1);
            bleed.Remaining = 5000;
            bleed.Spell = spell;
            // The gameplay state is per caster, so two Darius never share stacks.
            // The legacy client has only one named icon; it displays the latest source.
            var icon = AddBuff("DariusHemo", 5, (byte)bleed.Stacks, spell, target, _owner);
            icon.SetStacks(bleed.Stacks);
            RefreshSpeed();
        }
        private void OnHit(DamageData data)
        {
            if (!data.IsAutoAttack || data.Target == null || data.Target.IsDead || _owner.IsDead
                || data.Target.Team == _owner.Team) return;
            var empowered = _owner.GetBuffWithName("DariusNoxianTacticsONH");
            if (empowered != null && !empowered.Elapsed())
            {
                var w = _owner.Spells[1];
                var stacksBeforeHit = GetHemorrhageStacks(data.Target);
                data.Damage *= 1 + 0.2f * w.CastInfo.SpellLevel;
                data.PostMitigationDamage = data.Target.Stats.GetPostMitigationDamage(data.Damage, data.DamageType, _owner);
                if (ValidVictim(_owner, data.Target))
                    AddBuff("DariusNoxianTacticsSlow", 2, 1, w, data.Target, _owner);
                empowered.DeactivateBuff();
                w.SetCooldown(Math.Max(3, 8 - stacksBeforeHit));
            }
            ApplyHemorrhage(data.Target, _owner.Spells[0]);
        }
        private void RefreshSpeed()
        {
            var count = _owner.IsDead ? 0 : _bleeds.Values.Count(x => x.Remaining > 0 && !x.Target.IsDead && x.Target is Champion);
            if (count == _speedCount) return;
            if (_speedApplied) _owner.RemoveStatModifier(_speed);
            _speedCount = count;
            _speed.MoveSpeed.PercentBonus = count * 0.05f;
            _speedApplied = count > 0;
            if (_speedApplied) _owner.AddStatModifier(_speed);
        }
        public void OnUpdate(float diff)
        {
            foreach (var pair in _bleeds.ToArray())
            {
                var bleed = pair.Value;
                if (bleed.Target.IsDead) { _bleeds.Remove(pair.Key); continue; }
                var activeDiff = Math.Min(diff, bleed.Remaining);
                bleed.Remaining -= diff;
                bleed.UntilTick -= activeDiff;
                while (bleed.UntilTick <= 0 && !bleed.Target.IsDead)
                {
                    // Riot's archived 5.16 notes give the prior curve as 12-36,
                    // "9 + 3 every other champion level". See historical-evidence.json.
                    // The four-pulse cadence remains a separate historical evidence gap.
                    var total = 12 + 3 * ((_owner.Stats.Level - 1) / 2) + 0.3f * _owner.Stats.AttackDamage.FlatBonus;
                    bleed.Target.TakeDamage(_owner, total * bleed.Stacks / 4, DamageType.DAMAGE_TYPE_MAGICAL,
                        DamageSource.DAMAGE_SOURCE_PERIODIC, false);
                    bleed.UntilTick += 1250;
                }
                if (bleed.Remaining <= 0 || bleed.Target.IsDead) _bleeds.Remove(pair.Key);
            }
            RefreshSpeed();
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell = null)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            _bleeds.Clear();
            if (_speedApplied) owner.RemoveStatModifier(_speed);
            _speedApplied = false;
            _speedCount = 0;
        }
    }
}
