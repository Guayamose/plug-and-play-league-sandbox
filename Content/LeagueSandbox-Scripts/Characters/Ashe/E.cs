// Original server adaptation from local Hawkshot SpellData / Riot DDragon4.20.1.
// Chronobreak6dcac29 terminal vision concept reviewed (AGPLv3); no TestCube or obsolete 1..5 gold retained.
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class AsheSpiritOfTheHawk : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnActivate(LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI.ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnLevelUpSpell.AddListener(this, spell, SetRange, false);
            ApiEventManager.OnCanCast.AddListener(this, owner, (unit, requested) => { if (requested != spell) return true; SetRange(spell); return AsheRules.ReadyCaster(spell, 5); }, false);
        }
        private void SetRange(Spell spell) => spell.SetOverrideCastRange(1750 + 750 * System.Math.Max(1, (int)spell.CastInfo.SpellLevel));
        public void OnDeactivate(LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI.ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
        public void OnSpellPostCast(Spell spell)
        {
            if (!AsheRules.ReadyCaster(spell, 5)) return;
            var owner = spell.CastInfo.Owner;
            var selected = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            var range = 1750 + 750 * spell.CastInfo.SpellLevel;
            if (Vector2.DistanceSquared(owner.Position, selected) > range * range) selected = AsheRules.Aim(spell, range);
            var missile = spell.CreateSpellMissile(new MissileParameters { Type = MissileType.Circle, OverrideEndPosition = selected });
            if (missile == null) return;
            // Donor terminal bubble radius1000; travel vision uses SpellData1500 separately.
            var context = new HawkFlight(owner.Team, selected, 1000);
            ApiEventManager.OnSpellMissileEnd.AddListener(context, missile, context.End, true);
        }
        private sealed class HawkFlight
        {
            private readonly TeamId _team;
            private readonly Vector2 _destination;
            private readonly float _radius;
            public HawkFlight(TeamId team, Vector2 destination, float radius) { _team = team; _destination = destination; _radius = radius; }
            public void End(SpellMissile missile)
            {
                if (Vector2.DistanceSquared(missile.Position, _destination) < 1f)
                    AddPosPerceptionBubble(_destination, _radius, 5, _team, false);
                ApiEventManager.RemoveAllListenersForOwner(this);
            }
        }
    }
    public class AsheSpiritOfTheHawkCast : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata();
    }
}
