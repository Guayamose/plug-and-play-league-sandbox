// Adaptation of Chronobreak Converted LeonaSolarBarrier (AGPL-3.0), local 4.20 tuning.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class LeonaSolarBarrier : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, NotSingleTargetSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            if (!spell.CastInfo.Owner.IsDead && spell.CastInfo.SpellLevel > 0)
                AddBuff("LeonaSolarBarrier", 6, 1, spell, spell.CastInfo.Owner, spell.CastInfo.Owner);
        }
    }
}
