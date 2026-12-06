using GameServerCore.Enums;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using LeagueSandbox.GameServer.Scripting.CSharp;
using System.Numerics;
using GameServerCore.Scripting.CSharp;
using System.Linq;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;

namespace AIScripts
{
    public class TurretAI : IAIScript
    {
        public AIScriptMetaData AIScriptMetaData { get; set; } = new AIScriptMetaData
        {
            HandlesCallsForHelp = true
        };
        BaseTurret baseTurret;

        public void OnActivate(ObjAIBase owner)
        {
            baseTurret = owner as BaseTurret;
        }

        public void OnUpdate(float diff)
        {
            if (baseTurret == null || baseTurret.IsDead) return;
            CheckForTargets();
        }

        bool IsValidTarget(AttackableUnit unit)
        {
            return unit != null && !unit.IsDead && unit.Team != baseTurret.Team
                && unit.GetIsTargetableToTeam(baseTurret.Team)
                && unit.IsVisibleByTeam(baseTurret.Team)
                && !UnitIsProtectionActive(unit)
                && Vector2.DistanceSquared(baseTurret.Position, unit.Position)
                    <= baseTurret.Stats.Range.Total * baseTurret.Stats.Range.Total;
        }

        // The core issues this callback only after harmful damage has resolved,
        // attributing owned pet damage to its champion. Attack orders and casts
        // alone cannot interrupt an existing turret target.
        public void OnCallForHelp(AttackableUnit attacker, AttackableUnit victim)
        {
            if (baseTurret == null || baseTurret.IsDead || !(victim is Champion)
                || victim.Team != baseTurret.Team || !(attacker is Champion)
                || !IsValidTarget(attacker)) return;
            if (baseTurret.TargetUnit is Champion && IsValidTarget(baseTurret.TargetUnit)) return;
            baseTurret.SetTargetUnit(attacker, true);
        }

        static int TargetPriority(AttackableUnit unit)
        {
            if (unit is LaneMinion lane)
            {
                switch (lane.MinionSpawnType)
                {
                    case MinionSpawnType.MINION_TYPE_CANNON:
                    case MinionSpawnType.MINION_TYPE_SUPER: return 1;
                    case MinionSpawnType.MINION_TYPE_MELEE: return 2;
                    case MinionSpawnType.MINION_TYPE_CASTER: return 3;
                }
            }
            if (unit is Minion minion && !minion.IsWard) return 0;
            if (unit is Champion) return 4;
            return int.MaxValue;
        }

        public void CheckForTargets()
        {
            // A valid target remains selected through windup/cooldown and the
            // arrival of closer units. Only champion protection can interrupt it.
            if (IsValidTarget(baseTurret.TargetUnit)) return;
            if (baseTurret.TargetUnit != null)
            {
                baseTurret.CancelAutoAttack(false, true);
                baseTurret.SetTargetUnit(null, true);
            }
            var nextTarget = GetUnitsInRange(baseTurret.Position, baseTurret.Stats.Range.Total, true)
                .Where(IsValidTarget)
                .Where(unit => TargetPriority(unit) != int.MaxValue)
                .OrderBy(TargetPriority)
                .ThenBy(unit => Vector2.DistanceSquared(baseTurret.Position, unit.Position))
                // Geometry resolves exact-distance ties without favoring client
                // IDs, NetIDs, or ObjectManager insertion order.
                .ThenBy(unit => unit.Position.X)
                .ThenBy(unit => unit.Position.Y)
                .ThenBy(unit => unit.Model, System.StringComparer.Ordinal)
                .FirstOrDefault();
            if (nextTarget != null) baseTurret.SetTargetUnit(nextTarget, true);
        }
    }
}
