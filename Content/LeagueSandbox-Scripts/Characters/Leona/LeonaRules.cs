// Adaptation of Chronobreak Converted Leona, commit 6dcac298 (AGPL-3.0).
using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public static class LeonaRules
    {
        public static bool Enemy(ObjAIBase owner, AttackableUnit target) => target is ObjAIBase &&
            target.Team != owner.Team && !target.IsDead && target.Status.HasFlag(StatusFlags.Targetable);
        public static void Mark(Spell spell, AttackableUnit target)
        {
            if (Enemy(spell.CastInfo.Owner, target)) AddBuff("LeonaSunlight", 3.5f, 1, spell, target, spell.CastInfo.Owner);
        }
    }
}
