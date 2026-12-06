// Original implementation; Riot DDragon 4.20.1 confirms Focus 100 stacks and Hawkshot +3 gold.
// Riot3.10 original notes confirm rate sequence4/5/6/7/8; idle wait and
// intermediate level breakpoints remain provisional. See historical-evidence.json.
// Jorge 74f9720 and Chronobreak 6dcac29 were reviewed, not copied; see docs/champions/adc-ashe.md.
using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptAshe : ICharScript
    {
        private ObjAIBase _owner;
        private float _idleMs;
        private DeathData _lastCreditedDeath;
        public float FocusStacks { get; private set; }
        public float HawkshotGold { get; private set; }

        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            _owner = owner;
            FocusStacks = Math.Clamp(owner.Stats.CriticalChance.Total * 100, 0, 100);
            ApiEventManager.OnLaunchAttack.AddListener(this, owner, LaunchAttack, false);
            ApiEventManager.OnKillUnit.AddListener(this, owner, KilledUnit, false);
            ApiEventManager.OnKill.AddListener(this, owner, KilledUnit, false);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell = null) => ApiEventManager.RemoveAllListenersForOwner(this);
        public void OnUpdate(float diff)
        {
            if (_owner == null || _owner.IsDead || diff <= 0) return;
            var before = _idleMs;
            _idleMs += diff;
            var accumulatingMs = Math.Max(0, _idleMs - 3000) - Math.Max(0, before - 3000);
            var perSecond = 4 + Math.Min(4, Math.Max(0, (_owner.Stats.Level - 1) / 4));
            FocusStacks = Math.Min(100, FocusStacks + accumulatingMs * perSecond / 1000f);
        }
        private void LaunchAttack(Spell attack)
        {
            if (_owner.IsDead || attack.CastInfo.Targets.Count == 0) return;
            var target = attack.CastInfo.Targets[0].Unit;
            if (!Spells.AsheRules.Enemy(_owner, target)) return;
            var isWard = target is Minion ward && ward.IsWard;
            if (!isWard) _idleMs = 0;
            if (!isWard && Spells.AsheRules.MobileEnemy(_owner, target))
            {
                if (FocusStacks >= 100)
                    attack.CastInfo.Targets[0] = new CastTarget(target, HitResult.HIT_Critical);
                if (attack.CastInfo.Targets[0].HitResult == HitResult.HIT_Critical)
                    FocusStacks = Math.Clamp(_owner.Stats.CriticalChance.Total * 100, 0, 100);
            }
            var q = _owner.Spells[0];
            var rank = q.CastInfo.SpellLevel;
            if (!q.Toggle || rank < 1 || rank > 5 || !Spells.AsheRules.MobileEnemy(_owner, target)) return;
            if (_owner.Stats.CurrentMana < 8)
            {
                q.SetSpellToggle(false);
                return;
            }
            _owner.Stats.CurrentMana -= 8;
            // Keep the paid attack's rank and target even if Q is toggled or leveled while it flies.
            var context = new FrostAttack(_owner, q, rank);
            ApiEventManager.OnLaunchMissile.AddListener(context, attack, context.Launched, true);
        }
        private void KilledUnit(DeathData data)
        {
            if (data.Killer != _owner || data.Unit == null || data.Unit.Team == _owner.Team
                || _owner.Spells[2].CastInfo.SpellLevel < 1 || _owner.Spells[2].CastInfo.SpellLevel > 5 || !(_owner is Champion champion)
                || ReferenceEquals(_lastCreditedDeath, data)) return;
            _lastCreditedDeath = data;
            champion.AddGold(data.Unit, 3);
            HawkshotGold += 3;
        }
        private sealed class FrostAttack
        {
            private readonly ObjAIBase _owner;
            private readonly Spell _q;
            private readonly int _rank;
            public FrostAttack(ObjAIBase owner, Spell q, int rank) { _owner = owner; _q = q; _rank = rank; }
            public void Launched(Spell attack, SpellMissile missile)
            {
                ApiEventManager.OnSpellMissileHit.AddListener(this, missile, Hit, true);
                ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, End, true);
            }
            private void Hit(SpellMissile missile, LeagueSandbox.GameServer.GameObjects.AttackableUnits.AttackableUnit target)
            {
                if (!_owner.HasBuffType(BuffType.BLIND) && Spells.AsheRules.MobileEnemy(_owner, target))
                {
                    var buff = AddBuff("AsheFrostSlow", 2f, 1, _q, target, _owner);
                    (buff?.BuffScript as Buffs.AsheFrostSlow)?.SetFraction(Spells.AsheRules.FrostFraction(_rank));
                }
                ApiEventManager.RemoveAllListenersForOwner(this);
            }
            private void End(SpellMissile missile) => ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }
}
