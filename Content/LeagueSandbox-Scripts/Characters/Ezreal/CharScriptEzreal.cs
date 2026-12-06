// Rising Spell Force lifecycle, historical rules: Riot Data Dragon4.20.1.
using GameServerCore.Scripting.CSharp;
namespace CharScripts
{
    public class CharScriptEzreal : ICharScript
    {
        // The passive is granted on spell impacts. The common buff lifecycle removes its
        // temporary stacks on death; no additional character-global state is required.
    }
}
