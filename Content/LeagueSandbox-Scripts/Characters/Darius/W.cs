// Adapted from Jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7, Characters/Darius/W.cs.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class DariusNoxianTacticsONH : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            owner.CancelAutoAttack(true);
            AddBuff("DariusNoxianTacticsONH", 6, 1, spell, owner, owner);
        }
    }
    // CharData names this helper, but the normal attack impact owns damage and on-hits.
    public class DariusNoxianTacticsONHAttack : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata();
    }
}
