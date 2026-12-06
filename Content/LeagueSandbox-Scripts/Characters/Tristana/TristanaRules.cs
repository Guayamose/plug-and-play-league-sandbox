// Tristana 4.20 implementation. Data: Riot 4.20.0.315 / DDragon 4.20.1.
// Behavioral reference: Chronobreak 6dcac298 (AGPL v3); see docs/champions/adc-tristana.md.
using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.Buildings;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

namespace Spells
{
    public static class TristanaRules
    {
        // EffectXLevelY is not exposed by this engine's SpellData. These formulas
        // are the exact rank tables in the local JSON, not donor balance values.
        public static float QAttackSpeed(int rank) => (10 + 20 * rank) / 100f;
        public static float WDamage(int rank, float ap) => 25 + 45 * rank + .8f * ap;
        public static float WSlowDuration(int rank) => .5f + .5f * rank;
        public static float EPassive(int rank, float ap) => 25 + 25 * rank + .25f * ap;
        public static float EActive(int rank, float ap) => 35 + 45 * rank + ap;
        public static float RDamage(int rank, float ap) => 200 + 100 * rank + 1.5f * ap;
        public static float RDistance(int rank) => 400 + 200 * rank;
        public static bool Enemy(ObjAIBase owner, AttackableUnit target) => target != null
            && !target.IsDead && target.Stats.CurrentHealth > 0 && target.Team != owner.Team
            && !(target is ObjBuilding) && !(target is BaseTurret)
            && !(target is Minion minion && minion.IsWard)
            && target.GetIsTargetableToTeam(owner.Team);
        public static bool Ready(ObjAIBase owner, Spell spell, int maxRank = 5) => owner != null
            && !owner.IsDead && spell.CastInfo.SpellLevel > 0 && spell.CastInfo.SpellLevel <= maxRank;
    }
}
