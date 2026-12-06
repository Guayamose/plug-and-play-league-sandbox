// LeagueSandbox, GPL-3.0. Riot Data Dragon 4.20.1: Ward Refresh capacity 4/5.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiMapFunctionManager;

namespace ItemPassives
{
    public abstract class Sightstone420 : IItemScript
    {
        private ObjAIBase _owner;
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public int Charges => _owner == null ? 0 : VisionItems420.WardItems.State(_owner).Charges;
        public void OnActivate(ObjAIBase owner)
        {
            _owner = owner;
            VisionItems420.WardItems.State(owner).Charges = VisionItems420.WardItems.Capacity(owner);
        }
        public void OnUpdate(float diff) { VisionItems420.WardItems.Refill(_owner); }
    }
    public class ItemID_2049 : Sightstone420 { }
    public class ItemID_2045 : Sightstone420 { }
    public abstract class Trinket420 : IItemScript
    {
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(ObjAIBase owner)
        {
            // Recipe upgrades retire the old passive too; only an explicit sale
            // imposes the historical 120 second trinket lock.
            ApiEventManager.OnItemSold.AddListener(this, owner, (seller, itemId) =>
            {
                if (itemId == 3340 || itemId == 3341 || itemId == 3342 ||
                    itemId == 3361 || itemId == 3362 || itemId == 3363 || itemId == 3364)
                    VisionItems420.WardItems.State(owner).TrinketBlockedUntil = GameTime() + 120000;
            });
        }
        public void OnDeactivate(ObjAIBase owner) { ApiEventManager.RemoveAllListenersForOwner(this); }
    }
    public class ItemID_3340 : Trinket420 { }
    public class ItemID_3341 : Trinket420 { }
    public class ItemID_3342 : Trinket420 { }
    public class ItemID_3361 : Trinket420 { }
    public class ItemID_3362 : Trinket420 { }
    public class ItemID_3363 : Trinket420 { }
    public class ItemID_3364 : Trinket420 { }
}
