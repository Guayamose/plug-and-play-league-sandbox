using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;

static class SummonerCoreCases
{
    public static void Run(Game game, Champion caster, Champion ally, Champion enemy, Action<string, bool, object?> check)
    {
        void Check(string name, bool passed, object? detail = null) => check(name, passed, detail);
        var q = caster.Spells[0]; var boost = caster.Spells[4]; var tp = caster.Spells[5];
        q.ResetSpellCast(); caster.SetCastSpell(null); caster.SetSpellToCast(null, Vector2.Zero);
        caster.CancelAutoAttack(true, true); caster.SetTargetUnit(null, true); caster.UpdateMoveOrder(OrderType.Stop, true);
        Check("summoner_core_scripts_loaded", !boost.HasEmptyScript && !tp.HasEmptyScript,
            new { boost = boost.Script.GetType().FullName, teleport = tp.Script.GetType().FullName });

        // Emulate OnActivate's legitimate pre-association state. Range storage
        // must work before the exact champion has a registered ClientInfo.
        var roster = game.PlayerManager.GetPlayers(); var peer = roster.Single(p => p.Champion == caster); var index = roster.IndexOf(peer);
        roster.RemoveAt(index);
        try
        {
            q.SetOverrideCastRange(777);
            Check("range_override_before_player_association", Math.Abs(q.GetCurrentCastRange() - 777) < .01f);
        }
        finally { roster.Insert(index, peer); q.SetOverrideCastRange(0); }

        var first = new Buff(game, "Stun", 5, 1, q, caster, enemy);
        var second = new Buff(game, "VeigarEventHorizonStun", 5, 1, q, caster, enemy);
        caster.AddBuff(first); caster.AddBuff(second); caster.SetStatus(StatusFlags.Rooted, true);
        caster.RefreshBuffStatusEffects();
        var firstElapsed = first.TimeElapsed; var secondElapsed = second.TimeElapsed;
        Check("refresh_combines_concurrent_cc", caster.Status.HasFlag(StatusFlags.Stunned) && caster.Status.HasFlag(StatusFlags.Rooted));
        caster.RemoveBuff(first);
        Check("remove_one_buff_preserves_other_cc_immediately", caster.Status.HasFlag(StatusFlags.Stunned) && caster.Status.HasFlag(StatusFlags.Rooted));
        caster.RemoveBuff(second);
        Check("last_cc_removal_immediate_without_wiping_direct_status", !caster.Status.HasFlag(StatusFlags.Stunned) && caster.Status.HasFlag(StatusFlags.Rooted));
        caster.RefreshBuffStatusEffects();
        Check("refresh_does_not_advance_buff_timers", first.TimeElapsed == firstElapsed && second.TimeElapsed == secondElapsed);
        caster.SetStatus(StatusFlags.Rooted, false);

        var silence = new Buff(game, "BlitzcrankStaticSilence", 5, 1, q, caster, enemy);
        caster.AddBuff(silence); caster.RefreshBuffStatusEffects();
        Check("silence_does_not_block_basic_attacks", caster.Status.HasFlag(StatusFlags.Silenced) && caster.CanAttack() && !caster.CanCast(q));
        caster.RemoveBuff(silence);
        var apiSilence = new Buff(game, "BlitzcrankStaticSilence", 5, 1, q, caster, enemy);
        caster.AddBuff(apiSilence); caster.RefreshBuffStatusEffects();
        ApiFunctionManager.RemoveBuff(apiSilence);
        Check("remove_buff_api_instance_refreshes_immediately", !caster.Status.HasFlag(StatusFlags.Silenced));
        caster.RemoveBuff(apiSilence);
        var namedSilence = new Buff(game, "BlitzcrankStaticSilence", 5, 1, q, caster, enemy);
        caster.AddBuff(namedSilence); caster.RefreshBuffStatusEffects();
        ApiFunctionManager.RemoveBuff(caster, "BlitzcrankStaticSilence");
        Check("remove_buff_api_name_refreshes_immediately", !caster.Status.HasFlag(StatusFlags.Silenced));
        caster.RemoveBuff(namedSilence);
        var predicateOwner = new object(); int predicates = 0;
        ApiEventManager.OnCanCast.AddListener(predicateOwner, caster, (unit, spell) => { if (spell == boost) { predicates++; return false; } return true; });
        var beforeMana = caster.Stats.CurrentMana;
        var vetoed = boost.Cast(caster.Position, caster.Position);
        Check("disabled_cast_respects_predicate_once", !vetoed && predicates == 1 && boost.State == SpellState.STATE_READY && caster.Stats.CurrentMana == beforeMana, predicates);
        ApiEventManager.RemoveAllListenersForOwner(predicateOwner);
        caster.SetStatus(StatusFlags.Suppressed, true);
        Check("disabled_cast_cannot_escape_suppression", !caster.CanCast(boost) && !boost.Cast(caster.Position, caster.Position));
        caster.SetStatus(StatusFlags.Suppressed, false);
        caster.SetStatus(StatusFlags.Stasis, true);
        Check("explicit_stasis_blocks_cast_attack_move", !caster.CanCast(boost) && !boost.Cast(caster.Position, caster.Position) && !caster.CanAttack() && !caster.CanMove());
        caster.SetStatus(StatusFlags.Stasis, false);
        caster.SetStatus(StatusFlags.Invulnerable, true); caster.SetStatus(StatusFlags.Stunned, true);
        Check("stasis_not_inferred_from_invulnerability_and_stun", caster.CanCast(boost));
        caster.SetStatus(StatusFlags.Invulnerable, false); caster.SetStatus(StatusFlags.Stunned, false);

        var stunToCleanse = new Buff(game, "Stun", 5, 1, q, caster, enemy);
        var silenceToCleanse = new Buff(game, "BlitzcrankStaticSilence", 5, 1, q, caster, enemy);
        caster.AddBuff(stunToCleanse); caster.AddBuff(silenceToCleanse); caster.RefreshBuffStatusEffects();
        var timeBefore = game.GameTime; predicates = 0;
        ApiEventManager.OnCanCast.AddListener(predicateOwner, caster, (unit, spell) => { if (spell == boost) predicates++; return true; });
        var cleansed = game.RequestHandler.OnMessage(peer.ClientId, new CastSpellRequest(4, true, false, caster.Position, caster.Position, 0));
        Check("cleanse_real_handler_relief_is_immediate", cleansed && !caster.Status.HasFlag(StatusFlags.Stunned) && !caster.Status.HasFlag(StatusFlags.Silenced)
            && caster.CanCast(q) && game.GameTime == timeBefore && predicates == 1, new { cleansed, predicates, game.GameTime });
        ApiEventManager.RemoveAllListenersForOwner(predicateOwner);

        var target = new Minion(game, caster, caster.Position + new Vector2(300, 0), "Blue_Minion_Basic", "TeleportCoreFixture", team: caster.Team);
        game.ObjectManager.AddObject(target);
        var startPosition = caster.Position; beforeMana = caster.Stats.CurrentMana;
        Check("teleport_validator_rejects_ally_champion_before_cost", !game.RequestHandler.OnMessage(peer.ClientId,
            new CastSpellRequest(5, true, false, ally.Position, ally.Position, ally.NetId)) && caster.Stats.CurrentMana == beforeMana && tp.State == SpellState.STATE_READY);
        var began = game.RequestHandler.OnMessage(peer.ClientId, new CastSpellRequest(5, true, false, target.Position, target.Position, target.NetId));
        game.Update(50);
        Check("teleport_real_channel_started", began && tp.State == SpellState.STATE_CHANNELING && caster.ChannelSpell == tp);
        var originalInfo = tp.CastInfo; var originalTargets = tp.CastInfo.Targets.Select(t => t.Unit?.NetId).ToArray();
        var premature = game.RequestHandler.OnMessage(peer.ClientId, new CastSpellRequest(5, true, false, caster.Position, caster.Position, 0));
        Check("teleport_recast_lockout_does_not_start_another_cast", !premature && tp.State == SpellState.STATE_CHANNELING && ReferenceEquals(originalInfo, tp.CastInfo)
            && originalTargets.SequenceEqual(tp.CastInfo.Targets.Select(t => t.Unit?.NetId)) && caster.Stats.CurrentMana == beforeMana);
        Check("recast_rejects_nonfinite_input_before_callback", !tp.Cast(new Vector2(float.NaN, 0), caster.Position) && tp.State == SpellState.STATE_CHANNELING);
        game.Update(1000);
        predicates = 0;
        ApiEventManager.OnCanCast.AddListener(predicateOwner, caster, (unit, spell) => { if (spell == tp) { predicates++; return false; } return true; });
        Check("recast_respects_predicate_once", !tp.Cast(caster.Position, caster.Position) && predicates == 1 && tp.State == SpellState.STATE_CHANNELING, predicates);
        ApiEventManager.RemoveAllListenersForOwner(predicateOwner);
        predicates = 0;
        ApiEventManager.OnCanCast.AddListener(predicateOwner, caster, (unit, spell) => { if (spell == tp) predicates++; return true; });
        var cancelMana = caster.Stats.CurrentMana;
        var cancelPosition = caster.Position;
        var canceled = game.RequestHandler.OnMessage(peer.ClientId, new CastSpellRequest(5, true, false, caster.Position, caster.Position, 0));
        Check("teleport_channel_cancel_uses_explicit_recast_without_cost", canceled && predicates == 1 && tp.State == SpellState.STATE_COOLDOWN
            && Math.Abs(tp.CurrentCooldown - 200) < .01f && caster.ChannelSpell == null && caster.Position == cancelPosition && caster.Stats.CurrentMana == cancelMana,
            new { canceled, predicates, tp.CurrentCooldown });
        ApiEventManager.RemoveAllListenersForOwner(predicateOwner);

        foreach (var old in target.GetBuffs().Where(b => b.Name == "SummonerTeleportTargetProtection").ToArray()) target.RemoveBuff(old);
        Buff Protection(float duration, Champion source)
        {
            var buff = new Buff(game, "SummonerTeleportTargetProtection", duration, 1, tp, target, source);
            target.AddBuff(buff); target.RefreshBuffStatusEffects(); return buff;
        }
        var parent = Protection(5, caster); var child = Protection(6, ally);
        target.RemoveBuff(child);
        Check("overlap_removes_exact_child_preserving_parent_mask", target.HasBuff(parent) && !target.HasBuff(child)
            && ReferenceEquals(target.GetBuffWithName(parent.Name), parent) && parent.StackCount == 1 && target.Status.HasFlag(StatusFlags.Invulnerable));
        target.RemoveBuff(parent);
        parent = Protection(5, caster); child = Protection(6, ally);
        target.RemoveBuff(parent);
        Check("overlap_parent_removal_promotes_live_child", !target.HasBuff(parent) && target.HasBuff(child)
            && ReferenceEquals(target.GetBuffWithName(child.Name), child) && child.StackCount == 1 && target.Status.HasFlag(StatusFlags.Invulnerable));
        target.RemoveBuff(child);
        parent = Protection(5, caster); child = Protection(.05f, ally);
        game.Update(100);
        Check("overlap_child_expiration_preserves_other_casters_protection", target.HasBuff(parent) && !target.HasBuff(child)
            && !parent.Elapsed() && target.Status.HasFlag(StatusFlags.Invulnerable));
        target.RemoveBuff(parent);

        // Cleanse can activate while airborne, but this independent displacement
        // remains active. No CC source or status inference is fabricated.
        boost.SetCooldown(0); caster.ApplyKnockup(1, enemy);
        var airborneCleanse = boost.Cast(caster.Position, caster.Position);
        Check("cleanse_during_airborne_does_not_remove_airborne", airborneCleanse && caster.IsAirborne && !caster.CanAttack());
    }
}
