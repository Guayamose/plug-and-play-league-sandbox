using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

// Small projections of native player-visible state. Never serialize CastInfo,
// script objects, hidden source identities, enemy cooldowns or cast endpoints.
internal static class CombatObservation
{
    public static PublicBuff[] Buffs(AttackableUnit unit)
    {
        var buffs = unit.GetBuffs();
        if (buffs.Count == 0) return Array.Empty<PublicBuff>();
        return buffs
        .Where(b => !b.Elapsed() && !b.IsHidden && b.BuffType != BuffType.INTERNAL)
        .OrderBy(b => b.Slot).ThenBy(b => b.Name, StringComparer.Ordinal)
        .Select(b => new PublicBuff(b.Name, b.BuffType.ToString(), b.StackCount,
            b.IsBuffInfinite() ? null : Math.Max(0, b.Duration - b.TimeElapsed), b.IsBuffInfinite())).ToArray();
    }

    public static OwnCombat Own(Game game, Champion owner) => new(
        KnownTarget(game, owner, owner.TargetUnit), owner.IsAttacking,
        Describe(owner.AutoAttackSpell), Describe(owner.GetCastSpell()), Describe(owner.ChannelSpell));

    // NPC_CastSpellAns is natively BroadcastPacketVision on the caster. Only
    // expose its currently active animation phase, never the full spell book.
    public static PublicCastCue? VisibleCast(Game game, Champion observer, AttackableUnit unit)
    {
        if (unit is not ObjAIBase ai) return null;
        var spell = ai.GetCastSpell();
        if (!Active(spell)) spell = Active(ai.AutoAttackSpell) ? ai.AutoAttackSpell : ai.ChannelSpell;
        if (!Active(spell) || !game.ObjectManager.PlayerHasVisionOn(observer, unit)) return null;
        return new PublicCastCue(spell!.SpellName, spell.CastInfo.IsAutoAttack, spell.State.ToString(),
            WindupRemaining(spell), spell.State == SpellState.STATE_CHANNELING ? Math.Max(0, spell.CurrentChannelDuration) : 0,
            KnownTarget(game, observer, spell.CastInfo.Targets?.FirstOrDefault()?.Unit));
    }

    static bool Active(Spell? spell) => spell?.State is SpellState.STATE_CASTING or SpellState.STATE_CHANNELING;

    static OwnSpellPhase? Describe(Spell? spell) => spell == null ? null : new(
        spell.CastInfo.SpellSlot, spell.SpellName, spell.State.ToString(), spell.CastInfo.IsAutoAttack,
        WindupRemaining(spell), spell.State == SpellState.STATE_CHANNELING ? Math.Max(0, spell.CurrentChannelDuration) : 0);

    static float WindupRemaining(Spell spell)
    {
        if (spell.State != SpellState.STATE_CASTING) return 0;
        // Spell.Update counts CurrentDelayTime UP for attack-timed casts, while
        // ordinary CurrentCastTime counts DOWN. Match that native distinction.
        if (spell.CastInfo.IsAutoAttack || spell.CastInfo.UseAttackCastTime)
        {
            var rate = spell.CastInfo.AttackSpeedModifier;
            return rate > 0 && float.IsFinite(rate)
                ? Math.Max(0, spell.CastInfo.DesignerCastTime / rate - spell.CurrentDelayTime) : 0;
        }
        return Math.Max(0, spell.CurrentCastTime);
    }

    static uint? KnownTarget(Game game, Champion observer, AttackableUnit? target) =>
        target != null && game.ObjectManager.PlayerHasVisionOn(observer, target) ? target.NetId : null;
}

internal sealed record PublicBuff(string Name, string Type, int Stacks, float? RemainingSeconds, bool Infinite);
internal sealed record OwnCombat(uint? TargetNetId, bool IsAttacking, OwnSpellPhase? Attack, OwnSpellPhase? Cast, OwnSpellPhase? Channel);
internal sealed record OwnSpellPhase(int Slot, string Name, string State, bool IsAutoAttack, float WindupRemainingSeconds, float ChannelRemainingSeconds);
internal sealed record PublicCastCue(string Name, bool IsAutoAttack, string State, float WindupRemainingSeconds,
    float ChannelRemainingSeconds, uint? TargetNetId);
