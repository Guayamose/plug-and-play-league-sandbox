// Original explicit basic-attack metadata, using server-owned attack/critical damage resolution.
// Names and missiles from local4.20 CharData/SpellData. Donor Jorge74f9720 metadata reviewed; no donor attack damage copied.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Spells
{
    public class AsheBasicAttack : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            MissileParameters = new MissileParameters { Type = MissileType.Target }, IsDamagingSpell = true
        };
    }
    public class AsheBasicAttack2 : AsheBasicAttack { }
    public class AsheCritAttack : AsheBasicAttack { }
}
