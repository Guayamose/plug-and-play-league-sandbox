// Adapted from Chronobreak CharScriptJanna/Tailwind (AGPL-3.0);
// formulas reconciled with Riot Data Dragon 4.20.1 and local 4.20 content.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace CharScripts
{
    public class CharScriptJanna : ICharScript
    {
        private ObjAIBase _owner;
        private Spell _passive;
        private float _tick;
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner;
            _passive = spell;
            _tick = 250;
        }

        public void OnUpdate(float diff)
        {
            _tick += diff;
            if (_tick < 250 || _owner.IsDead) return;
            _tick = 0;
            // Riot 4.13 changed Tailwind to radius 1000 (also passive1range
            // in the extracted 4.20 character data). Data Dragon omits its range.
            foreach (var ally in GetUnitsInRangeOld(_owner.Position, 1000, true))
                if (ally is Champion && ally.Team == _owner.Team)
                    AddBuff("JannaTailwind", 0.6f, 1, _passive, ally, _owner);
        }
    }
}
