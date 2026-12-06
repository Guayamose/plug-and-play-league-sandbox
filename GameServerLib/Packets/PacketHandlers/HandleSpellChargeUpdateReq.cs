using GameServerCore.Packets.PacketDefinitions.Requests;
using GameServerCore.Packets.Handlers;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using System.Numerics;

namespace LeagueSandbox.GameServer.Packets.PacketHandlers
{
    public class HandleSpellChargeUpdateReq : PacketHandlerBase<SpellChargeUpdateReq>
    {
        private readonly Game _game;

        public HandleSpellChargeUpdateReq(Game game)
        {
            _game = game;
        }

        public override bool HandlePacket(int userId, SpellChargeUpdateReq req)
        {
            var owner = _game.PlayerManager.GetPeerInfo(userId)?.Champion;
            if (req == null || owner == null || owner.IsDead
                || req.Slot > (byte)SpellSlotType.BluePillSlot
                || !Finite(req.Position.X) || !Finite(req.Position.Y) || !Finite(req.Position.Z)
                || !owner.Spells.TryGetValue(req.Slot, out var spell) || spell == null
                || (req.Slot < (byte)SpellSlotType.SummonerSpellSlots && spell.CastInfo.SpellLevel == 0)
                || !(spell.Script is ISpellChargeScript charge) || !charge.IsCharging)
            {
                return false;
            }
            // Charge updates are not new casts: no duplicate costs, cooldowns,
            // packets or global diagnostic broadcasts are generated here.
            return charge.OnChargeUpdate(spell, new Vector2(req.Position.X, req.Position.Z), req.ForceStop);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
