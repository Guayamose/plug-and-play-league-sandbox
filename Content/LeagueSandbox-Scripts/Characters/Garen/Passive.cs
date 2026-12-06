// Passive slot metadata. Actual Perseverance runs in CharScriptGaren, which
// owns simulation-time healing and receives damage/spell-hit events per instance.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Spells
{
    public class GarenPassive : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { PersistsThroughDeath = true };
    }
}
