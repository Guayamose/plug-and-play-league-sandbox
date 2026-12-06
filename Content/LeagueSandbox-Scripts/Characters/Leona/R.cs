// Adaptation of Chronobreak Converted LeonaSolarFlare (AGPL-3.0), local 4.20 radii.
using System.Collections.Generic;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class LeonaSolarFlare : ISpellScript
    {
        private class Impact
        {
            public Vector2 Position;
            public float Remaining = 500;
            public float Damage;
            public HashSet<AttackableUnit> Hit = new HashSet<AttackableUnit>();
        }
        private readonly List<Impact> _pending = new List<Impact>();
        private readonly List<Region> _vision = new List<Region>();
        private Impact _impact;
        private Spell _spell;
        private ObjAIBase _owner;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true, NotSingleTargetSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner; _spell = spell;
            ApiEventManager.OnSpellHit.AddListener(this, spell, OnHit);
        }
        public void OnSpellPostCast(Spell spell)
        {
            var rank = spell.CastInfo.SpellLevel;
            if (_owner.IsDead || rank < 1 || rank > 3) return;
            var pos = new Vector2(spell.CastInfo.TargetPosition.X, spell.CastInfo.TargetPosition.Z);
            if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y) || Vector2.DistanceSquared(_owner.Position, pos) > 1200 * 1200) return;
            _pending.Add(new Impact { Position = pos, Damage = 50 + 100 * rank + .8f * _owner.Stats.AbilityPower.Total });
            _vision.Add(AddPosPerceptionBubble(pos, 800, 3.5f, _owner.Team));
            AddParticle(_owner, null, "Leona_SolarFlare_cas_green", pos, lifetime: .5f);
        }
        public void OnUpdate(float diff)
        {
            _vision.RemoveAll(region => region.IsToRemove());
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                var impact = _pending[i];
                impact.Remaining -= diff;
                if (impact.Remaining > 0) continue;
                _pending.RemoveAt(i);
                _impact = impact;
                AddParticle(_owner, null, "Leona_SolarFlare_tar", impact.Position, lifetime: 1);
                foreach (var target in GetUnitsInRange(impact.Position, 300, true))
                    if (LeonaRules.Enemy(_owner, target) && Vector2.DistanceSquared(target.Position, impact.Position) <= 300 * 300)
                        _spell.ApplyEffects(target);
                _impact = null;
            }
        }
        private void OnHit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (_impact == null || !LeonaRules.Enemy(_owner, target) || !_impact.Hit.Add(target)) return;
            target.TakeDamage(_owner, _impact.Damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
            LeonaRules.Mark(spell, target);
            AddBuff(Vector2.DistanceSquared(target.Position, _impact.Position) <= 120 * 120 ? "LeonaSolarFlareStun" : "LeonaSolarFlareSlow",
                1.5f, 1, spell, target, _owner);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            _pending.Clear(); _impact = null;
            foreach (var region in _vision) region.SetToRemove();
            _vision.Clear();
            ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }
}
