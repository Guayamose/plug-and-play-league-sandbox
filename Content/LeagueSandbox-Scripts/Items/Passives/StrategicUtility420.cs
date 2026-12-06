// Riot 4.20.1 item contract and local client provenance: docs/strategic-utility-420.md.
using System.Linq;
using System.Numerics;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace StrategicUtility420
{
    public static class Legion
    {
        public static bool Eligible(AttackableUnit target) => target is ObjAIBase && !(target is BaseTurret) && !(target is Minion minion && minion.IsWard) && !target.IsDead;
        public static bool HasSource(AttackableUnit target) => Eligible(target) && GetAllChampions().Any(source =>
            !source.IsDead && source.Team == target.Team && source.Inventory.HasItemWithID(3190)
            && Vector2.DistanceSquared(source.Position, target.Position) <= 1200 * 1200);
    }
}
namespace ItemPassives
{
    public class ItemID_3190 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _owner;
        public void OnActivate(ObjAIBase owner)
        {
            _owner = owner;
            owner.AddStatModifier(StatsModifier);
            OnUpdate(0);
        }
        public void OnUpdate(float diff)
        {
            if (_owner.IsDead) return;
            foreach (var target in GetUnitsInRange(_owner.Position, 1200, true))
                if (StrategicUtility420.Legion.Eligible(target) && target.Team == _owner.Team && !target.GetBuffsWithName("LegionUtility420").Any(b => !b.Elapsed()))
                    AddBuff("LegionUtility420", 0, 1, _owner.Spells[0], target, _owner, true);
        }
        public void OnDeactivate(ObjAIBase owner)
        {
            foreach (var target in GetUnitsInRange(owner.Position, 1200, true))
                foreach (var buff in target.GetBuffsWithName("LegionUtility420").ToArray())
                    (buff.BuffScript as Buffs.LegionUtility420)?.Refresh();
        }
    }
}


