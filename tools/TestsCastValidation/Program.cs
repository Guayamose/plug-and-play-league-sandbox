using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.Scripting.CSharp;
using GameServerLib.GameObjects;
using Newtonsoft.Json.Linq;

// One real initialized server per process. Content/template paths come from a
// known working map11 config; actors are replaced with a small diagnostic fixture.
if (args.Length is < 2 or > 3)
{
    Console.Error.WriteLine("Usage: TestsCastValidation <map11-config.json> <results.json> [port]");
    return 2;
}
var results = new Dictionary<string, object?>();
var failures = new List<string>();
void Check(string name, bool pass, object? observed = null)
{
    results[name] = new { passed = pass, observed };
    if (!pass) failures.Add(name);
    Console.WriteLine($"CAST {name}: {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
try
{
    var config = JObject.Parse(File.ReadAllText(args[0]));
    var template = (JObject)config["players"]![0]!;
    var actors = new JArray();
    for (var i = 0; i < 3; i++)
    {
        var actor = (JObject)template.DeepClone();
        actor["playerId"] = i + 1;
        actor["name"] = $"CastValidation{i}";
        actor["champion"] = "Annie";
        actor["team"] = i < 2 ? "BLUE" : "PURPLE";
        actor["summoner1"] = "SummonerBoost"; actor["summoner2"] = "SummonerTeleport";
        actor["runes"] = new JObject(); actor["talents"] = new JObject();
        actors.Add(actor);
    }
    config["players"] = actors;
    config["forcedStart"] = 0;
    var game = new GameServerLauncher(args.Length == 3 ? ushort.Parse(args[2]) : (ushort)55145, config.ToString(), 123).game;
    if (game.Map?.Id != 11 || game.ObjectManager == null) throw new InvalidOperationException("Map11 initialization failed.");
    game.Start();
    var players = game.PlayerManager.GetPlayers();
    var caster = players[0].Champion; var ally = players[1].Champion; var enemy = players[2].Champion;
    caster.SetPosition(new Vector2(7000, 7000)); ally.SetPosition(new Vector2(7000, 7100)); enemy.SetPosition(new Vector2(7100, 7000));
    game.Update(50);
    var q = caster.Spells[0];
    Check("real_targeted_ability", q.SpellName == "Disintegrate" && q.SpellData.TargetingType == TargetingType.Target, q.SpellName);
    Check("required_ability_script_loaded", !q.HasEmptyScript, q.Script.GetType().FullName);
    var cached = game.Config.ContentManager.GetSpellData(q.SpellName);
    Check("spell_data_is_not_shared_template", !ReferenceEquals(q.SpellData, cached)
        && !ReferenceEquals(q.SpellData, ally.Spells[0].SpellData) && !ReferenceEquals(q.SpellData, enemy.Spells[0].SpellData));
    var arrays = typeof(LeagueSandbox.GameServer.Content.SpellData).GetProperties().Where(p => p.PropertyType.IsArray).ToArray();
    Check("all_spell_data_arrays_are_instance_owned", arrays.Length > 0 && arrays.All(p =>
        !ReferenceEquals(p.GetValue(q.SpellData), p.GetValue(cached)) && !ReferenceEquals(p.GetValue(q.SpellData), p.GetValue(ally.Spells[0].SpellData))), arrays.Select(p => p.Name));
    var initialCost = q.SpellData.ManaCost[1]; var initialSpeed = q.SpellData.MissileSpeed;
    q.SpellData.ManaCost[1] += 123; q.SpellData.TargetingType = TargetingType.Self; q.SpellData.MissileSpeed = 7;
    Check("recast_mutation_does_not_contaminate_other_actor_or_template", cached.ManaCost[1] == initialCost && ally.Spells[0].SpellData.ManaCost[1] == initialCost
        && cached.TargetingType == TargetingType.Target && ally.Spells[0].SpellData.TargetingType == TargetingType.Target
        && cached.MissileSpeed == initialSpeed && ally.Spells[0].SpellData.MissileSpeed == initialSpeed);
    q.SpellData.ManaCost[1] = initialCost; q.SpellData.TargetingType = TargetingType.Target; q.SpellData.MissileSpeed = initialSpeed;
    string Snapshot(Spell spell) => JsonSerializer.Serialize(new { caster.Stats.CurrentMana, spell.CurrentAmmo, spell.CurrentCooldown, spell.State,
        spell.CastInfo.SpellNetID, spell.CastInfo.MissileNetID, spell.CastInfo.SpellLevel,
        position = new[] { spell.CastInfo.TargetPosition.X, spell.CastInfo.TargetPosition.Y, spell.CastInfo.TargetPosition.Z },
        end = new[] { spell.CastInfo.TargetPositionEnd.X, spell.CastInfo.TargetPositionEnd.Y, spell.CastInfo.TargetPositionEnd.Z },
        targets = spell.CastInfo.Targets.Select(t => t.Unit?.NetId).ToArray(), caster.MoveOrder, cast = caster.GetCastSpell()?.SpellName,
        queued = caster.SpellToCast?.SpellName, game.GameTime, enemyHealth = enemy.Stats.CurrentHealth });
    void Rejected(string name, Func<bool> cast, Spell? spell = null)
    {
        spell ??= q;
        var before = Snapshot(spell); var info = spell.CastInfo;
        bool accepted = cast();
        Check(name, !accepted && before == Snapshot(spell) && ReferenceEquals(info, spell.CastInfo), new { accepted, unchanged = before == Snapshot(spell) });
    }
    bool Handler(byte slot = 0, uint? target = null, Vector2? position = null, int client = 0) =>
        game.RequestHandler.OnMessage(client, new CastSpellRequest(slot, false, false, position ?? enemy.Position, position ?? enemy.Position, target ?? enemy.NetId));

    Rejected("rank_zero_direct", () => q.Cast(enemy.Position, enemy.Position, enemy));
    Rejected("rank_zero_handler", () => Handler());
    q.LevelUp();
    var enemyMinion = new Minion(game, null, caster.Position + new Vector2(110, 0), "Blue_Minion_Basic", "EnemyMinionFixture", team: enemy.Team);
    var allyMinion = new Minion(game, null, caster.Position + new Vector2(0, 110), "Blue_Minion_Basic", "AllyMinionFixture", team: caster.Team);
    var enemyWard = new Minion(game, null, caster.Position + new Vector2(120, 0), "SightWard", "EnemyWardFixture", team: enemy.Team, isWard: true);
    var allyWard = new Minion(game, null, caster.Position + new Vector2(0, 120), "SightWard", "AllyWardFixture", team: caster.Team, isWard: true);
    var camp = new MonsterCamp(game, new Vector3(7130, 0, 7000), 250, TeamId.TEAM_BLUE, "NeutralFixture", 300, false);
    var monster = new Monster(game, "NeutralFixture", "SRU_Blue", caster.Position + new Vector2(130, 0), Vector3.UnitX, camp);
    var lane = new LaneMinion(game, MinionSpawnType.MINION_TYPE_MELEE, caster.Position + new Vector2(140, 0), "FixtureBarracks",
        new List<Vector2> { caster.Position + new Vector2(140, 0) }, "Blue_Minion_Basic", team: enemy.Team);
    foreach (var unit in new AttackableUnit[] { enemyMinion, allyMinion, enemyWard, allyWard, monster, lane }) game.ObjectManager.AddObject(unit);
    var flags = q.SpellData.Flags;
    q.SpellData.Flags = SpellDataFlags.AffectEnemies | SpellDataFlags.AffectHeroes;
    Rejected("heroes_only_minion_direct", () => q.Cast(enemyMinion.Position, enemyMinion.Position, enemyMinion));
    Rejected("heroes_only_minion_handler", () => Handler(target: enemyMinion.NetId, position: enemyMinion.Position));
    Rejected("heroes_only_ward_direct", () => q.Cast(enemyWard.Position, enemyWard.Position, enemyWard));
    Rejected("heroes_only_ward_handler", () => Handler(target: enemyWard.NetId, position: enemyWard.Position));
    Check("heroes_only_enemy_hero_allowed", q.SpellData.IsValidTarget(caster, enemy));
    q.SpellData.Flags = flags;
    Check("ordinary_spell_minion_and_monster_allowed", q.SpellData.IsValidTarget(caster, enemyMinion) && q.SpellData.IsValidTarget(caster, monster));
    Check("ordinary_spell_cannot_hit_ward", !q.SpellData.IsValidTarget(caster, enemyWard));
    q.SpellData.Flags = SpellDataFlags.AffectAllSides | SpellDataFlags.AffectAllUnitTypes | SpellDataFlags.IgnoreEnemyMinion;
    Check("all_types_does_not_bypass_ignore_enemy_minion", !q.SpellData.IsValidTarget(caster, enemyMinion) && q.SpellData.IsValidTarget(caster, allyMinion));
    q.SpellData.Flags = SpellDataFlags.AffectEnemies | SpellDataFlags.AffectAllUnitTypes;
    Check("all_types_does_not_bypass_neutral_permission", !q.SpellData.IsValidTarget(caster, monster));
    q.SpellData.Flags = flags | SpellDataFlags.IgnoreLaneMinion;
    Check("lane_filter_excludes_only_lane", !q.SpellData.IsValidTarget(caster, lane) && q.SpellData.IsValidTarget(caster, enemyMinion));
    q.SpellData.Flags = flags | SpellDataFlags.IgnoreClones;
    Check("ignore_clones_does_not_grant_ordinary_minion_permission", !q.SpellData.IsValidTarget(caster, enemyMinion,
        SpellDataFlags.AffectEnemies | SpellDataFlags.AffectHeroes | SpellDataFlags.IgnoreClones));
    Check("ward_permission_explicit", q.SpellData.IsValidTarget(caster, enemyWard, SpellDataFlags.AffectEnemies | SpellDataFlags.AffectWards));
    Check("basic_attack_ward_exception", q.SpellData.IsValidTarget(caster, enemyWard, SpellDataFlags.AffectEnemies | SpellDataFlags.AffectMinions, isAutoAttack: true));
    q.SpellData.Flags = flags;
    foreach (var (name, friendly) in new[] { ("GarenR", false), ("VeigarPrimordialBurst", false), ("EyeOfTheStorm", true) })
    {
        var probe = new Spell(game, caster, name, 0); probe.LevelUp(); caster.Spells[0] = probe;
        Check(name + "_real_data_and_script", probe.SpellData.TargetingType == TargetingType.Target && !probe.HasEmptyScript);
        foreach (var target in new[] { friendly ? allyMinion : enemyMinion, friendly ? allyWard : enemyWard })
        {
            var initialHealth = target.Stats.CurrentHealth; var initialStatus = target.Status;
            var targetKind = target.IsWard ? "ward" : "minion";
            Rejected(name + "_rejects_" + targetKind + "_direct", () => probe.Cast(target.Position, target.Position, target), probe);
            Rejected(name + "_rejects_" + targetKind + "_handler", () => Handler(target: target.NetId, position: target.Position), probe);
            Check(name + "_" + targetKind + "_no_effect", target.Stats.CurrentHealth == initialHealth && target.Status == initialStatus);
        }
        Check(name + "_legitimate_hero_target", probe.SpellData.IsValidTarget(caster, friendly ? ally : enemy));
        probe.Deactivate();
    }
    caster.Spells[0] = q; caster.Stats.ManaCost[0] = q.SpellData.ManaCost[q.CastInfo.SpellLevel];
    Rejected("missing_target_direct", () => q.Cast(enemy.Position, enemy.Position));
    Rejected("missing_target_handler", () => Handler(target: 0));
    Rejected("ally_target_direct", () => q.Cast(ally.Position, ally.Position, ally));
    Rejected("ally_target_handler", () => Handler(target: ally.NetId));
    Rejected("unknown_peer_handler", () => Handler(client: 999));
    Rejected("unknown_slot_handler", () => Handler(slot: 255));
    Rejected("aux_slot_not_externally_castable", () => Handler(slot: 64));
    Rejected("unknown_target_handler", () => Handler(target: uint.MaxValue));
    Rejected("nan_position_direct", () => q.Cast(new Vector2(float.NaN, 1), enemy.Position, enemy));
    Rejected("infinite_end_direct", () => q.Cast(enemy.Position, new Vector2(1, float.PositiveInfinity), enemy));
    Rejected("nan_position_handler", () => Handler(position: new Vector2(float.NaN, 1)));
    var originalFlags = q.SpellData.Flags;
    q.SpellData.Flags &= ~SpellDataFlags.AffectEnemies;
    Rejected("enemy_flag_direct", () => q.Cast(enemy.Position, enemy.Position, enemy));
    Rejected("enemy_flag_handler", () => Handler());
    q.SpellData.Flags = originalFlags;
    typeof(AttackableUnit).GetProperty("IsDead")!.SetValue(enemy, true);
    Rejected("dead_target_direct", () => q.Cast(enemy.Position, enemy.Position, enemy));
    Rejected("dead_target_handler", () => Handler());
    Check("affect_dead_explicit_exception", q.SpellData.IsValidTarget(caster, enemy, originalFlags | SpellDataFlags.AffectDead));
    typeof(AttackableUnit).GetProperty("IsDead")!.SetValue(enemy, false);
    enemy.SetIsTargetableToTeam(caster.Team, false);
    Rejected("untargetable_team_direct", () => q.Cast(enemy.Position, enemy.Position, enemy));
    Rejected("untargetable_team_handler", () => Handler());
    Check("affect_untargetable_explicit_exception", q.SpellData.IsValidTarget(caster, enemy, originalFlags | SpellDataFlags.AffectUntargetable));
    enemy.SetIsTargetableToTeam(caster.Team, true);
    Check("not_affect_self_is_exclusion", !q.SpellData.IsValidTarget(caster, caster,
        SpellDataFlags.AffectFriends | SpellDataFlags.AffectHeroes | SpellDataFlags.NotAffectSelf));
    Check("friendly_self_without_exclusion_allowed", q.SpellData.IsValidTarget(caster, caster, SpellDataFlags.AffectFriends | SpellDataFlags.AffectHeroes));
    Check("cast_always_self_does_not_exclude_missile_victims", q.SpellData.IsValidTarget(caster, enemy, originalFlags | SpellDataFlags.AlwaysSelf));
    caster.SetStatus(StatusFlags.Silenced, true);
    Rejected("silenced_owner_direct", () => q.Cast(enemy.Position, enemy.Position, enemy));
    Rejected("silenced_owner_handler", () => Handler());
    caster.SetStatus(StatusFlags.Silenced, false);
    typeof(AttackableUnit).GetProperty("IsDead")!.SetValue(caster, true);
    Rejected("dead_owner_direct", () => q.Cast(enemy.Position, enemy.Position, enemy));
    Rejected("dead_owner_handler", () => Handler());
    typeof(AttackableUnit).GetProperty("IsDead")!.SetValue(caster, false);
    var initialMana = caster.Stats.CurrentMana;
    caster.Stats.CurrentMana = 0;
    Rejected("insufficient_mana_direct", () => q.Cast(enemy.Position, enemy.Position, enemy));
    Rejected("insufficient_mana_handler", () => Handler());
    caster.Stats.CurrentMana = initialMana;
    q.SetCooldown(10);
    Rejected("cooldown_direct", () => q.Cast(enemy.Position, enemy.Position, enemy));
    Rejected("cooldown_handler", () => Handler());
    q.SetCooldown(0);

    CastInfo Info(byte level, byte slot = 0) => new() { Owner = caster, SpellSlot = slot, SpellLevel = level,
        TargetPosition = new Vector3(enemy.Position.X, 0, enemy.Position.Y), TargetPositionEnd = new Vector3(enemy.Position.X, 0, enemy.Position.Y),
        Targets = new List<CastTarget> { new(enemy, HitResult.HIT_Normal) } };
    Rejected("manual_rank_zero", () => q.Cast(Info(0), true));
    Rejected("manual_rank_out_of_bounds", () => q.Cast(Info(255), true));
    Rejected("manual_wrong_slot", () => q.Cast(Info(1, 255), true));
    Rejected("manual_missing_targets", () => q.Cast(new CastInfo { Owner = caster, SpellSlot = 0, SpellLevel = 1 }, true));
    var forged = Info(1); forged.Owner = ally;
    Rejected("manual_wrong_owner", () => q.Cast(forged, true));
    var nanManual = Info(1); nanManual.TargetPosition = new Vector3(1, float.NaN, 1);
    Rejected("manual_nan_height", () => q.Cast(nanManual, true));
    var chargePosition = new Vector3(7100, 0, 7000);
    Rejected("charge_unsupported", () => game.RequestHandler.OnMessage(0, new SpellChargeUpdateReq(0, false, chargePosition)));
    Rejected("charge_unknown_peer", () => game.RequestHandler.OnMessage(999, new SpellChargeUpdateReq(0, false, chargePosition)));
    Rejected("charge_unknown_slot", () => game.RequestHandler.OnMessage(0, new SpellChargeUpdateReq(255, false, chargePosition)));
    Rejected("charge_nan", () => game.RequestHandler.OnMessage(0, new SpellChargeUpdateReq(0, false, new Vector3(float.NaN, 0, 1))));

    // Exercise the generic toggle mechanism on this real spell instance without
    // running its eventual hit callback: the fixture changes only per-instance data.
    q.SpellData.IsToggleSpell = true; q.SpellData.TargetingType = TargetingType.Self;
    q.SetSpellToggle(true); caster.Stats.CurrentMana = 0;
    Check("toggle_off_allowed_without_mana_and_costs_zero", q.Cast(caster.Position, caster.Position) && caster.Stats.CurrentMana == 0);
    q.ResetSpellCast(); caster.SetCastSpell(null); caster.SetSpellToCast(null, Vector2.Zero);
    caster.UpdateMoveOrder(OrderType.Stop, true); q.SetSpellToggle(false);
    q.SpellData.IsToggleSpell = false; q.SpellData.TargetingType = TargetingType.Target; caster.Stats.CurrentMana = initialMana;
    q.SpellData.ChannelDuration[1] = 3;
    q.Channel();
    q.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Move);
    var interruptedCooldown = q.CurrentCooldown;
    Check("cancelled_channel_starts_cooldown", q.State == SpellState.STATE_COOLDOWN && interruptedCooldown > 0 && caster.ChannelSpell == null && q.CurrentChannelDuration == 0);
    q.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Move);
    Check("channel_cancel_idempotent", q.State == SpellState.STATE_COOLDOWN && q.CurrentCooldown == interruptedCooldown);
    q.SetCooldown(0); q.SpellData.ChannelDuration[1] = 0;

    // Main abilities and basic attacks exercise different rank/status gates.
    var attack = caster.AutoAttackSpell;
    var attackFlags = attack.SpellData.Flags;
    attack.SpellData.Flags = SpellDataFlags.AffectEnemies | SpellDataFlags.AffectBuildings; // Actual MalphiteBasicAttack2 mask, 5120.
    Check("incomplete_basic_attack_mask_allows_attack_categories", new AttackableUnit[] { enemy, enemyMinion, enemyWard, monster }.All(t =>
        attack.SpellData.IsValidTarget(caster, t, 0, true)));
    Check("basic_attack_rejects_allies_even_when_ability_flags_allow_friends", !attack.SpellData.IsValidTarget(caster, ally,
        SpellDataFlags.AffectAllSides | SpellDataFlags.AffectAllUnitTypes, true));
    var attackMana = caster.Stats.CurrentMana;
    Check("rank_zero_basic_attack_allowed", attack.CastInfo.SpellLevel == 0 && attack.Cast(enemy.Position, enemy.Position, enemy)
        && caster.Stats.CurrentMana == attackMana, new { rank = attack.CastInfo.SpellLevel, attack.State });
    // Finish/cancel the attack through the engine before requesting a normal spell.
    attack.ResetSpellCast();
    caster.SetTargetUnit(null, true);
    caster.SetCastSpell(null);
    caster.StopMovement(); caster.UpdateMoveOrder(OrderType.Stop, true);
    var wardCast = attack.Cast(enemyWard.Position, enemyWard.Position, enemyWard);
    Check("real_basic_attack_can_target_enemy_ward", wardCast);
    if (wardCast)
    {
        var healthBefore = enemyWard.Stats.CurrentHealth;
        var missile = attack.CreateSpellMissile(new MissileParameters { Type = MissileType.Target });
        missile.CheckFlagsForUnit(enemyWard); // Direct impact delivery; flight/pathing is not under test.
        Check("basic_attack_missile_retains_ward_exception", enemyWard.Stats.CurrentHealth < healthBefore && missile.IsToRemove(), new { healthBefore, healthAfter = enemyWard.Stats.CurrentHealth });
    }
    attack.ResetSpellCast(); caster.SetTargetUnit(null, true); caster.SetCastSpell(null);
    caster.StopMovement(); caster.UpdateMoveOrder(OrderType.Stop, true);
    attack.SpellData.Flags = attackFlags;
    var beforeMana = caster.Stats.CurrentMana;
    var expected = q.SpellData.ManaCost[q.CastInfo.SpellLevel] * (1 - caster.Stats.SpellCostReduction);
    var accepted = Handler();
    Check("valid_target_cast_consumes_once", accepted && Math.Abs(beforeMana - caster.Stats.CurrentMana - expected) < 0.01f,
        new { accepted, beforeMana, afterMana = caster.Stats.CurrentMana, expected });
    Rejected("active_cast_cannot_recast", () => Handler());
    SummonerCoreCases.Run(game, caster, ally, enemy, Check);
    game.Stop();
}
catch (Exception e)
{
    failures.Add("exception"); results["exception"] = e.ToString(); Console.Error.WriteLine(e);
}
results["failed_checks"] = failures; results["passed_all"] = failures.Count == 0;
File.WriteAllText(args[1], JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
