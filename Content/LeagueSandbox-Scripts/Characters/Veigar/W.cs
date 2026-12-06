// Adapted historical behavior/formulas: Chronobreak 6dcac298,
// CBProject-Converted/Spells/VeigarDarkMatter.cs (GNU AGPL v3 at root).
// Base ranks also checked against pinned 4.20 package and official DD 4.20.1.
using System.Collections.Generic;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Spells
{
    public class VeigarDarkMatter : ISpellScript
    {
        private sealed class Fall
        {
            public Vector2 Center;
            public float Remaining = 1200f;
            public float BaseDamage;
            public readonly HashSet<uint> Hit = new HashSet<uint>();
        }
        private Spell _spell;
        private Fall _resolving;
        private readonly List<Fall> _falls = new List<Fall>();
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, IsDamagingSpell = true, NotSingleTargetSpell = true };

        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _spell = spell;
            ApiEventManager.OnSpellHit.AddListener(this, spell, OnHit);
        }
        public void OnSpellPostCast(Spell spell)
        {
            var rank = spell.CastInfo.SpellLevel;
            if (rank < 1 || rank > 5) return;
            var center = new Vector2(spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Z);
            _falls.Add(new Fall { Center = center, BaseDamage = 70f + 50f * rank });
            ApiFunctionManager.AddParticle(spell.CastInfo.Owner, null, "permission_dark_matter_cas.troy", center, 1.2f);
        }

        public void OnUpdate(float diff)
        {
            for (int i = _falls.Count - 1; i >= 0; --i)
            {
                var fall = _falls[i];
                fall.Remaining -= diff;
                if (fall.Remaining > 0) continue;
                _falls.RemoveAt(i);
                ApiFunctionManager.AddParticle(_spell.CastInfo.Owner, null, "permission_dark_matter_tar.troy", fall.Center, 1f);
                _resolving = fall;
                try
                {
                    // Actual effect radius from historical executable donor (indicator is225).
                    foreach (var target in ApiFunctionManager.GetUnitsInRange(fall.Center, 240f, true))
                        _spell.ApplyEffects(target);
                }
                finally { _resolving = null; }
            }
        }

        private void OnHit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            var fall = _resolving;
            var owner = spell.CastInfo.Owner;
            if (fall == null || target == null || target.IsDead || !(target is Champion || target is Minion)
                || !spell.SpellData.IsValidTarget(owner, target) || !fall.Hit.Add(target.NetId)) return;
            target.TakeDamage(owner, fall.BaseDamage + owner.Stats.AbilityPower.Total,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            _falls.Clear();
            _resolving = null;
        }
    }
}
