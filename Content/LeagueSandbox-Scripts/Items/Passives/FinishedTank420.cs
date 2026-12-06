// Frozen Heart: Riot Data Dragon 4.20.1; radius from the versioned 4.20 item data.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace FinishedTank420
{
    public static class FrozenHeart
    {
        public const float Radius = 700;
        public const float Reduction = .15f;
        public static bool Eligible(AttackableUnit unit) => unit is ObjAIBase && !(unit is BaseTurret)
            && !(unit is Minion minion && minion.IsWard) && !unit.IsDead;
        public static bool InRange(AttackableUnit source, AttackableUnit target) =>
            Vector2.DistanceSquared(source.Position, target.Position) <= Radius * Radius;
        public static bool HasSource(AttackableUnit target) => GetAllChampions().Any(source =>
            !source.IsDead && source.Team != target.Team && InRange(source, target)
            && source.Inventory.HasItemWithID(3110));
    }
}

namespace ItemPassives
{
    public class ItemID_3110 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        private ObjAIBase _owner;
        private readonly HashSet<Buff> _affected = new HashSet<Buff>();
        public void OnActivate(ObjAIBase owner)
        {
            _owner = owner;
            StatsModifier.CooldownReduction.FlatBonus = .2f;
            owner.AddStatModifier(StatsModifier);
            ApiEventManager.OnDeath.AddListener(this, owner, Death, false);
            OnUpdate(0);
        }
        public void OnUpdate(float diff)
        {
            _affected.RemoveWhere(buff => buff.Elapsed());
            foreach (var buff in _affected.ToArray())
                (buff.BuffScript as Buffs.FrozenHeart420Aura)?.Refresh();
            if (_owner.IsDead) return;
            foreach (var unit in GetUnitsInRange(_owner.Position, FinishedTank420.FrozenHeart.Radius, true))
            {
                if (unit.Team == _owner.Team || !FinishedTank420.FrozenHeart.Eligible(unit)
                    || !FinishedTank420.FrozenHeart.InRange(_owner, unit)) continue;
                var existing = unit.GetBuffsWithName("FrozenHeart420Aura").FirstOrDefault(buff => !buff.Elapsed());
                // One target-owned aura checks every live source. Copies never add another reduction.
                var aura = existing ?? AddBuff("FrozenHeart420Aura", 0, 1, _owner.Spells[0], unit, _owner, true);
                if (aura != null) _affected.Add(aura);
            }
        }
        private void Death(DeathData death)
        {
            foreach (var buff in _affected.ToArray())
                (buff.BuffScript as Buffs.FrozenHeart420Aura)?.Refresh();
        }
        public void OnDeactivate(ObjAIBase owner)
        {
            // Inventory removes this script before this callback, then removes its stat modifier.
            Death(null);
            _affected.Clear();
            ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }
}
