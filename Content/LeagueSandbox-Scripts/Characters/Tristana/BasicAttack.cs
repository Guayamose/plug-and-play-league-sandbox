// Native ranged attack resolution handles critical snapshots and on-hit events.
// Data source: Riot 4.20.0.315 Stats/Tristana and the three attack SpellData JSONs.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Spells
{
    public class TristanaBasicAttack : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true, MissileParameters = new MissileParameters { Type = MissileType.Target } };
    }
    public class TristanaBasicAttack2 : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true, MissileParameters = new MissileParameters { Type = MissileType.Target } };
    }
    public class TristanaCritAttack : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true, MissileParameters = new MissileParameters { Type = MissileType.Target } };
    }
}
