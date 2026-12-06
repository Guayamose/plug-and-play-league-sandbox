// Adapted from Jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7, Characters/Darius/E.cs.
using System;
using System.Numerics;
using CharScripts;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class DariusAxeGrabCone : ISpellScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        private int _rank = -1;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, NotSingleTargetSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell) { _owner = owner; _spell = spell; }
        public void OnUpdate(float diff)
        {
            var rank = _spell.CastInfo.SpellLevel;
            if (_rank == rank) return;
            _rank = rank;
            var old = _owner.GetBuffWithName("DariusAxeGrabArmorPen");
            if (old != null) old.DeactivateBuff();
            if (rank > 0) AddBuff("DariusAxeGrabArmorPen", 0, 1, _spell, _owner, _owner, true);
        }
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            var point = new Vector2(spell.CastInfo.TargetPosition.X, spell.CastInfo.TargetPosition.Z);
            var direction = point - owner.Position;
            if (direction.LengthSquared() < 0.001f) return;
            direction = Vector2.Normalize(direction);
            foreach (var target in GetUnitsInRange(owner.Position, 550, true))
            {
                if (!CharScriptDarius.ValidVictim(owner, target)) continue;
                var delta = target.Position - owner.Position;
                if (delta.LengthSquared() > 550 * 550 || delta.LengthSquared() < 0.001f
                    || Vector2.Dot(Vector2.Normalize(delta), direction) < MathF.Cos(25 * MathF.PI / 180)) continue;
                if (target is ObjAIBase ai) ai.SetTargetUnit(null);
                var destination = owner.Position + Vector2.Normalize(delta) * Math.Min(150, delta.Length());
                ForceMovement(target, "RUN", destination, 2000, 0, 0, 0, true,
                    movementOrdersType: ForceMovementOrdersType.CANCEL_ORDER);
            }
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            var buff = owner.GetBuffWithName("DariusAxeGrabArmorPen");
            if (buff != null) buff.DeactivateBuff();
        }
    }
}
