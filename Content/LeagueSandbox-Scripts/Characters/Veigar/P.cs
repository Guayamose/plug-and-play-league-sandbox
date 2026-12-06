// Equilibrium behavior lives in CharScriptVeigar. 4.20 package/DD4.20.1 identity.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Spells
{
    public class VeigarEquilibrium : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { PersistsThroughDeath = true, PermeatesThroughDeath = true };
    }
}
