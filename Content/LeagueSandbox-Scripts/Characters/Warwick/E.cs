// Adapted from Jorge 74f9720 BloodScent and Chronobreak 6dcac298 BloodScent_internal.
// Explicit 4.20 champion filter, rank ranges, normal vision, and cleanup.
using System.Collections.Generic;
using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class BloodScent : ISpellScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        private bool _enabled = true;
        private bool _toggleSent;
        private float _elapsed = 2000;
        private readonly Dictionary<Champion, Region> _reveals = new();
        public SpellScriptMetadata ScriptMetadata { get; } = new() { TriggersSpellCasts = true, NotSingleTargetSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell) { _owner = owner; _spell = spell; }
        public void OnSpellPostCast(Spell spell)
        {
            if (_owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            _enabled = !_enabled;
            _spell.SetSpellToggle(_enabled);
            _elapsed = 2000;
            if (!_enabled) Clear();
        }
        private void Clear()
        {
            foreach (var region in _reveals.Values) region.SetToRemove();
            _reveals.Clear();
            RemoveBuff(_owner, "WarwickBloodScentSpeed");
        }
        public void OnUpdate(float diff)
        {
            // Spell activation happens before the champion has its ClientInfo.
            if (!_toggleSent) { _spell.SetSpellToggle(_enabled); _toggleSent = true; }
            var rank = _spell.CastInfo.SpellLevel;
            if (!_enabled || _owner.IsDead || rank < 1 || rank > 5) { Clear(); return; }
            _elapsed += diff;
            if (_elapsed < 2000) return;
            _elapsed %= 2000;
            var sensed = GetUnitsInRange(_owner.Position, 700 + 800 * rank, true).OfType<Champion>()
                .Where(x => x.Team != _owner.Team && x.Stats.CurrentHealth < .5f * x.Stats.HealthPoints.Total).ToArray();
            foreach (var target in _reveals.Keys.ToArray())
                if (!sensed.Contains(target) || target.Status.HasFlag(StatusFlags.Stealthed))
                { _reveals[target].SetToRemove(); _reveals.Remove(target); }
            foreach (var target in sensed)
                if (!target.Status.HasFlag(StatusFlags.Stealthed) && !_reveals.ContainsKey(target))
                    _reveals[target] = AddUnitPerceptionBubble(target, 1, 0, _owner.Team, false, target);
            if (sensed.Length > 0) AddBuff("WarwickBloodScentSpeed", 2.1f, 1, _spell, _owner, _owner);
            else RemoveBuff(_owner, "WarwickBloodScentSpeed");
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) => Clear();
    }
}
