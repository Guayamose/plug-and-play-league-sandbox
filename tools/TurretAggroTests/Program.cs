using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;

if (args.Length != 4) { Console.Error.WriteLine("TurretAggroTests <config> <result> <case> <port>"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
void Check(string name, bool pass, object? observed = null) { checks.Add(name, new { passed = pass, observed }); if (!pass) failures.Add(name); Console.WriteLine($"AGGRO {name}: {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
var runtimeErrors = new RuntimeErrors();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories()) if (repo is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(runtimeErrors); hierarchy.Configured = true; }
Game? game = null;
try
{
    game = new GameServerLauncher(ushort.Parse(args[3]), File.ReadAllText(args[0]), 420).game;
    var manager = game.ObjectManager;
    var champions = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var blue = champions.Where(c => c.Team == TeamId.TEAM_BLUE).ToArray();
    var purple = champions.Where(c => c.Team == TeamId.TEAM_PURPLE).ToArray();
    var defender = blue[0]; var attacker = purple[0]; var other = purple[1];
    var origin = new Vector2(7000, 7000);
    foreach (var c in champions) { c.PauseAI(true); c.UpdateMoveOrder(OrderType.Stop, false); c.StopMovement(); c.SetPosition(new Vector2(1000, 1000), false); c.Stats.HealthPoints.BaseValue = 10000; c.Stats.CurrentHealth = 10000; c.Stats.HealthRegeneration.BaseValue = 0; c.Stats.Armor.BaseValue = 0; c.Stats.MagicResist.BaseValue = 0; c.Stats.AttackDamage.BaseValue = 60; c.SetVisibleByTeam(TeamId.TEAM_BLUE); c.SetVisibleByTeam(TeamId.TEAM_PURPLE); }
    void Place(AttackableUnit unit, float x, float y = 0) { unit.SetPosition(origin + new Vector2(x, y), false); unit.SetVisibleByTeam(TeamId.TEAM_BLUE); unit.SetVisibleByTeam(TeamId.TEAM_PURPLE); }
    var turret = new BaseTurret(game, "aggro_probe_turret", "SRUAP_Turret_Order1", origin, aiScript: "TurretAI");
    manager.AddObject(turret); turret.PauseAI(true); turret.Stats.Range.BaseValue = 775; turret.Stats.AcquisitionRange.BaseValue = 800;
    void Scan() { game.Map.CollisionHandler.Update(); turret.AIScript.OnUpdate(25); }
    LaneMinion Minion(MinionSpawnType type, TeamId team, float x, float y = 0, bool laneAI = false)
    {
        var model = (team == TeamId.TEAM_BLUE ? "SRU_OrderMinion" : "SRU_ChaosMinion") + (type == MinionSpawnType.MINION_TYPE_CASTER ? "Ranged" : type == MinionSpawnType.MINION_TYPE_CANNON ? "Siege" : "Melee");
        var m = new LaneMinion(game, type, origin + new Vector2(x, y), "probe", new List<Vector2> { origin + new Vector2(3000, 0) }, model, team: team, AIScript: laneAI ? "LaneMinionAI" : "");
        manager.AddObject(m); m.PauseAI(true); m.Stats.AcquisitionRange.BaseValue = 800; m.Stats.HealthPoints.BaseValue = 10000; m.Stats.CurrentHealth = 10000; m.Stats.AttackDamage.BaseValue = 12; m.SetVisibleByTeam(TeamId.TEAM_BLUE); m.SetVisibleByTeam(TeamId.TEAM_PURPLE); return m;
    }
    void Reset(AttackableUnit tank) { turret.SetTargetUnit(tank); defender.ClearShields(); attacker.SetStatus(StatusFlags.Targetable, true); }
    switch (args[2])
    {
        case "laser_audio":
        {
            game.Start(); manager.RemoveObject(turret);
            var laser = new BaseTurret(game, "laser_audio_probe", "SRUAP_Turret_Order3", origin, aiScript: "TurretAI");
            manager.AddObject(laser); laser.PauseAI(true); laser.Stats.AttackSpeedFlat = 4; laser.Stats.AttackDamage.BaseValue = 50;
            Place(attacker, 300);
            void Step(int milliseconds) { for (var t = 0; t < milliseconds; t += 25) game.Update(25); }
            const string buffName = "SRU_Turret_Laser_Audio";
            var first = LeagueSandbox.GameServer.API.ApiFunctionManager.AddBuff(buffName, .5f, 1, laser.AutoAttackSpell, laser, laser);
            Check("laser_audio_first_application_exists", first != null && laser.HasBuff(buffName));
            Check("laser_audio_uses_single_effect_renewal", first?.BuffAddType == BuffAddType.RENEW_EXISTING && first.StackCount == 1);
            var sameInstance = true; var singleton = true;
            for (var repeat = 0; repeat < 5; repeat++)
            {
                Step(200);
                LeagueSandbox.GameServer.API.ApiFunctionManager.AddBuff(buffName, .5f, 1, laser.AutoAttackSpell, laser, laser);
                sameInstance &= ReferenceEquals(laser.GetBuffWithName(buffName), first);
                singleton &= laser.GetBuffsWithName(buffName).Count == 1 && laser.GetBuffWithName(buffName).StackCount == 1;
            }
            Check("laser_audio_repeated_application_retains_one_instance", sameInstance && singleton);
            Step(300); Check("laser_audio_lives_past_original_expiry", laser.HasBuff(buffName));
            Step(250); Check("laser_audio_expires_after_final_renewal", !laser.HasBuff(buffName));
            laser.PauseAI(false); laser.AIScript.OnUpdate(25); var hp = attacker.Stats.CurrentHealth; var audioSamples = 0; var maxBuffs = 0;
            for (var t = 0; t < 3000; t += 25)
            {
                game.Update(25);
                var count = laser.GetBuffsWithName(buffName).Count;
                if (count > 0) audioSamples++;
                maxBuffs = Math.Max(maxBuffs, count);
            }
            Check("real_laser_attack_deals_damage", attacker.Stats.CurrentHealth < hp, new { before = hp, after = attacker.Stats.CurrentHealth });
            Check("real_laser_attack_applies_audio_repeatedly", audioSamples >= 10, audioSamples);
            Check("real_laser_attack_keeps_audio_singleton", maxBuffs == 1, maxBuffs);
            Place(attacker, 1300); Step(1000);
            Check("real_laser_audio_expires_after_target_leaves", !laser.HasBuff(buffName));
            Check("real_laser_target_released", laser.TargetUnit == null);
            break;
        }
        case "priority":
        {
            Place(attacker, 100); var caster = Minion(MinionSpawnType.MINION_TYPE_CASTER, TeamId.TEAM_PURPLE, 150);
            var melee = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_PURPLE, 300);
            var siege = Minion(MinionSpawnType.MINION_TYPE_CANNON, TeamId.TEAM_PURPLE, 500);
            Scan(); Check("siege_before_melee_caster_champion", turret.TargetUnit == siege, turret.TargetUnit?.Model);
            siege.SetIsTargetableToTeam(TeamId.TEAM_BLUE, false); Scan(); Check("melee_before_caster", turret.TargetUnit == melee, turret.TargetUnit?.Model);
            melee.SetStatus(StatusFlags.Targetable, false); Scan(); Check("caster_before_champion", turret.TargetUnit == caster);
            Place(caster, 900); Scan(); Check("out_of_range_resets_to_champion", turret.TargetUnit == attacker);
            break;
        }
        case "champion_order":
        {
            Place(attacker, 600); Place(other, 200); Scan(); Check("closest_champion_not_first_player", turret.TargetUnit == other, new { first = attacker.NetId, closest = other.NetId, selected = turret.TargetUnit?.NetId });
            turret.SetTargetUnit(null); Place(attacker, 200); Place(other, 600); Scan(); Check("opposite_positions_reverse_selection", turret.TargetUnit == attacker);
            Place(other, 100); Scan(); Check("valid_target_sticky_when_closer_champion_arrives", turret.TargetUnit == attacker);
            Place(attacker, 900); Scan(); Check("range_exit_reacquires_same_update", turret.TargetUnit == other);
            other.SetVisibleByTeam(TeamId.TEAM_BLUE, false); Scan(); Check("hidden_target_released", turret.TargetUnit == null);
            Place(attacker, 100); attacker.SetIsTargetableToTeam(TeamId.TEAM_BLUE, false); Scan(); Check("team_untargetable_excluded", turret.TargetUnit == null);
            break;
        }
        case "harass":
        {
            var tank = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_PURPLE, 400);
            Place(defender, 200); Place(attacker, 300); Place(other, 500); Reset(tank);
            attacker.SetTargetUnit(defender); Scan(); Check("attack_order_without_damage_does_not_draw_turret", turret.TargetUnit == tank);
            defender.TakeDamage(attacker, 0, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_ATTACK, false); Scan(); Check("zero_damage_does_not_draw_turret", turret.TargetUnit == tank);
            var hp = defender.Stats.CurrentHealth; attacker.AutoAttackHit(defender, false); Check("actual_attack_dealt_damage", defender.Stats.CurrentHealth < hp);
            Check("attack_damage_draws_turret_immediately", turret.TargetUnit == attacker);
            other.AutoAttackHit(defender, false); Check("second_aggressor_does_not_steal_valid_champion_target", turret.TargetUnit == attacker);
            Place(attacker, 1000); Scan(); Check("diver_exit_resets_to_minion", turret.TargetUnit == tank);
            Place(attacker, 300); Scan(); Check("return_without_new_damage_keeps_minion", turret.TargetUnit == tank);
            defender.AddShield(100, 5); hp = defender.Stats.CurrentHealth; attacker.AutoAttackHit(defender, false); Check("shielded_damage_still_draws_turret", turret.TargetUnit == attacker && defender.Stats.CurrentHealth == hp);
            Reset(tank); attacker.SetStatus(StatusFlags.Targetable, false); attacker.AutoAttackHit(defender, false); Check("untargetable_harasser_not_selected", turret.TargetUnit == tank);
            break;
        }
        case "dive":
        {
            game.Start(); var tank = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_PURPLE, 400);
            Place(defender, 100, 200); Place(attacker, 300); turret.PauseAI(false); Scan();
            for (var t = 0; t < 1800; t += 25) game.Update(25);
            Check("turret_fires_real_shots_at_minion", tank.Stats.CurrentHealth < 10000);
            var attackerHp = attacker.Stats.CurrentHealth; attacker.AutoAttackHit(defender, false);
            Check("damage_acquires_diver", turret.TargetUnit == attacker);
            for (var t = 0; t < 2400; t += 25) game.Update(25);
            Check("real_diver_takes_turret_damage", attacker.Stats.CurrentHealth < attackerHp,
                new { before = attackerHp, after = attacker.Stats.CurrentHealth });
            Place(attacker, 1200); for (var t = 0; t < 100; t += 25) game.Update(25);
            Check("real_tick_releases_departed_diver", turret.TargetUnit == tank);
            for (var t = 0; t < 2500; t += 25) game.Update(25);
            var afterMissiles = attacker.Stats.CurrentHealth;
            for (var t = 0; t < 2000; t += 25) game.Update(25);
            Check("no_new_shots_after_exit", attacker.Stats.CurrentHealth == afterMissiles);
            break;
        }
        case "sources":
        {
            var tank = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_PURPLE, 400); Place(defender, 100, 200); Place(attacker, 300);
            foreach (var source in new[] { DamageSource.DAMAGE_SOURCE_SPELL, DamageSource.DAMAGE_SOURCE_SPELLAOE, DamageSource.DAMAGE_SOURCE_SPELLPERSIST, DamageSource.DAMAGE_SOURCE_PERIODIC, DamageSource.DAMAGE_SOURCE_PROC })
            { Reset(tank); defender.TakeDamage(attacker, 10, DamageType.DAMAGE_TYPE_MAGICAL, source, false); Check("turret_responds_" + source, turret.TargetUnit == attacker); }
            var pet = new Pet(game, attacker, attacker.Spells[3], origin + new Vector2(250, 0), "aggro_pet", "AnnieTibbers", "InfernalGuardian", 30, cloneInventory: false, isClone: false, AIScript: ""); pet.PauseAI(true); pet.SetVisibleByTeam(TeamId.TEAM_BLUE);
            Reset(tank); defender.TakeDamage(pet, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PET, false); Check("pet_damage_attributed_to_owner", turret.TargetUnit == attacker);
            Reset(tank); Place(attacker, 1000); defender.TakeDamage(pet, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_PET, false); Check("pet_owner_outside_turret_range_not_selected", turret.TargetUnit == tank);
            Reset(tank); Place(attacker, 300); tank.TakeDamage(attacker, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false); Check("damage_to_minion_does_not_trigger_champion_protection", turret.TargetUnit == tank);
            Reset(tank); defender.SetStatus(StatusFlags.Invulnerable, true); defender.TakeDamage(attacker, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Check("invulnerable_victim_does_not_draw_turret", turret.TargetUnit == tank); defender.SetStatus(StatusFlags.Invulnerable, false);
            var alliedMinion = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_BLUE, 100);
            Reset(tank); alliedMinion.TakeDamage(attacker, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false); Check("damaging_allied_minion_not_champion_protection", turret.TargetUnit == tank);
            Reset(tank); Place(defender, 1000); defender.TakeDamage(attacker, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false); Check("victim_outside_help_radius_no_aggro", turret.TargetUnit == tank); Place(defender, 100, 200);
            Reset(tank); defender.TakeDamage(null!, 10, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_PERIODIC, false); Check("environment_damage_no_aggro_or_null_crash", turret.TargetUnit == tank);
            break;
        }
        case "lane":
        {
            var guard = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_BLUE, 0, laneAI: true);
            var enemy = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_PURPLE, 250); Place(defender, 100, 200); Place(attacker, 400);
            guard.AIScript.OnUpdate(25); Check("lane_acquires_enemy_minion", guard.TargetUnit == enemy);
            attacker.SetTargetUnit(defender); guard.AIScript.OnUpdate(25); Check("lane_attack_order_without_hit_no_aggro", guard.TargetUnit == enemy);
            foreach (var source in new[] { DamageSource.DAMAGE_SOURCE_SPELL, DamageSource.DAMAGE_SOURCE_SPELLAOE, DamageSource.DAMAGE_SOURCE_PERIODIC })
            { defender.TakeDamage(attacker, 10, DamageType.DAMAGE_TYPE_MAGICAL, source, false); guard.AIScript.OnUpdate(25); Check("lane_420_ignores_" + source, guard.TargetUnit == enemy); }
            attacker.AutoAttackHit(defender, false); guard.AIScript.OnUpdate(25); Check("lane_attack_harass_draws_guard", guard.TargetUnit == attacker);
            Place(other, 200); other.AutoAttackHit(defender, false); guard.AIScript.OnUpdate(25); Check("lane_equal_priority_keeps_first_aggressor", guard.TargetUnit == attacker);
            Place(attacker, 900); Place(other, 1000); guard.AIScript.OnUpdate(250); Check("lane_harasser_range_exit_resets", guard.TargetUnit == enemy);
            var enemyHp = enemy.Stats.CurrentHealth; guard.AutoAttackHit(enemy, false); Check("actual_lane_attack_deals_damage", enemy.Stats.CurrentHealth < enemyHp);
            enemy.SetIsTargetableToTeam(TeamId.TEAM_BLUE, false); guard.AIScript.OnUpdate(250); Check("lane_team_untargetable_released", guard.TargetUnit != enemy);
            break;
        }
        case "lane_mirror":
        {
            var left = new List<LaneMinion>(); var right = new List<LaneMinion>();
            // Opposite creation order deliberately gives equal teams opposite
            // NetID/insertion order. No 5.23 first-wave distribution is expected.
            for (var i = 0; i < 3; i++) left.Add(Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_BLUE, -150, (i - 1) * 120, true));
            for (var i = 2; i >= 0; i--) right.Add(Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_PURPLE, 150, (i - 1) * 120, true));
            right = right.OrderBy(m => m.Position.Y).ToList();
            foreach (var m in left.Concat(right)) m.AIScript.OnUpdate(25);
            for (var i = 0; i < 3; i++)
                Check("mirrored_initial_target_" + i, left[i].TargetUnit == right[i] && right[i].TargetUnit == left[i]);
            for (var tick = 0; tick < 8; tick++)
            {
                foreach (var m in left.Concat(right)) if (m.TargetUnit != null) m.AutoAttackHit(m.TargetUnit, false);
                foreach (var m in right.Concat(left)) m.AIScript.OnUpdate(250);
            }
            for (var i = 0; i < 3; i++)
                Check("mirrored_real_combat_health_" + i, left[i].Stats.CurrentHealth == right[i].Stats.CurrentHealth && left[i].Stats.CurrentHealth < 10000,
                    new { blue = left[i].Stats.CurrentHealth, purple = right[i].Stats.CurrentHealth });
            break;
        }
        case "spell":
        {
            game.Start(); var tank = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_PURPLE, 500); var guard = Minion(MinionSpawnType.MINION_TYPE_MELEE, TeamId.TEAM_BLUE, 50, laneAI: true); guard.SetTargetUnit(tank);
            Place(attacker, 300); Place(defender, 100, 200); Reset(tank); attacker.PauseAI(false); attacker.Stats.Level = 18; attacker.Stats.ManaPoints.BaseValue = 10000; attacker.Stats.CurrentMana = 10000;
            var harmless = attacker.Spells[2]; harmless.LevelUp(); attacker.Stats.SetSpellEnabled(2, true);
            Check("real_harmless_e_cast_accepted", game.RequestHandler.OnMessage(attacker.ClientId, new CastSpellRequest(2, false, false, attacker.Position, attacker.Position, 0)));
            for (var t = 0; t < 300; t += 25) game.Update(25);
            Check("real_harmless_cast_does_not_draw_turret", turret.TargetUnit == tank);
            attacker.SetSpellToCast(null, Vector2.Zero); attacker.SetCastSpell(null); attacker.SetTargetUnit(null); attacker.UpdateMoveOrder(OrderType.Stop, false);
            var q = attacker.Spells[0]; q.LevelUp(); attacker.Stats.SetSpellEnabled(0, true); var hp = defender.Stats.CurrentHealth;
            Check("real_q_cast_accepted", game.RequestHandler.OnMessage(attacker.ClientId, new CastSpellRequest(0, false, false, defender.Position, defender.Position, defender.NetId)));
            for (var t = 0; t < 1000; t += 25) { game.Update(25); guard.AIScript.OnUpdate(25); }
            Check("real_q_missile_dealt_damage", defender.Stats.CurrentHealth < hp);
            Check("real_q_hit_draws_turret", turret.TargetUnit == attacker);
            Check("real_q_does_not_draw_420_lane_guard", guard.TargetUnit == tank);
            break;
        }
        default: throw new ArgumentException("Unknown case.");
    }
    Check("no_runtime_script_errors", runtimeErrors.Messages.Count == 0, runtimeErrors.Messages);
    Check("complete_script_compilation", game.ScriptCompilationReports.All(r => r.IsComplete), game.ScriptCompilationReports.Where(r => !r.IsComplete).Select(r => new { r.Source, r.ErrorCount }));
    Check("real_ai_scripts_loaded", turret.AIScript.GetType().FullName == "AIScripts.TurretAI", turret.AIScript.GetType().FullName);
}
catch (Exception e) { Check("harness_exception", false, e.ToString()); }
finally { game?.Stop(); }
var engine = typeof(Game).Assembly.Location;
File.WriteAllText(args[1], JsonSerializer.Serialize(new { case_name = args[2], checks, failures, passed_all = failures.Count == 0, engine_sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(engine))) }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class RuntimeErrors : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent item)
    {
        if (item.Level >= log4net.Core.Level.Error) Messages.Add(item.RenderedMessage + " " + item.GetExceptionString());
    }
}

