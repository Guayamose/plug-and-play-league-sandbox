// Chronobreak ReapTheWhirlwind adaptation (AGPL-3.0). Its older 4-second
// channel/healing constants are replaced with local/Riot 4.20's 3 seconds.
// Geometry725/875/0.5s is provisional: the old donor has different movement
// parameters and the surviving4.20 client fields do not prove server geometry.
// See docs/champions/support-janna.md; do not treat R tests as historical proof.
using System;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class ReapTheWhirlwind : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
            { TriggersSpellCasts = true, ChannelDuration = 3f, CastTime = .001f };
        private ObjAIBase _owner;
        private Spell _spell;
        private float _remaining;
        private float _tick;
        private float _heal;
        public void OnActivate(ObjAIBase owner, Spell spell) { _owner = owner; _spell = spell; }
        public void OnSpellChannel(Spell spell)
        {
            if (_owner.IsDead || spell.CastInfo.SpellLevel == 0) return;
            _remaining = 3;
            _tick = 0;
            _heal = (50 + 50 * spell.CastInfo.SpellLevel + .6f * _owner.Stats.AbilityPower.Total) * .5f;
            foreach (var unit in GetUnitsInRange(_owner.Position, 725, true))
            {
                if (unit.Team == _owner.Team || !(unit is Champion || unit is Minion minion && !minion.IsWard)) continue;
                var direction = unit.Position - _owner.Position;
                if (direction.LengthSquared() < .01f) direction = new Vector2(1, 0);
                else direction = Vector2.Normalize(direction);
                var destination = _owner.Position + direction * 875;
                unit.ApplyKnockback(destination, .5f, _owner);
            }
        }
        public void OnUpdate(float diff)
        {
            if (_remaining <= 0) return;
            var blocked = StatusFlags.Stunned | StatusFlags.Suppressed | StatusFlags.Feared
                | StatusFlags.Charmed | StatusFlags.Taunted | StatusFlags.Silenced;
            if (_owner.IsDead || _spell.State != SpellState.STATE_CHANNELING || (_owner.Status & blocked) != 0)
            { _remaining = 0; return; }
            float elapsed = Math.Min(_remaining, diff / 1000f);
            _remaining -= elapsed;
            _tick += elapsed;
            while (_tick >= .5f - .00001f)
            {
                _tick -= .5f;
                foreach (var ally in GetUnitsInRange(_owner.Position, 725, true))
                    if (ally.Team == _owner.Team && (ally is Champion || ally is Minion minion && !minion.IsWard)) ally.TakeHeal(_owner, _heal);
            }
        }
        public void OnSpellChannelCancel(Spell spell, ChannelingStopSource reason) { _remaining = 0; }
        public void OnSpellPostChannel(Spell spell) { _remaining = 0; }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { _remaining = 0; }
    }
}
