using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

if (args.Length < 2 || args.Length > 4)
{ Console.Error.WriteLine("SummonersRemaining <config.json> <result.json> [port] [case]"); return 2; }
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
var scenario = args.Length > 3 ? args[3] : "cleanse_cc";
var checks = new Dictionary<string, object>();
var failures = new List<string>();
var serialization = new JsonSerializerOptions { WriteIndented = true, IncludeFields = true };
var runtime = new[] { typeof(Game).Assembly, typeof(TeamId).Assembly, Assembly.GetExecutingAssembly() }
    .ToDictionary(a => a.GetName().Name!, a => new { path = a.Location, sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(a.Location))) });
LoggerProvider.GetLogger();
var sink = new EngineErrorSink(); sink.ActivateOptions();
var hierarchy = (Hierarchy)LogManager.GetRepository(Assembly.GetEntryAssembly());
hierarchy.Root.AddAppender(sink); hierarchy.Root.Level = Level.Warn; hierarchy.Configured = true;
void Check(string name, bool passed, object observed)
{
    checks.Add(name, new { passed, observed }); if (!passed) failures.Add(name);
    Console.WriteLine($"SUMMONERS {scenario}/{name}: {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed, serialization)}");
}
bool Near(float actual, float expected, float tolerance = .08f) => Math.Abs(actual - expected) <= tolerance;
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]))!;
    var roster = config["players"]!.AsArray();
    if (roster.Count < 5) throw new InvalidOperationException("Fixture needs two blue players followed by three purple players.");
    for (int i = 0; i < roster.Count; i++)
    {
        roster[i]!["champion"] = i < 2 ? "Ezreal" : i == 2 ? "Warwick" : i == 3 ? "Leona" : "Ashe";
        roster[i]!["team"] = i < 2 ? "BLUE" : "PURPLE";
        roster[i]!["summoner1"] = i < 2 ? scenario.StartsWith("cv", StringComparison.Ordinal) ? "SummonerClairvoyance" : "SummonerBoost" : "SummonerExhaust";
        roster[i]!["summoner2"] = i < 2 ? "SummonerTeleport" : "SummonerDot";
        roster[i]!["runes"] = new JsonObject(); roster[i]!["talents"] = new JsonObject();
    }
    var launcher = new GameServerLauncher(args.Length > 2 ? ushort.Parse(args[2]) : (ushort)55520, config.ToJsonString(), 420);
    var game = launcher.game; game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var players = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var actor = players[0]; var twin = players[1]; var enemy = players[2]; var leona = players[3]; var distant = players[4];
    foreach (var unit in players)
    {
        unit.Stats.Level = 18; unit.Stats.HealthPoints.BaseValue = 10000; unit.Stats.CurrentHealth = 10000;
        unit.Stats.ManaPoints.BaseValue = 10000; unit.Stats.CurrentMana = 10000;
        unit.Stats.HealthRegeneration.BaseValue = 0; unit.Stats.ManaRegeneration.BaseValue = 0;
        unit.Stats.Armor.BaseValue = 0; unit.Stats.MagicResist.BaseValue = 0;
        unit.SetPosition(new Vector2(5000, 5000)); unit.UpdateMoveOrder(OrderType.Hold, false); unit.PauseAI(true);
    }
    actor.SetPosition(new Vector2(7000, 7000)); twin.SetPosition(new Vector2(6800, 7000));
    enemy.SetPosition(new Vector2(7300, 7000)); leona.SetPosition(new Vector2(7400, 7200)); distant.SetPosition(new Vector2(4500, 4500));
    void Step(float milliseconds)
    { while (milliseconds > .001f) { float delta = Math.Min(25, milliseconds); game.Update(delta); milliseconds -= delta; } }
    bool Cast(Champion caster, byte slot, AttackableUnit? target = null, Vector2? location = null)
    {
        Vector2 point = location ?? target?.Position ?? caster.Position;
        return game.RequestHandler.OnMessage(caster.ClientId, new CastSpellRequest(slot, slot >= 4 && slot <= 5, false, point, point, target?.NetId ?? 0));
    }
    Buff Debuff(string name, float duration, Champion victim, Champion? caster = null)
    { caster ??= enemy; return ApiFunctionManager.AddBuff(name, duration, 1, caster.Spells[0], victim, caster); }
    Minion Anchor(bool ward = false, Vector2? position = null)
    {
        var minion = new Minion(game, actor, position ?? new Vector2(9500, 8500), ward ? "SightWard" : "SRU_OrderMinionMelee", "summoner_anchor", team: actor.Team, isWard: ward);
        game.ObjectManager.AddObject(minion); minion.PauseAI(true); Step(25); return minion;
    }
    BaseTurret Tower() => game.ObjectManager.GetObjects().Values.OfType<LaneTurret>().First(t => t.Team == actor.Team && t.Type != TurretType.FOUNTAIN_TURRET);
    void FixtureDeath(AttackableUnit unit)
    {
        // Isolate lifecycle/removal rather than claiming a legal objective kill.
        typeof(AttackableUnit).GetProperty(nameof(AttackableUnit.IsDead))!.SetValue(unit, true);
        unit.Stats.CurrentHealth = 0;
        unit.Die(new DeathData { Unit = unit, Killer = enemy, DamageType = DamageType.DAMAGE_TYPE_TRUE, DamageSource = DamageSource.DAMAGE_SOURCE_SPELL });
    }
    var spell = actor.Spells[4]; var teleport = actor.Spells[5];
    Step(50);
    switch (scenario)
    {
        case "cleanse_cc":
        {
            var stun = Debuff("Stun", 5, actor); var root = Debuff("LeonaZenithBladeRoot", 5, actor);
            Debuff("Silence", 5, actor); Debuff("LeonaSolarFlareSlow", 5, actor); Step(25);
            Check("combined_cc_blocks_actions", !actor.CanMove() && !actor.CanCast(), new { actor.Status });
            actor.SetStatus(StatusFlags.NearSighted, true);
            Check("cleanse_accepted_during_cc", Cast(actor, 4), new { actor.Status });
            Check("cleanse_immediate_relief_preserves_nearsight", actor.CanMove() && actor.CanCast() && actor.Status.HasFlag(StatusFlags.NearSighted) && stun.Elapsed() && root.Elapsed(), new { actor.Status, stunExpired = stun.Elapsed(), rootExpired = root.Elapsed() });
            Check("cleanse_cooldown210", Near(spell.CurrentCooldown, 210) && !Cast(actor, 4), new { spell.CurrentCooldown });
            break;
        }
        case "cleanse_ignite":
        {
            Check("ignite_actual_cast", Cast(enemy, 5, actor), new { }); Step(1100);
            float hp = actor.Stats.CurrentHealth;
            Check("cleanse_ignite_cast", Cast(actor, 4), new { });
            actor.TakeHeal(actor, 100);
            Check("cleanse_preserves_ignite_wound", Near(actor.Stats.CurrentHealth - hp, 50) && !actor.HasBuff("SummonerDot"), new { healed = actor.Stats.CurrentHealth - hp, actor.Stats.HealingReceivedMultiplier });
            hp = actor.Stats.CurrentHealth; Step(2500);
            Check("cleanse_stops_remaining_ignite_ticks", Near(actor.Stats.CurrentHealth, hp), new { healthBefore = hp, after = actor.Stats.CurrentHealth });
            Step(1500); hp = actor.Stats.CurrentHealth; actor.TakeHeal(actor, 100);
            Check("ignite_wound_expires_at_original_boundary", Near(actor.Stats.CurrentHealth - hp, 100), new { healed = actor.Stats.CurrentHealth - hp, actor.Stats.HealingReceivedMultiplier });
            break;
        }
        case "cleanse_exhaust":
        {
            float speed = actor.GetMoveSpeed();
            Check("exhaust_actual_cast", Cast(enemy, 4, actor), new { }); Step(25);
            Check("exhaust_really_slows", actor.GetMoveSpeed() < speed, new { speed = actor.GetMoveSpeed(), original = speed });
            Check("cleanse_exhaust_cast", Cast(actor, 4), new { });
            Check("cleanse_removes_all_exhaust_components", Near(actor.GetMoveSpeed(), speed) && !actor.HasBuff("SummonerExhaustDebuff"), new { speed = actor.GetMoveSpeed(), original = speed });
            float hp = enemy.Stats.CurrentHealth;
            enemy.TakeDamage(actor, 100, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Check("cleanse_detaches_exhaust_damage_listener", Near(hp - enemy.Stats.CurrentHealth, 100), new { damage = hp - enemy.Stats.CurrentHealth });
            break;
        }
        case "cleanse_relief": case "cleanse_relief_tenacity":
        {
            actor.Stats.Tenacity.BaseValue = scenario.EndsWith("tenacity", StringComparison.Ordinal) ? .35f : 0;
            Check("relief_cast", Cast(actor, 4), new { });
            var incoming = Debuff("Stun", 2, actor); float expected = 2 * .35f * (1 - actor.Stats.Tenacity.Total);
            Check("incoming_cc_duration_multiplicative", Near(incoming.Duration, expected), new { incoming.Duration, expected });
            Step(expected * 1000 + 25);
            Check("reduced_cc_expires", incoming.Elapsed() && actor.CanCast(), new { actor.Status });
            Step(3100); var normal = Debuff("Stun", 2, actor);
            Check("relief_expiration_restores_normal_duration", Near(normal.Duration, 2 * (1 - actor.Stats.Tenacity.Total)), new { normal.Duration });
            break;
        }
        case "cleanse_suppression":
        {
            var suppression = Debuff("WarwickDuressSuppression", 2, actor); Step(25);
            Check("suppression_cannot_be_cleansed", !Cast(actor, 4) && !suppression.Elapsed() && spell.State == SpellState.STATE_READY, new { actor.Status, spell.State, suppression.Duration });
            break;
        }
        case "cleanse_stasis":
        {
            actor.SetStatus(StatusFlags.Stasis, true);
            Check("cleanse_rejected_during_stasis", !Cast(actor, 4) && spell.State == SpellState.STATE_READY,
                new { actor.Status, spell.State }); break;
        }
        case "cleanse_relief_exceptions":
        {
            Check("relief_exceptions_cast", Cast(actor, 4), new { });
            var suppression = Debuff("WarwickDuressSuppression", 2, actor);
            actor.ApplyKnockup(1.5f, enemy); Step(1400);
            Check("relief_does_not_shorten_suppression_or_airborne", Near(suppression.Duration, 2) && actor.IsAirborne,
                new { suppression.Duration, actor.IsAirborne });
            Step(200); Check("airborne_expires_while_suppression_remains", !actor.IsAirborne && actor.Status.HasFlag(StatusFlags.Suppressed), new { actor.IsAirborne, actor.Status });
            Step(450); Check("suppression_keeps_original_lifetime", !actor.Status.HasFlag(StatusFlags.Suppressed), new { actor.Status }); break;
        }
        case "cleanse_airborne":
        {
            actor.ApplyKnockup(1.5f, enemy); Debuff("LeonaSolarFlareSlow", 5, actor); Step(25);
            bool accepted = Cast(actor, 4);
            Check("cleanse_does_not_remove_airborne", actor.IsAirborne && !actor.CanMove(), new { accepted, actor.IsAirborne, actor.AirborneHeight });
            Step(1500); Check("airborne_keeps_its_original_lifetime", !actor.IsAirborne, new { actor.IsAirborne });
            break;
        }
        case "cleanse_mark":
        {
            Debuff("LeonaSunlight", 3.5f, actor, leona); Debuff("Stun", 2, actor, leona); Step(25);
            Check("cleanse_mark_cast", Cast(actor, 4), new { });
            Check("cleanse_preserves_non_cc_mark", actor.HasBuff("LeonaSunlight") && !actor.HasBuffType(BuffType.STUN) && actor.CanCast(), new { actor.Status, sunlight = actor.HasBuff("LeonaSunlight") });
            break;
        }
        case "cleanse_multi":
        {
            Debuff("Stun", 5, actor); Debuff("Stun", 5, twin); Step(25);
            Check("multi_first_cleanse", Cast(actor, 4), new { });
            Check("multi_other_cc_untouched", actor.CanCast() && !twin.CanCast(), new { first = actor.Status, second = twin.Status });
            var cc = Debuff("LeonaDaybreakStun", 2, twin);
            Check("multi_relief_not_global", Near(cc.Duration, 2), new { cc.Duration });
            Check("multi_second_cleanse", Cast(twin, 4), new { });
            Check("multi_second_recovers", twin.CanCast(), new { twin.Status });
            break;
        }
        case "cleanse_does_not_cancel_teleport":
        {
            var minion = Anchor(); Check("cleanse_tp_start", Cast(actor, 5, minion), new { }); Step(1025);
            Check("cleanse_during_tp", Cast(actor, 4), new { });
            Check("cleanse_leaves_tp_channel", actor.ChannelSpell == teleport && teleport.State == SpellState.STATE_CHANNELING, new { teleport.State });
            Step(2600); Check("cleanse_tp_finishes", Vector2.Distance(actor.Position, minion.Position) < 100, new { actor.Position, target = minion.Position });
            break;
        }
        case "cleanse_dead":
        {
            actor.TakeDamage(enemy, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Step(25);
            Check("dead_cleanse_rejected", !Cast(actor, 4) && spell.State == SpellState.STATE_READY, new { actor.IsDead, spell.State }); break;
        }
        case "cleanse_summoner_cdr": case "cv_summoner_cdr":
        {
            actor.Stats.SummonerCooldownReduction = .1f; actor.Stats.CooldownReduction.FlatBonus = .4f;
            float expected = scenario.StartsWith("cv", StringComparison.Ordinal) ? 49.5f : 189;
            Check("summoner_cdr_cast", Cast(actor, 4, location: new Vector2(11000, 11000)), new { });
            Check("summoner_uses_only_its_own_cdr", Near(spell.CurrentCooldown, expected), new { spell.CurrentCooldown, expected, ordinaryCdr = actor.Stats.CooldownReduction.Total, actor.Stats.SummonerCooldownReduction }); break;
        }
        case "cv_dead":
        {
            actor.TakeDamage(enemy, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Step(25);
            int regions = game.ObjectManager.GetObjects().Values.OfType<Region>().Count();
            Check("dead_cv_rejected_without_region", !Cast(actor, 4, location: new Vector2(11000, 11000)) && spell.State == SpellState.STATE_READY && game.ObjectManager.GetObjects().Values.OfType<Region>().Count() == regions, new { actor.IsDead, spell.State }); break;
        }
        case "tp_minion": case "tp_ward": case "tp_turret": case "tp_dead_turret":
        {
            AttackableUnit target = scenario.Contains("turret", StringComparison.Ordinal) ? Tower() : Anchor(scenario == "tp_ward", scenario == "tp_ward" ? new Vector2(7000, 11000) : null);
            if (scenario == "tp_ward")
            {
                target.SetStatus(StatusFlags.Stealthed, true); twin.SetPosition(target.Position + new Vector2(0, 200)); twin.SetStatus(StatusFlags.Stealthed, true); Step(25);
                Check("tp_ward_initially_hidden_to_enemy", !game.ObjectManager.PlayerHasVisionOn(enemy, target) && !game.ObjectManager.PlayerHasVisionOn(enemy, twin), new { target.Status, twinStatus = twin.Status, target.Position, twinPosition = twin.Position, nearbyAllyVisible = game.ObjectManager.PlayerHasVisionOn(enemy, twin) });
            }
            if (scenario == "tp_dead_turret") { FixtureDeath(target); Step(25); Check("dead_tower_removed_but_retained_as_anchor", game.ObjectManager.GetObjectById(target.NetId) == null && game.ObjectManager.GetTurretById(target.NetId) == target, new { target.IsDead, removed = game.ObjectManager.GetObjectById(target.NetId) == null }); }
            Vector2 origin = actor.Position; float expectedCooldown = target is BaseTurret ? 240 : 300;
            actor.Stats.CooldownReduction.BaseValue = .4f;
            Check("tp_cast", Cast(actor, 5, target), new { target = target.GetType().Name, target.IsDead }); Step(25);
            Check("tp_channel_starts_3_5_seconds", teleport.State == SpellState.STATE_CHANNELING && Near(teleport.CurrentChannelDuration, 3.5f), new { teleport.State, teleport.CurrentChannelDuration });
            if (scenario == "tp_ward")
            {
                // Co-locate only for this synchronous sight query: radius zero
                // alone must not accidentally reveal a different hidden unit.
                twin.SetPosition(target.Position);
                Check("tp_marker_reveals_only_ward_target", game.ObjectManager.PlayerHasVisionOn(enemy, target) && !game.ObjectManager.PlayerHasVisionOn(enemy, twin), new { wardVisible = game.ObjectManager.PlayerHasVisionOn(enemy, target), nearbyAllyVisible = game.ObjectManager.PlayerHasVisionOn(enemy, twin), samePosition = target.Position == twin.Position });
                twin.SetPosition(target.Position + new Vector2(0, 200));
            }
            if (target is Minion)
            {
                float hp = target.Stats.CurrentHealth; target.TakeDamage(enemy, 1000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
                Check("tp_anchor_protected_immobile", Near(target.Stats.CurrentHealth, hp) && !((Minion)target).CanMove(), new { hp, after = target.Stats.CurrentHealth, target.Status });
            }
            Step(3450); Check("tp_does_not_arrive_early", Vector2.Distance(actor.Position, origin) < 1, new { actor.Position, origin });
            var expectedLanding = game.Map.NavigationGrid.GetClosestTerrainExit(target.Position, actor.PathfindingRadius + 1f);
            Step(100); Check("tp_arrives_and_uses_correct_cooldown", Vector2.Distance(actor.Position, expectedLanding) < 100 && Near(teleport.CurrentCooldown, expectedCooldown, .2f), new { actor.Position, destination = target.Position, expectedLanding, teleport.CurrentCooldown, expectedCooldown });
            if (target is Minion) Check("tp_anchor_protection_removed", !target.Status.HasFlag(StatusFlags.Invulnerable), new { target.Status });
            break;
        }
        case "tp_cancel":
        {
            var target = Anchor(); Vector2 origin = actor.Position;
            Check("tp_cancel_start", Cast(actor, 5, target), new { }); Step(525);
            Check("tp_cancel_one_second_lockout", !Cast(actor, 5) && teleport.State == SpellState.STATE_CHANNELING, new { teleport.State });
            Step(600); Check("tp_recast_without_target", Cast(actor, 5), new { });
            Check("tp_cancel_cd200_and_cleanup", teleport.State == SpellState.STATE_COOLDOWN && Near(teleport.CurrentCooldown, 200) && !target.Status.HasFlag(StatusFlags.Invulnerable), new { teleport.State, teleport.CurrentCooldown, target.Status });
            Step(4000); Check("tp_cancel_never_teleports", Vector2.Distance(actor.Position, origin) < 1, new { actor.Position, origin }); break;
        }
        case "tp_summoner_cdr_cancel":
        {
            actor.Stats.SummonerCooldownReduction = .1f; actor.Stats.CooldownReduction.FlatBonus = .4f;
            var target = Anchor(); Check("tp_cdr_start", Cast(actor, 5, target), new { }); Step(1125);
            Check("tp_cdr_cancel", Cast(actor, 5), new { });
            Check("tp_cancel_refund_respects_summoner_cdr", Near(teleport.CurrentCooldown, 180), new { teleport.CurrentCooldown, expected = 180 }); break;
        }
        case "tp_interrupt": case "tp_death": case "tp_target_death":
        {
            var target = Anchor(); Vector2 origin = actor.Position;
            Check("tp_interrupt_start", Cast(actor, 5, target), new { }); Step(1025);
            if (scenario == "tp_death") actor.TakeDamage(enemy, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            else if (scenario == "tp_target_death") FixtureDeath(target);
            else Debuff("Stun", 1, actor);
            Step(25);
            Check("tp_interruption_cleans_target_and_refunds", teleport.State == SpellState.STATE_COOLDOWN && Near(teleport.CurrentCooldown, 200, .1f) && !target.Status.HasFlag(StatusFlags.Invulnerable), new { teleport.State, teleport.CurrentCooldown, target.Status, actor.IsDead });
            Step(4000); Check("tp_interrupted_never_arrives", Vector2.Distance(actor.Position, origin) < 1, new { actor.Position, origin }); break;
        }
        case "tp_multi_same": case "tp_multi_cancel_second":
        {
            var target = Anchor(); Vector2 origin = actor.Position, twinOrigin = twin.Position;
            Check("tp_multi_first", Cast(actor, 5, target), new { }); Step(25);
            Check("tp_multi_second", Cast(twin, 5, target), new { }); Step(1100);
            bool cancelSecond = scenario == "tp_multi_cancel_second";
            Check("tp_multi_cancel_one", Cast(cancelSecond ? twin : actor, 5), new { cancelSecond });
            Step(50);
            Check("tp_other_channel_keeps_target_protected", target.Status.HasFlag(StatusFlags.Invulnerable) && (cancelSecond ? actor : twin).Spells[5].State == SpellState.STATE_CHANNELING, new { target.Status, state = (cancelSecond ? actor : twin).Spells[5].State });
            Step(2600);
            Check("tp_other_arrives_canceled_stays", cancelSecond
                ? Vector2.Distance(actor.Position, target.Position) < 100 && Vector2.Distance(twin.Position, twinOrigin) < 1
                : Vector2.Distance(twin.Position, target.Position) < 100 && Vector2.Distance(actor.Position, origin) < 1,
                new { first = actor.Position, second = twin.Position, target = target.Position });
            Check("tp_multi_cleanup_after_last", !target.Status.HasFlag(StatusFlags.Invulnerable), new { target.Status }); break;
        }
        case "tp_multi_targets":
        {
            var tower = Tower(); var minion = Anchor();
            Check("tp_two_distinct_casts", Cast(actor, 5, tower) && Cast(twin, 5, minion), new { }); Step(3650);
            var towerLanding = game.Map.NavigationGrid.GetClosestTerrainExit(tower.Position, actor.PathfindingRadius + 1f);
            Check("tp_destinations_and_cooldowns_are_instance_local", Vector2.Distance(actor.Position, towerLanding) < 100 && Vector2.Distance(twin.Position, minion.Position) < 100 && Near(actor.Spells[5].CurrentCooldown, 240, .2f) && Near(twin.Spells[5].CurrentCooldown, 300, .2f), new { first = actor.Position, second = twin.Position, towerLanding, firstCd = actor.Spells[5].CurrentCooldown, secondCd = twin.Spells[5].CurrentCooldown }); break;
        }
        case "tp_enemy": case "tp_champion": case "tp_dead_minion": case "tp_no_target": case "tp_rooted":
        {
            AttackableUnit? target = scenario == "tp_no_target" ? null : scenario == "tp_enemy" ? enemy : scenario == "tp_champion" ? twin : Anchor();
            if (scenario == "tp_dead_minion") { FixtureDeath(target!); Step(25); }
            if (scenario == "tp_rooted") { Debuff("LeonaZenithBladeRoot", 2, actor); Step(25); }
            float mana = actor.Stats.CurrentMana;
            Check("tp_invalid_target_or_state_rejected_before_effect", !Cast(actor, 5, target) && teleport.State == SpellState.STATE_READY && Near(actor.Stats.CurrentMana, mana), new { teleport.State, actor.Stats.CurrentMana, actor.Status }); break;
        }
        case "cv_vision": case "cv_death": case "cv_multi":
        {
            var area = new Vector2(11000, 11000); enemy.SetPosition(area); leona.SetPosition(area + new Vector2(1600, 0)); distant.SetPosition(area + new Vector2(150, 0)); distant.SetStatus(StatusFlags.Stealthed, true); Step(50);
            Check("cv_area_was_hidden", !game.ObjectManager.PlayerHasVisionOn(actor, enemy), new { });
            Check("cv_actual_cast", Cast(actor, 4, location: area), new { }); Step(25);
            Check("cv_real_team_sight_not_true_sight_or_global", game.ObjectManager.PlayerHasVisionOn(actor, enemy) && game.ObjectManager.PlayerHasVisionOn(twin, enemy) && !game.ObjectManager.PlayerHasVisionOn(actor, leona) && !game.ObjectManager.PlayerHasVisionOn(actor, distant), new { enemy = game.ObjectManager.PlayerHasVisionOn(actor, enemy), outside = game.ObjectManager.PlayerHasVisionOn(actor, leona), stealth = game.ObjectManager.PlayerHasVisionOn(actor, distant), spell.CurrentCooldown });
            Check("cv_cooldown55", spell.CurrentCooldown > 54 && spell.CurrentCooldown <= 55 && !Cast(actor, 4, location: area), new { spell.CurrentCooldown });
            if (scenario == "cv_death") actor.TakeDamage(enemy, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            if (scenario == "cv_multi") { Step(2000); Check("cv_second_instance_cast", Cast(twin, 4, location: area + new Vector2(250, 0)), new { }); }
            Step(scenario == "cv_multi" ? 2500 : 4500);
            Check("cv_vision_persists_through_4_5s_and_caster_death", game.ObjectManager.PlayerHasVisionOn(twin, enemy), new { actor.IsDead, visible = game.ObjectManager.PlayerHasVisionOn(twin, enemy) });
            Step(600);
            Check("cv_first_region_expiration", game.ObjectManager.PlayerHasVisionOn(twin, enemy) == (scenario == "cv_multi"), new { visible = game.ObjectManager.PlayerHasVisionOn(twin, enemy), remainingRegions = game.ObjectManager.GetObjects().Values.OfType<Region>().Count(r => r.VisionRadius == 1200) });
            if (scenario == "cv_multi") { Step(2100); Check("cv_other_region_has_independent_lifetime", !game.ObjectManager.PlayerHasVisionOn(twin, enemy), new { visible = game.ObjectManager.PlayerHasVisionOn(twin, enemy) }); }
            break;
        }
        case "cv_channel":
        {
            var target = Anchor(); Check("cv_tp_start", Cast(actor, 5, target), new { }); Step(1025);
            Check("cv_cast_during_channel", Cast(actor, 4, location: new Vector2(11000, 11000)), new { });
            Check("cv_preserves_existing_tp_channel", actor.ChannelSpell == teleport && teleport.State == SpellState.STATE_CHANNELING, new { teleport.State });
            Step(2600); Check("cv_tp_finishes", Vector2.Distance(actor.Position, target.Position) < 100, new { actor.Position, target = target.Position }); break;
        }
        case "cv_silenced":
        {
            Debuff("Silence", 2, actor); Step(25);
            Check("cv_can_cast_silenced", Cast(actor, 4, location: new Vector2(11000, 11000)), new { actor.Status, spell.State }); break;
        }
        default: throw new ArgumentException("Unknown case: " + scenario);
    }
    var cachedTeleport = game.Config.ContentManager.GetSpellData("SummonerTeleport");
    Check("cached_teleport_template_is_unchanged", cachedTeleport.Cooldown.All(cd => Near(cd, 300))
        && (cachedTeleport.Flags & (SpellDataFlags.AffectDead | SpellDataFlags.AffectUntargetable)) == 0,
        new { flags = cachedTeleport.Flags, cooldowns = cachedTeleport.Cooldown });
    Check("no_engine_error_or_exception", sink.Errors == 0 && sink.Exceptions == 0, new { sink.Errors, sink.Exceptions, sink.Messages });
    game.Stop();
}
catch (Exception ex) { failures.Add("exception"); checks["exception"] = ex.ToString(); Console.Error.WriteLine(ex); }
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { scenario, runtime, passed_all = failures.Count == 0 && checks.Count > 0, failures, checks }, serialization));
return failures.Count == 0 && checks.Count > 0 ? 0 : 1;

sealed class EngineErrorSink : AppenderSkeleton
{
    public int Errors { get; private set; }
    public int Exceptions { get; private set; }
    public List<string> Messages { get; } = new();
    protected override void Append(LoggingEvent loggingEvent)
    {
        if (loggingEvent.Level >= Level.Error) Errors++;
        if (loggingEvent.ExceptionObject != null) Exceptions++;
        if ((loggingEvent.Level >= Level.Error || loggingEvent.ExceptionObject != null) && Messages.Count < 50)
            Messages.Add(loggingEvent.RenderedMessage + " " + loggingEvent.ExceptionObject);
    }
}
