using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using GameServerCore.Scripting.CSharp;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects;

namespace Spells
{
    public class Recall : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; private set; } = new SpellScriptMetadata()
        {
            CastingBreaksStealth = true,
            ChannelDuration = 8.0f,
            TriggersSpellCasts = false,
            NotSingleTargetSpell = true
        };

        Particle recallParticle;
        bool empowered;

        public void OnSpellChannel(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            empowered = owner.HasBuff("ExaltedWithBaronNashor");
            var duration = System.Math.Max(0, (empowered ? 4f : 8f) - owner.Stats.RecallChannelReduction);
            recallParticle = AddParticleTarget(owner, owner, "TeleportHome", owner, duration, flags: 0);
            AddBuff("Recall", duration, 1, spell, owner, owner);
            owner.IconInfo.ChangeBorder("Recall", "recall");
        }

        public void OnSpellChannelCancel(Spell spell, ChannelingStopSource reason)
        {
            var owner = spell.CastInfo.Owner;
            recallParticle.SetToRemove();
            RemoveBuff(owner, "Recall");
            owner.IconInfo.ResetBorder();
        }

        public void OnSpellPostChannel(Spell spell)
        {
            var owner = spell.CastInfo.Owner as Champion;
            owner.Recall();
            if (empowered)
            {
                owner.TakeHeal(owner, owner.Stats.HealthPoints.Total * .5f);
                owner.Stats.CurrentMana = System.Math.Min(owner.Stats.ManaPoints.Total, owner.Stats.CurrentMana + owner.Stats.ManaPoints.Total * .5f);
                AddBuff("BaronEmpoweredRecallSpeed", 8f, 1, spell, owner, owner);
            }
            RemoveBuff(owner, "Recall");
            AddParticleTarget(owner, owner, "TeleportArrive", owner, flags: 0);
            owner.IconInfo.ResetBorder();
        }
    }
}
