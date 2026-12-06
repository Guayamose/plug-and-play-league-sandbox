using System;
using System.Collections.Generic;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using MapScripts.Map11;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptSRU_Dragon : ICharScript
    {
        private ObjAIBase _owner;
        private bool _engaged;
        public int Takeoffs { get; private set; }
        public void OnActivate(ObjAIBase owner, Spell spell = null)
        {
            _owner = owner;
            AddBuff("ResistantSkin", 0f, 1, null, owner, owner, true);
            ApiEventManager.OnDeath.AddListener(this, owner, Death, true);
            ApiEventManager.OnPreDealDamage.AddListener(this, owner, Deal);
            ApiEventManager.OnPreTakeDamage.AddListener(this, owner, Take);
            ApiEventManager.OnHitUnit.AddListener(this, owner, AttackHit);
        }
        public void OnUpdate(float diff)
        {
            if (_owner == null || _owner.IsDead) return;
            if (_owner is Monster monster) MonsterDataTable.UpdateDragonStats(monster);
            if (_owner.AIScript is AIScripts.EpicMonsterAI420 ai)
            {
                if (!ai.IsInCombat || ai.IsResetting) { _engaged = false; return; }
            }
            else if (_owner.TargetUnit == null) { _engaged = false; return; }
            if (_engaged) return;
            _engaged = true;
            Takeoffs++;
            _owner.CancelAutoAttack(true, true);
            // 4.20 DragonTakeoff.ini: TakeOff animation, .6 second cast and
            // one second channel. A self target keeps the channel valid.
            SpellCast(_owner, 0, SpellSlotType.SpellSlots, _owner.Position,
                _owner.Position, false, Vector2.Zero,
                new List<CastTarget> { new CastTarget(_owner, HitResult.HIT_Normal) },
                overrideForceLevel: 1);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell = null) => ApiEventManager.RemoveAllListenersForOwner(this);
        private void Death(DeathData death)
        {
            ObjectiveRewards.OnDragonDeath(death);
            ApiEventManager.RemoveAllListenersForOwner(this);
        }
        private void Deal(DamageData damage)
        {
            if (damage.Target is Champion champion && damage.DamageType != DamageType.DAMAGE_TYPE_TRUE)
                damage.Damage *= 1f + .2f * ObjectiveRewards.GetActiveDragonStacks(champion);
        }
        private void AttackHit(DamageData damage)
        {
            // Riot 4.5: 5% current HP, +.5% per level after nine. Keep this
            // as attack damage; 4.21 explicitly changes fireballs into spells.
            if (damage.IsAutoAttack && damage.Target != null
                && damage.DamageResultType != DamageResultType.RESULT_MISS
                && damage.DamageResultType != DamageResultType.RESULT_DODGE)
                damage.Damage += damage.Target.Stats.CurrentHealth *
                    (.05f + .005f * Math.Max(0, _owner.Stats.Level - 9));
        }
        private void Take(DamageData damage)
        {
            var champion = ObjectiveRewards.GetKillerChampion(damage.Attacker);
            if (champion != null && damage.DamageType != DamageType.DAMAGE_TYPE_TRUE)
                damage.PostMitigationDamage *= 1f - .07f * ObjectiveRewards.GetActiveDragonStacks(champion);
        }
    }
}
