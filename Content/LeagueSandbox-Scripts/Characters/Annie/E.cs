// Adapted from LeagueSandbox Annie scripts, Jorge 74f9720. Riot Data Dragon 4.20.1: self only.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class MoltenShield : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata => new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            if (spell.CastInfo.Owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            CharScripts.CharScriptAnnie.UseSpell(spell.CastInfo.Owner, false);
            AddBuff("MoltenShield", 5, 1, spell, spell.CastInfo.Owner, spell.CastInfo.Owner);
        }
    }
}
