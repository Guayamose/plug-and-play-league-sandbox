// LeagueSandbox Annie duration indicator, Jorge 74f9720. Lifetime: Riot Data Dragon 4.20.1.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
namespace Buffs
{
    internal class InfernalGuardianTimer : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType = BuffType.COMBAT_ENCHANCER };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
    }
}
