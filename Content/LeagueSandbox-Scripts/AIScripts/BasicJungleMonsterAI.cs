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
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace AIScripts
{
    // Historical Leashed.lua, not the modern patience/soft-reset system.
    // Evidence and the engine adaptation are recorded in docs/JUNGLE_AGGRO_4_20.md.
    public class BasicJungleMonsterAI : IAIScript
    {
        public AIScriptMetaData AIScriptMetaData { get; set; } = new AIScriptMetaData();
        private const float LeashRadius = 850f;
        private const float ProtectionRadius = 750f;
        private const float ReleashRadius = 1150f;
        private const float TargetSwitchMargin = 25f;
        private const int LeashCounterThreshold = 10;
        private const float RetreatInterval = 500f;
        private const float RegenInterval = 1000f;
        private const float RegenFraction = .125f;

        private enum State { Idle, Combat, Returning }
        private Monster monster;
        private Vector2 initialPosition;
        private Vector3 initialFacingDirection;
        private State state;
        private int leashCounter;
        private float retreatTimer;
        private float regenTimer;
        private bool regenerating;
        private AttackableUnit previousTarget;

        public void OnActivate(ObjAIBase owner)
        {
            monster = owner as Monster;
            initialPosition = monster.Position;
            initialFacingDirection = monster.Direction;
            ApiEventManager.OnTakeDamage.AddListener(this, monster, OnTakeDamage, false);
        }

        private bool LegalTarget(AttackableUnit unit)
        {
            return unit is ObjAIBase && unit != monster && !unit.IsDead
                && unit.Team != monster.Team && unit.Team != TeamId.TEAM_NEUTRAL
                && unit.GetIsTargetableToTeam(monster.Team)
                && UnitHasVision(monster, unit) && !UnitIsProtectionActive(unit);
        }

        private AttackableUnit NearestTarget(Vector2 center, float radius)
        {
            // Explicit center/radius check: the spatial index returns intersecting bounds.
            return EnumerateUnitsInRange(center, radius, true)
                .Where(u => LegalTarget(u) && Vector2.DistanceSquared(center, u.Position) <= radius * radius)
                .OrderBy(u => Vector2.DistanceSquared(monster.Position, u.Position))
                .ThenBy(u => u.NetId).FirstOrDefault();
        }

        public void OnTakeDamage(DamageData damageData)
        {
            if (monster.IsDead || damageData.Damage <= 0 || !LegalTarget(damageData.Attacker)) return;
            // A camp call wakes each surviving member; it does not overwrite its target.
            foreach (var member in monster.Camp.Monsters.ToArray())
            {
                if (!member.IsDead && member.AIScript is BasicJungleMonsterAI ai)
                    ai.DamageOrCampCall(damageData.Attacker, member != monster);
            }
        }

        private void DamageOrCampCall(AttackableUnit attacker, bool callForHelp)
        {
            var candidate = NearestTarget(monster.Position, LeashRadius);
            if (candidate == null && LegalTarget(attacker)) candidate = attacker;
            if (candidate == null) return;
            if (state == State.Returning)
            {
                // LeashedCallForHelp can interrupt a return while switches remain.
                // Direct damage alone cannot bypass an exhausted leash.
                var targetDistance = Vector2.Distance(candidate.Position, initialPosition);
                if (callForHelp && leashCounter < LeashCounterThreshold
                    && (targetDistance <= LeashRadius
                        || (Vector2.Distance(monster.Position, initialPosition) <= ProtectionRadius
                            && targetDistance <= ReleashRadius)))
                {
                    leashCounter++;
                    Engage(candidate);
                }
                return;
            }
            if (state == State.Idle || !LegalTarget(monster.TargetUnit))
            {
                Engage(candidate);
                return;
            }
            if (candidate != monster.TargetUnit
                && Vector2.Distance(candidate.Position, monster.Position) + TargetSwitchMargin
                    < Vector2.Distance(monster.TargetUnit.Position, monster.Position))
            {
                Engage(candidate);
                // Preserve the Lua comparison against the previous value (>10).
                var oldCounter = leashCounter++;
                if (oldCounter > LeashCounterThreshold) BeginReturn();
            }
        }

        private void Engage(AttackableUnit target)
        {
            regenerating = false;
            regenTimer = 0;
            state = State.Combat;
            previousTarget = target;
            if (monster.TargetUnit != target)
            {
                monster.CancelAutoAttack(false, true);
                monster.SetTargetUnit(target, true);
            }
            monster.UpdateMoveOrder(OrderType.AttackTo, false);
        }

        private void FindNewTarget()
        {
            var candidate = NearestTarget(initialPosition, LeashRadius);
            // Historical target loss from a pet may pass aggro to its owner.
            if (!LegalTarget(previousTarget) && previousTarget is LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI.Pet pet && LegalTarget(pet.Owner)
                && Vector2.DistanceSquared(pet.Owner.Position, initialPosition) <= LeashRadius * LeashRadius)
                candidate = pet.Owner;
            if (candidate != null) Engage(candidate);
            else BeginReturn();
        }

        private void BeginReturn()
        {
            if (state == State.Returning) return;
            state = State.Returning;
            regenerating = true;
            regenTimer = 0;
            monster.CancelAutoAttack(false, true);
            monster.SetTargetUnit(null, true);
            monster.UpdateMoveOrder(OrderType.MoveTo, false);
            monster.SetPathTrueEnd(initialPosition);
        }

        public void OnUpdate(float diff)
        {
            if (monster == null || monster.IsDead) return;
            if (regenerating)
            {
                regenTimer += diff;
                while (regenTimer >= RegenInterval)
                {
                    regenTimer -= RegenInterval;
                    monster.Stats.CurrentHealth = Math.Min(monster.Stats.HealthPoints.Total,
                        monster.Stats.CurrentHealth + monster.Stats.HealthPoints.Total * RegenFraction);
                }
            }
            if (state == State.Idle) return;
            if (state == State.Combat && !LegalTarget(monster.TargetUnit)) FindNewTarget();
            retreatTimer += diff;
            if (retreatTimer < RetreatInterval) return;
            retreatTimer %= RetreatInterval;
            if (state == State.Combat)
            {
                var distance = Vector2.Distance(monster.Position, initialPosition);
                var targetDistance = monster.TargetUnit == null ? LeashRadius + 1
                    : Vector2.Distance(monster.TargetUnit.Position, initialPosition);
                if (distance > LeashRadius) BeginReturn();
                else if (distance > ProtectionRadius && targetDistance > LeashRadius
                    && leashCounter < LeashCounterThreshold)
                {
                    FindNewTarget();
                    if (state == State.Combat) leashCounter++;
                }
                else if (monster.IsPathEnded() && !monster.IsAttacking) FindNewTarget();
            }
            if (state == State.Returning)
            {
                if (Vector2.DistanceSquared(monster.Position, initialPosition) < 100f * 100f)
                {
                    state = State.Idle;
                    leashCounter = 0;
                    previousTarget = null;
                    monster.FaceDirection(initialFacingDirection);
                    monster.UpdateMoveOrder(OrderType.Hold, false);
                }
                else if (monster.IsPathEnded())
                {
                    // Clear the cached true end before retrying a blocked path.
                    monster.StopMovement();
                    monster.SetPathTrueEnd(initialPosition);
                }
            }
        }

        public void ResetCamp()
        {
            foreach (var member in monster.Camp.Monsters.ToArray())
                if (!member.IsDead && member.AIScript is BasicJungleMonsterAI ai) ai.BeginReturn();
        }
    }
}
