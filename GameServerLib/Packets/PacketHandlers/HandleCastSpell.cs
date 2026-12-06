using GameServerCore.Packets.PacketDefinitions.Requests;
using GameServerCore.Enums;
using GameServerCore.Packets.Handlers;
using LeagueSandbox.GameServer.Players;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;

namespace LeagueSandbox.GameServer.Packets.PacketHandlers
{
    public class HandleCastSpell : PacketHandlerBase<CastSpellRequest>
    {
        private readonly Game _game;
        private readonly NetworkIdManager _networkIdManager;
        private readonly PlayerManager _playerManager;

        public HandleCastSpell(Game game)
        {
            _game = game;
            _networkIdManager = game.NetworkIdManager;
            _playerManager = game.PlayerManager;
        }

        public override bool HandlePacket(int userId, CastSpellRequest req)
        {
            var owner = _playerManager.GetPeerInfo(userId)?.Champion;
            // External requests address only the player's main spell books. Never
            // index an untrusted slot or dereference an unknown peer/target.
            if (req == null || owner == null || req.Slot > (byte)SpellSlotType.BluePillSlot
                || !owner.Spells.TryGetValue(req.Slot, out var s) || s == null
                || !Finite(req.Position.X) || !Finite(req.Position.Y)
                || !Finite(req.EndPosition.X) || !Finite(req.EndPosition.Y))
            {
                return false;
            }
            var targetObj = _game.ObjectManager.GetObjectById(req.TargetNetID);
            var targetUnit = targetObj as AttackableUnit;
            var retainedTurret = _game.ObjectManager.GetTurretById(req.TargetNetID);
            bool retainedAnchor = s.AllowsRetainedAllyTurret(retainedTurret);
            if (targetUnit == null && retainedAnchor) targetUnit = retainedTurret;
            if (req.TargetNetID != 0 && (targetUnit == null || (!retainedAnchor && !_game.ObjectManager.PlayerHasVisionOn(owner, targetUnit))))
            {
                return false;
            }

            // Spell.Cast owns the shared readiness/status/target validation, so
            // the OnCanCast predicate runs exactly once for either entry path.
            var inventorySlot = req.Slot >= (byte)SpellSlotType.InventorySlots && req.Slot < (byte)SpellSlotType.BluePillSlot;
            if (inventorySlot && owner.Inventory == null) return false;
            var itemSlot = (byte)(req.Slot - (byte)SpellSlotType.InventorySlots);
            var item = inventorySlot ? owner.Inventory.GetItem(itemSlot) : null;
            if (inventorySlot && (item == null || item.ItemData.SpellName != s.SpellName || s.CastInfo.SpellSlot != req.Slot)) return false;
            var stacksBefore = item?.StackCount ?? 0;
            using (inventorySlot ? owner.Inventory.BeginItemUse(itemSlot) : null)
            {
                if (!s.Cast(req.Position, req.EndPosition, targetUnit)) return false;
                if (item != null && item.ItemData.Consumed)
                {
                    // Some legacy consumable scripts remove a stack in PreCast.
                    // Consume once, from the item instance bound to this request.
                    var inventory = owner.Inventory;
                    if (inventory.GetAllItems().Contains(item) && item.StackCount == stacksBefore)
                    {
                        inventory.RemoveItem(inventory.GetItemSlot(item), owner);
                    }
                }
                return true;
            }
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
