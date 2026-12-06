using GameServerCore.Packets.PacketDefinitions.Requests;
using GameServerCore.Packets.Handlers;
using LeagueSandbox.GameServer.Inventory;
using LeagueSandbox.GameServer.Players;

namespace LeagueSandbox.GameServer.Packets.PacketHandlers
{
    public class HandleSwapItems : PacketHandlerBase<SwapItemsRequest>
    {
        private readonly Game _game;
        private readonly PlayerManager _playerManager;

        public HandleSwapItems(Game game)
        {
            _game = game;
            _playerManager = game.PlayerManager;
        }

        public override bool HandlePacket(int userId, SwapItemsRequest req)
        {
            if (req == null || req.Source >= 6 || req.Destination >= 6)
            {
                return false;
            }

            var champion = _playerManager.GetPeerInfo(userId)?.Champion;
            if (champion == null) return false;

            // "Holy shit this needs refactoring" - Mythic, April 13th 2016
            if (!champion.Inventory.TrySwapItems(req.Source, req.Destination, champion)) return false;
            _game.PacketNotifier.NotifySwapItemAns(champion, req.Source, req.Destination);
            return true;
        }
    }
}
