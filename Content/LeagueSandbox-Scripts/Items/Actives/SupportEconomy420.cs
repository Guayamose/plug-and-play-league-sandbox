using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace ItemSpells
{
    // Local ShurelyasCrest decomp confirms 700 radius, includes self, 40% for 3s.
    public class shurelyascrest : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, CooldownIsAffectedByCDR = false };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead) return;
            foreach (var ally in GetChampionsInRange(owner.Position, 700, true))
                if (ally.Team == owner.Team) AddBuff("SupportTalismanHaste420", 3, 1, spell, ally, owner);
        }
    }
}
