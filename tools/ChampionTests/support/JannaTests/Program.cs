using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;

if (args.Length < 2 || args.Length > 4)
{ Console.Error.WriteLine("JannaTests <config.json> <results.json> [port] [case]"); return 2; }
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
var testCase = args.Length > 3 ? args[3] : "q";
var checks = new Dictionary<string, object>();
var failures = new List<string>();
var scriptErrors = new JannaErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repository in log4net.LogManager.GetAllRepositories())
    if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy)
    { hierarchy.Root.AddAppender(scriptErrors); hierarchy.Configured = true; }
var runtime = new[] { typeof(Game).Assembly, typeof(TeamId).Assembly, Assembly.GetExecutingAssembly() }
    .ToDictionary(a => a.GetName().Name!, a => new { path = a.Location, sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(a.Location))) });
void Check(string name, bool passed, object observed)
{
    checks.Add(name, new { passed, observed });
    if (!passed) failures.Add(name);
    Console.WriteLine($"JANNA {testCase}/{name}: {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed, new JsonSerializerOptions { IncludeFields = true })}");
}
bool Near(float actual, float expected, float tolerance = .08f) => Math.Abs(actual - expected) <= tolerance;
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]))!;
    var roster = config["players"]!.AsArray();
    roster[0]!["champion"] = "Janna";
    roster[1]!["champion"] = "Janna";
    var launcher = new GameServerLauncher(args.Length > 2 ? ushort.Parse(args[2]) : (ushort)55230, config.ToJsonString());
    var game = launcher.game;
    game.Start();
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var players = game.PlayerManager.GetPlayers().ToArray();
    var blue = players.Where(p => p.Team == TeamId.TEAM_BLUE).Select(p => p.Champion).ToArray();
    var purple = players.Where(p => p.Team == TeamId.TEAM_PURPLE).Select(p => p.Champion).ToArray();
    if (blue.Length < 2 || purple.Length < 2 || blue[0].Model != "Janna" || blue[1].Model != "Janna")
        throw new InvalidOperationException("Requires two blue Jannas and at least two purple opponents.");
    var owner = blue[0]; var twin = blue[1]; var target = purple[0]; var other = purple[1];
    foreach (var player in players)
    {
        var c = player.Champion;
        c.Stats.Level = 18;
        c.Stats.HealthPoints.BaseValue = 10000;
        c.Stats.CurrentHealth = 10000;
        c.Stats.HealthRegeneration.BaseValue = 0;
        c.Stats.ManaPoints.BaseValue = 10000;
        c.Stats.CurrentMana = 10000;
        c.Stats.ManaRegeneration.BaseValue = 0;
        c.Stats.Armor.BaseValue = 0;
        c.Stats.MagicResist.BaseValue = 0;
        c.SetPosition(new Vector2(5000, 5000));
        c.UpdateMoveOrder(OrderType.Hold, true);
    }
    owner.SetPosition(new Vector2(7000, 7000));
    twin.SetPosition(new Vector2(6750, 7000));
    target.SetPosition(new Vector2(7300, 7000));
    other.SetPosition(new Vector2(7400, 7300));
    owner.Stats.AbilityPower.BaseValue = 100;
    void Step(float milliseconds)
    {
        while (milliseconds > .001f)
        { float dt = Math.Min(25, milliseconds); game.Update(dt); milliseconds -= dt; }
    }
    Spell Learn(Champion actor, short slot, byte rank = 1)
    {
        var spell = actor.Spells[slot]; spell.SetLevel(rank);
        actor.Stats.SetSpellEnabled((byte)slot, true); spell.SetCooldown(0, true); return spell;
    }
    bool Cast(Champion actor, byte slot, AttackableUnit? victim = null, Vector2? location = null)
    {
        var point = location ?? victim?.Position ?? actor.Position;
        return game.RequestHandler.OnMessage(actor.ClientId,
            new CastSpellRequest(slot, false, false, point, point, victim?.NetId ?? 0));
    }
    var q = Learn(owner, 0);
    var w = Learn(owner, 1, (byte)(testCase == "w_rank5" ? 5 : 1));
    var e = Learn(owner, 2, (byte)(testCase == "e_rank5" ? 5 : 1));
    var r = Learn(owner, 3, (byte)(testCase == "r_rank3" ? 3 : 1));
    Step(50);

    switch (testCase)
    {
        case "passive":
        {
            Check("tailwind_nearby_five_percent_nonstacking", Near(twin.Stats.MoveSpeed.PercentBonus, .05f),
                new { bonus = twin.Stats.MoveSpeed.PercentBonus, speed = twin.GetMoveSpeed() });
            var ally = blue.First(c => c != owner && c != twin);
            twin.SetPosition(new Vector2(5000, 5000));
            ally.SetPosition(new Vector2(7950, 7000)); Step(700);
            Check("tailwind_inside_1000", Near(ally.Stats.MoveSpeed.PercentBonus, .05f),
                new { bonus = ally.Stats.MoveSpeed.PercentBonus, distance = Vector2.Distance(owner.Position, ally.Position) });
            ally.SetPosition(new Vector2(8100, 7000)); Step(700);
            Check("tailwind_outside_1000_expires", Near(ally.Stats.MoveSpeed.PercentBonus, 0),
                new { bonus = ally.Stats.MoveSpeed.PercentBonus, distance = Vector2.Distance(owner.Position, ally.Position) });
            // Keep the distant ally outside turret combat; this case measures
            // aura range rather than enemy-base laser behavior.
            ally.SetPosition(new Vector2(10000, 5000)); Step(700);
            Check("tailwind_not_global", Near(ally.Stats.MoveSpeed.PercentBonus, 0), new { bonus = ally.Stats.MoveSpeed.PercentBonus });
            break;
        }
        case "q":
        {
            float hp = target.Stats.CurrentHealth, mana = owner.Stats.CurrentMana;
            Check("q_initial_cast", Cast(owner, 0, location: target.Position), new { q.SpellName });
            Step(25);
            Check("q_cooldown_starts_on_first_cast_one_mana_cost", q.State == SpellState.STATE_COOLDOWN && Near(q.CurrentCooldown, 14) && Near(mana - owner.Stats.CurrentMana, 90),
                new { cost = mana - owner.Stats.CurrentMana, state = q.State.ToString(), q.CurrentCooldown });
            Step(1000);
            owner.Stats.CurrentMana = 0;
            Check("q_recast_at_zero_mana", Cast(owner, 0), new { mana = owner.Stats.CurrentMana });
            Step(425);
            var damage = hp - target.Stats.CurrentHealth;
            Check("q_charged_damage_real_missile_once", damage >= 120 && damage <= 122, new { damage, expected = "120..122 at approximately 1s charge, AP100" });
            Check("q_knockup", target.HasBuff("JannaHowlingGaleKnockup") && !target.CanCast(), new { target.Status, canCast = target.CanCast() });
            Check("q_release_preserves_elapsed_cooldown_and_restores_mana", q.State == SpellState.STATE_COOLDOWN && Near(q.CurrentCooldown, 12.575f) && Near(q.SpellData.ManaCost[1], 90),
                new { q.CurrentCooldown, q.State, cost = q.SpellData.ManaCost[1] });
            Step(1000);
            Check("q_cc_expires_and_no_repeat_damage", target.CanCast() && Near(hp - target.Stats.CurrentHealth, damage), new { target.Status, damage = hp - target.Stats.CurrentHealth });
            break;
        }
        case "q_full":
        {
            var hp = target.Stats.CurrentHealth;
            Check("q_full_initial_cast", Cast(owner, 0, location: target.Position), new { });
            Step(3450);
            Check("q_full_auto_release170_damage", Near(hp - target.Stats.CurrentHealth, 170), new { damage = hp - target.Stats.CurrentHealth });
            Check("q_full_knockup_and_cd", target.HasBuff("JannaHowlingGaleKnockup") && q.State == SpellState.STATE_COOLDOWN,
                new { target.Status, q.CurrentCooldown });
            Step(1400);
            Check("q_full_knockup_expires", target.CanCast(), new { target.Status });
            break;
        }
        case "q_cooldown": case "q_cooldown_cdr":
        {
            // Expected from Riot 4.13: elapsed charging time counts toward the
            // ordinary 14s rank-one cooldown. With 40% CDR that is 8.4s total.
            owner.Stats.CooldownReduction.FlatBonus = testCase == "q_cooldown_cdr" ? .4f : 0;
            float duration = testCase == "q_cooldown_cdr" ? 8.4f : 14;
            Check("q_cd_initial_cast", Cast(owner, 0, location: target.Position), new { }); Step(3025);
            Check("q_full_charge_does_not_restart_cd", q.State == SpellState.STATE_COOLDOWN && Near(q.CurrentCooldown, duration - 3),
                new { q.CurrentCooldown, expected = duration - 3, cdr = owner.Stats.EffectiveCooldownReduction });
            Step((duration - 3 - .1f) * 1000);
            Check("q_still_blocked_before_first_cast_deadline", !Cast(owner, 0, location: target.Position), new { q.State, q.CurrentCooldown });
            Step(150);
            Check("q_ready_from_first_cast_deadline", q.State == SpellState.STATE_READY && Cast(owner, 0, location: target.Position),
                new { q.State, q.CurrentCooldown, expectedTotalSeconds = duration });
            break;
        }
        case "q_geometry": case "q_geometry_full":
        {
            // Independent expected values and their source fields are pinned
            // in sources/historical-evidence.json. Do not read script constants.
            foreach (var player in players) player.Champion.PauseAI(true);
            target.SetPosition(new Vector2(7400, 7130)); other.SetPosition(new Vector2(7400, 7210)); Step(25);
            float hp = target.Stats.CurrentHealth, otherHp = other.Stats.CurrentHealth;
            Check("q_geometry_initial_cast", Cast(owner, 0, location: new Vector2(8000, 7000)), new { }); Step(25);
            bool full = testCase == "q_geometry_full";
            if (full) Step(3000);
            else Check("q_geometry_immediate_recast", Cast(owner, 0), new { });
            var missile = game.ObjectManager.GetObjects().Values.OfType<SpellCircleMissile>().Single(m => m.SpellOrigin == q);
            Check("q_historical_destination", Near(missile.Destination.X, full ? 8760 : 8100) && Near(missile.Destination.Y, 7000),
                new { missile.Destination, expectedRange = full ? 1760 : 1100 });
            var start = missile.Position; Step(250);
            Check("q_historical_speed900", Near(missile.GetSpeed(), 900) && Near(Vector2.Distance(start, missile.Position), 225, 1f),
                new { speed = missile.GetSpeed(), groundProjectedDistanceIn250ms = Vector2.Distance(start, missile.Position), expectedFlatTerrain = 225 });
            Step(400);
            Check("q_linewidth150_collision_translation", hp > target.Stats.CurrentHealth && Near(otherHp, other.Stats.CurrentHealth),
                new { insideOffset130Damage = hp - target.Stats.CurrentHealth, outsideOffset210Damage = otherHp - other.Stats.CurrentHealth,
                    missile.CollisionRadius, targetRadius = target.CollisionRadius });
            break;
        }
        case "q_packet":
        {
            float mana = owner.Stats.CurrentMana, hp = target.Stats.CurrentHealth;
            Check("q_packet_initial_cast", Cast(owner, 0, location: target.Position), new { }); Step(525);
            var request = new SpellChargeUpdateReq(0, false, new Vector3(9000, 0, 9000), true);
            Check("q_charge_release_packet", game.RequestHandler.OnMessage(owner.ClientId, request), new { }); Step(450);
            Check("q_packet_keeps_initial_direction_one_cost", hp - target.Stats.CurrentHealth > 105 && hp - target.Stats.CurrentHealth < 110 && Near(mana - owner.Stats.CurrentMana, 90),
                new { damage = hp - target.Stats.CurrentHealth, cost = mana - owner.Stats.CurrentMana });
            Check("q_duplicate_release_packet_rejected", !game.RequestHandler.OnMessage(owner.ClientId, request), new { });
            break;
        }
        case "multi_q":
        {
            twin.SetPosition(new Vector2(7000, 7700)); other.SetPosition(new Vector2(7300, 7700));
            var tq = Learn(twin, 0, 3); twin.Stats.AbilityPower.BaseValue = 0;
            float hp = target.Stats.CurrentHealth, otherHp = other.Stats.CurrentHealth;
            Check("multi_q_first_charge", Cast(owner, 0, location: target.Position), new { }); Step(25);
            Check("multi_q_second_cost_unchanged", Near(tq.SpellData.ManaCost[3], 120) && tq.SpellData.TargetingType != TargetingType.Self,
                new { twinCost = tq.SpellData.ManaCost[3], twinTargeting = tq.SpellData.TargetingType });
            Check("multi_q_second_charge", Cast(twin, 0, location: other.Position), new { }); Step(525);
            Check("multi_q_first_release", Cast(owner, 0), new { }); Step(425);
            Check("multi_q_first_hit_second_still_charging", hp - target.Stats.CurrentHealth > 108 && hp - target.Stats.CurrentHealth < 111 && Near(other.Stats.CurrentHealth, otherHp) && tq.State == SpellState.STATE_COOLDOWN && Near(tq.SpellData.ManaCost[3], 0),
                new { firstDamage = hp - target.Stats.CurrentHealth, secondDamage = otherHp - other.Stats.CurrentHealth, twinState = tq.State, twinCost = tq.SpellData.ManaCost[3] });
            Step(2600);
            Check("multi_q_second_full_charge185", Near(otherHp - other.Stats.CurrentHealth, 185) && Near(q.SpellData.ManaCost[1], 90) && Near(tq.SpellData.ManaCost[3], 120),
                new { secondDamage = otherHp - other.Stats.CurrentHealth, firstCost = q.SpellData.ManaCost[1], secondCost = tq.SpellData.ManaCost[3] });
            break;
        }
        case "e": case "e_rank5":
        {
            float expectedShield = testCase == "e_rank5" ? 310 : 150;
            float expectedAd = testCase == "e_rank5" ? 60 : 24;
            float expectedCost = testCase == "e_rank5" ? 110 : 70;
            float ad = twin.Stats.AttackDamage.Total, hp = twin.Stats.CurrentHealth, mana = owner.Stats.CurrentMana;
            Check("e_cast_ally", Cast(owner, 2, twin), new { }); Step(25);
            Check("e_shield_ad_cost", Near(twin.GetShieldAmount(), expectedShield) && Near(twin.Stats.AttackDamage.Total - ad, expectedAd) && Near(mana - owner.Stats.CurrentMana, expectedCost),
                new { shield = twin.GetShieldAmount(), ad = twin.Stats.AttackDamage.Total - ad, cost = mana - owner.Stats.CurrentMana, expectedShield, expectedAd, expectedCost });
            twin.TakeDamage(target, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Check("e_partial_absorbs_and_retains_ad", Near(twin.GetShieldAmount(), expectedShield - 100) && Near(twin.Stats.CurrentHealth, hp) && Near(twin.Stats.AttackDamage.Total - ad, expectedAd),
                new { shield = twin.GetShieldAmount(), hp = twin.Stats.CurrentHealth, ad = twin.Stats.AttackDamage.Total - ad });
            twin.TakeDamage(target, expectedShield - 75, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Check("e_break_removes_ad_immediately", Near(twin.GetShieldAmount(), 0) && Near(twin.Stats.CurrentHealth, hp - 25) && Near(twin.Stats.AttackDamage.Total, ad),
                new { shield = twin.GetShieldAmount(), healthDamage = hp - twin.Stats.CurrentHealth, ad = twin.Stats.AttackDamage.Total - ad });
            e.SetCooldown(0, true); Step(25);
            Check("e_refresh_cast", Cast(owner, 2, twin), new { }); Step(25); Step(5050);
            Check("e_time_expiry_clears_shield_and_ad", Near(twin.GetShieldAmount(), 0) && Near(twin.Stats.AttackDamage.Total, ad),
                new { shield = twin.GetShieldAmount(), ad = twin.Stats.AttackDamage.Total - ad });
            break;
        }
        case "w": case "w_rank5":
        {
            float passiveBonus = testCase == "w_rank5" ? .19f : .11f;
            float expectedDamage = testCase == "w_rank5" ? 330 : 110;
            float speedFactor = testCase == "w_rank5" ? .54f : .7f;
            float cost = testCase == "w_rank5" ? 80 : 40;
            var hp = target.Stats.CurrentHealth;
            var mana = owner.Stats.CurrentMana;
            var speed = target.GetMoveSpeed();
            Check("w_passive_plus_tailwind_ghost", Near(owner.Stats.MoveSpeed.PercentBonus, passiveBonus) && owner.Status.HasFlag(StatusFlags.Ghosted),
                new { bonus = owner.Stats.MoveSpeed.PercentBonus, owner.Status });
            Check("w_target_cast", Cast(owner, 1, target), new { }); Step(500);
            Check("w_damage_slow_cost", Near(hp - target.Stats.CurrentHealth, expectedDamage) && Near(target.GetMoveSpeed(), speed * speedFactor) && Near(mana - owner.Stats.CurrentMana, cost),
                new { damage = hp - target.Stats.CurrentHealth, speed = target.GetMoveSpeed(), expectedSpeed = speed * speedFactor, cost = mana - owner.Stats.CurrentMana });
            Check("w_passive_lost_during_cooldown", Near(owner.Stats.MoveSpeed.PercentBonus, .05f) && !owner.Status.HasFlag(StatusFlags.Ghosted),
                new { bonus = owner.Stats.MoveSpeed.PercentBonus, owner.Status, w.CurrentCooldown });
            Step(3100);
            Check("w_slow_expires", Near(target.GetMoveSpeed(), speed), new { speed = target.GetMoveSpeed(), expected = speed });
            Step(9000);
            Check("w_passive_returns", owner.HasBuff("JannaZephyrPassive") && Near(owner.Stats.MoveSpeed.PercentBonus, passiveBonus),
                new { bonus = owner.Stats.MoveSpeed.PercentBonus, w.State });
            break;
        }
        case "r": case "r_rank3":
        {
            float expectedHealth = testCase == "r_rank3" ? 5780 : 5480;
            owner.Stats.CurrentHealth = 5000; twin.Stats.CurrentHealth = 5000;
            var mana = owner.Stats.CurrentMana; var enemyHp = target.Stats.CurrentHealth;
            Check("r_cast", Cast(owner, 3), new { }); Step(25);
            Check("r_channel_three_seconds", r.State == SpellState.STATE_CHANNELING && Near(r.CurrentChannelDuration, 3), new { r.State, r.CurrentChannelDuration });
            Step(3000);
            Check("r_six_heal_ticks", Near(owner.Stats.CurrentHealth, expectedHealth) && Near(twin.Stats.CurrentHealth, expectedHealth),
                new { selfHealing = owner.Stats.CurrentHealth - 5000, allyHealing = twin.Stats.CurrentHealth - 5000 });
            Check("r_knockback_and_cost", Vector2.Distance(target.Position, owner.Position) > 800 && Near(mana - owner.Stats.CurrentMana, 100) && Near(target.Stats.CurrentHealth, enemyHp),
                new { distance = Vector2.Distance(target.Position, owner.Position), cost = mana - owner.Stats.CurrentMana, enemyDamage = enemyHp - target.Stats.CurrentHealth });
            Step(1000);
            Check("r_healing_stops_after_channel", Near(owner.Stats.CurrentHealth, expectedHealth), new { owner.Stats.CurrentHealth });
            break;
        }
        case "r_cancel":
        {
            owner.Stats.CurrentHealth = 5000;
            Check("r_cancel_cast", Cast(owner, 3), new { }); Step(1025);
            float healed = owner.Stats.CurrentHealth;
            owner.StopChanneling(ChannelingStopCondition.Cancel, ChannelingStopSource.Move);
            Step(2500);
            Check("r_cancel_stops_heal", Near(healed, 5160) && Near(owner.Stats.CurrentHealth, healed), new { atCancel = healed, after = owner.Stats.CurrentHealth });
            Check("r_cancel_keeps_cooldown", r.State == SpellState.STATE_COOLDOWN && r.CurrentCooldown > 145 && !Cast(owner, 3), new { r.State, r.CurrentCooldown });
            break;
        }
        case "r_structures":
        {
            var towers = game.ObjectManager.GetObjects().Values.OfType<BaseTurret>().ToArray();
            var friendlyTower = towers.First(t => t.Team == owner.Team);
            var enemyTower = towers.First(t => t.Team != owner.Team);
            owner.SetPosition(friendlyTower.Position);
            friendlyTower.Stats.CurrentHealth = friendlyTower.Stats.HealthPoints.Total - 500;
            friendlyTower.Stats.HealthRegeneration.BaseValue = 0;
            float towerHp = friendlyTower.Stats.CurrentHealth;
            Step(25);
            Check("r_near_friendly_tower_cast", Cast(owner, 3), new { }); Step(3025);
            Check("r_does_not_heal_turret", Near(friendlyTower.Stats.CurrentHealth, towerHp),
                new { before = towerHp, after = friendlyTower.Stats.CurrentHealth });
            r.SetCooldown(0, true);
            owner.SetPosition(enemyTower.Position);
            Vector2 towerPosition = enemyTower.Position;
            Step(25);
            Check("r_near_enemy_tower_cast", Cast(owner, 3), new { }); Step(700);
            Check("r_does_not_displace_turret", Vector2.Distance(enemyTower.Position, towerPosition) < .001f,
                new { before = towerPosition, after = enemyTower.Position, forcedMovement = enemyTower.MovementParameters != null });
            break;
        }
        case "r_cc_cancel":
        {
            owner.Stats.CurrentHealth = 5000;
            Check("r_cc_initial_cast", Cast(owner, 3), new { }); Step(525);
            float healed = owner.Stats.CurrentHealth;
            LeagueSandbox.GameServer.API.ApiFunctionManager.AddBuff("Stun", 1f, 1, target.Spells[0], owner, target);
            Step(2500);
            Check("r_actual_stun_cancels_healing", Near(healed, 5080) && Near(owner.Stats.CurrentHealth, healed) && r.State == SpellState.STATE_COOLDOWN,
                new { atStun = healed, after = owner.Stats.CurrentHealth, r.State, r.CurrentCooldown });
            break;
        }
        case "q_ward":
        {
            var ward = new Minion(game, target, new Vector2(7150, 7000), "SightWard", "support_enemy_ward", team: target.Team, isWard: true);
            game.ObjectManager.AddObject(ward); ward.PauseAI(true); ward.SetVisibleByTeam(owner.Team, true);
            float hp = target.Stats.CurrentHealth, wardHp = ward.Stats.CurrentHealth;
            Step(25);
            Check("q_ward_initial_cast", Cast(owner, 0, location: target.Position), new { }); Step(25);
            Check("q_ward_release", Cast(owner, 0), new { }); Step(500);
            Check("q_ignores_ward_and_hits_champion", Near(ward.Stats.CurrentHealth, wardHp) && Near(hp - target.Stats.CurrentHealth, 95),
                new { wardBefore = wardHp, wardAfter = ward.Stats.CurrentHealth, championDamage = hp - target.Stats.CurrentHealth, ward.IsAirborne });
            break;
        }
        case "negative_e_minion": case "negative_e_ward":
        {
            bool isWard = testCase == "negative_e_ward";
            var minion = new Minion(game, owner, new Vector2(7100, 7000), isWard ? "SightWard" : "SRU_OrderMinionMelee", "support_ally_category", team: owner.Team, isWard: isWard);
            game.ObjectManager.AddObject(minion); minion.PauseAI(true); minion.SetVisibleByTeam(owner.Team, true);
            Step(25);
            float mana = owner.Stats.CurrentMana;
            bool accepted = Cast(owner, 2, minion); Step(25);
            Check("e_rejects_category_before_resources", !accepted && Near(owner.Stats.CurrentMana, mana) && Near(minion.GetShieldAmount(), 0),
                new { accepted, manaSpent = mana - owner.Stats.CurrentMana, shield = minion.GetShieldAmount(), isWard });
            break;
        }
        case "multi":
        {
            var twinE = Learn(twin, 2); twin.Stats.AbilityPower.BaseValue = 0;
            float ad = target.Stats.AttackDamage.Total;
            Check("multi_first_self_shield", Cast(owner, 2, owner), new { }); Step(25);
            Check("multi_second_self_shield", Cast(twin, 2, twin), new { }); Step(25);
            Check("multi_shield_amounts_independent", Near(owner.GetShieldAmount(), 150) && Near(twin.GetShieldAmount(), 80), new { first = owner.GetShieldAmount(), second = twin.GetShieldAmount() });
            owner.TakeDamage(target, 200, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Check("multi_consumption_does_not_clear_other", Near(owner.GetShieldAmount(), 0) && Near(twin.GetShieldAmount(), 80) && Near(target.Stats.AttackDamage.Total, ad),
                new { first = owner.GetShieldAmount(), second = twin.GetShieldAmount() });
            break;
        }
        case "death":
        {
            Check("death_self_shield", Cast(owner, 2, owner), new { }); Step(25);
            Check("death_channel", Cast(owner, 3), new { }); Step(525);
            owner.TakeDamage(target, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            float hp = twin.Stats.CurrentHealth; Step(700);
            Check("death_removes_shield_no_heal", owner.IsDead && Near(owner.GetShieldAmount(), 0) && Near(twin.Stats.CurrentHealth, hp), new { owner.IsDead, shield = owner.GetShieldAmount(), allyHealingAfterDeath = twin.Stats.CurrentHealth - hp });
            break;
        }
        case "negative_ally_w": case "negative_enemy_e": case "negative_range": case "negative_mana": case "negative_unlearned": case "negative_dead":
        {
            float mana = owner.Stats.CurrentMana, hp = target.Stats.CurrentHealth; bool accepted;
            if (testCase == "negative_mana") { owner.Stats.CurrentMana = mana = 0; accepted = Cast(owner, 1, target); }
            else if (testCase == "negative_unlearned") { w.SetLevel(0); accepted = Cast(owner, 1, target); }
            else if (testCase == "negative_dead") { owner.TakeDamage(target, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Step(25); mana = owner.Stats.CurrentMana; accepted = Cast(owner, 1, target); }
            else if (testCase == "negative_range") { target.SetPosition(new Vector2(9000, 7000)); accepted = Cast(owner, 1, target); }
            else if (testCase == "negative_enemy_e") accepted = Cast(owner, 2, target);
            else accepted = Cast(owner, 1, twin);
            Step(100);
            Check(testCase, !accepted && Near(owner.Stats.CurrentMana, mana) && Near(target.Stats.CurrentHealth, hp),
                new { accepted, manaSpent = mana - owner.Stats.CurrentMana, targetDamage = hp - target.Stats.CurrentHealth });
            break;
        }
        default: throw new ArgumentException("Unknown case: " + testCase);
    }
    game.Stop();
}
catch (Exception ex) { failures.Add("exception"); checks["exception"] = ex.ToString(); Console.Error.WriteLine(ex); }
Check("no_script_runtime_errors", scriptErrors.Messages.Count == 0, scriptErrors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { champion = "Janna", testCase, runtime, passed_all = failures.Count == 0 && checks.Count > 0, failures, checks }, new JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
return failures.Count == 0 && checks.Count > 0 ? 0 : 1;

sealed class JannaErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log)
    { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
