// Adapted from Chronobreak AGPL-3.0 Obduracy (6dcac298); classic4.20 values from local data.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class Obduracy : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            if (MalphiteRules.Learned(spell)) AddBuff("MalphiteDamageBuff", 6, 1, spell, spell.CastInfo.Owner, spell.CastInfo.Owner);
        }
    }
}
