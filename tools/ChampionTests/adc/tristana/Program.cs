
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 3 || args.Length > 4) { Console.Error.WriteLine("TristanaProbe <config> <results> <port> [q|w|e|r|passive|negative|reset|ranks|overlap]"); return 2; }
var errors = new TristanaErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repository in log4net.LogManager.GetAllRepositories())
    if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
void Check(string key, bool pass, object observed)
{
    checks[key] = new { passed = pass, observed }; if (!pass) failures.Add(key);
    Console.WriteLine($"TRISTANA {key} {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
try
{
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0]));
    var game = launcher.game;
    if (game.Map == null) throw new Exception("Server initialization failed.");
    var players = game.PlayerManager.GetPlayers().Select(x => x.Champion).ToArray();
    var blue = players.Where(x => x.Team == TeamId.TEAM_BLUE).ToArray();
    var purple = players.Where(x => x.Team == TeamId.TEAM_PURPLE).ToArray();
    if (blue.Length < 2 || purple.Length < 2 || blue.Any(x => x.Model != "Tristana")) throw new Exception("Expected two blue Tristanas and two purple champions.");
    var owner = blue[0]; var other = blue[1]; var target = purple[0]; var neighbor = purple[1];
    game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var origin = new Vector2(7000, 7000);
    owner.TeleportTo(origin); other.TeleportTo(origin + new Vector2(-500, 0));
    target.TeleportTo(origin + new Vector2(300, 0)); neighbor.TeleportTo(origin + new Vector2(400, 0));
    foreach (var champ in players)
    {
        champ.PauseAI(true); champ.UpdateMoveOrder(OrderType.Hold, true);
        champ.StopMovement(); champ.Stats.HealthRegeneration.BaseValue = 0; champ.Stats.ManaRegeneration.BaseValue = 0;
        champ.Stats.MagicResist.BaseValue = 0; champ.Stats.Armor.BaseValue = 0;
        champ.Stats.HealthPoints.BaseValue = 10000; champ.Stats.CurrentHealth = 10000;
        champ.Stats.ManaPoints.BaseValue = 10000; champ.Stats.CurrentMana = 10000;
    }
    void Advance(float ms) { for (float elapsed = 0; elapsed < ms; elapsed += 25) game.Update(Math.Min(25, ms - elapsed)); }
    bool CastFor(Champion caster, Spell spell, AttackableUnit? unit = null, Vector2? point = null)
    {
        var pos = point ?? unit?.Position ?? caster.Position;
        return caster.CanCast(spell) && spell.Cast(pos, pos, unit);
    }
    bool Cast(Spell spell, AttackableUnit? unit = null, Vector2? point = null) => CastFor(owner, spell, unit, point);
    void Learn(int slot, int rank = 1) { owner.Spells[(short)slot].SetLevel((byte)rank); owner.Spells[(short)slot].SetCooldown(0, true); }
    float Damage(AttackableUnit unit) => 10000 - unit.Stats.CurrentHealth;
    Check("real_script_loaded", Enumerable.Range(0, 4).All(i => !owner.Spells[(short)i].HasEmptyScript), Enumerable.Range(0, 4).Select(i => owner.Spells[(short)i].Script.GetType().FullName).ToArray());
    Check("real_char_script_loaded", owner.CharScript.GetType().FullName == "CharScripts.CharScriptTristana", owner.CharScript.GetType().FullName!);
    var which = args.Length == 4 ? args[3] : "q";
    if (which == "q")
    {
        Learn(0); var speed = owner.Stats.GetTotalAttackSpeed(); var otherSpeed = other.Stats.GetTotalAttackSpeed(); var mana = owner.Stats.CurrentMana;
        Check("q_cast", Cast(owner.Spells[0]), owner.Spells[0].SpellName); Advance(100);
        Check("q_rank1_speed", Math.Abs(owner.Stats.GetTotalAttackSpeed() / speed - 1.3f) < .001f, new { before = speed, after = owner.Stats.GetTotalAttackSpeed() });
        Check("q_free_and_cd", mana == owner.Stats.CurrentMana && owner.Spells[0].CurrentCooldown > 19, new { mana, afterMana = owner.Stats.CurrentMana, owner.Spells[0].CurrentCooldown });
        Check("q_other_instance_unchanged", other.Stats.GetTotalAttackSpeed() == otherSpeed, other.Stats.GetTotalAttackSpeed());
        Advance(4800); Check("q_lasts_nearly_5s", owner.HasBuff("RapidFire"), owner.HasBuff("RapidFire"));
        Advance(200); Check("q_expires_5s", !owner.HasBuff("RapidFire") && Math.Abs(owner.Stats.GetTotalAttackSpeed() - speed) < .001f, owner.Stats.GetTotalAttackSpeed());
        Check("q_cd_blocks", !Cast(owner.Spells[0]), owner.Spells[0].CurrentCooldown);
    }
    else if (which == "e")
    {
        Learn(2); var mana = owner.Stats.CurrentMana; Check("e_cast", Cast(owner.Spells[2], target), owner.Spells[2].SpellName); Advance(700);
        Check("e_missile_applies_dot", target.HasBuff("ExplosiveShotDebuff"), target.HasBuff("ExplosiveShotDebuff"));
        Check("e_cost", Math.Abs(mana - owner.Stats.CurrentMana - 50) < .001f, mana - owner.Stats.CurrentMana);
        target.Stats.CurrentHealth -= 100; var hp = target.Stats.CurrentHealth; target.TakeHeal(target, 100);
        Check("e_wounds", Math.Abs(target.Stats.CurrentHealth - hp - 50) < .001f, target.Stats.CurrentHealth - hp);
        var healed = target.Stats.CurrentHealth; target.Stats.HealthRegeneration.BaseValue = 20; target.Stats.Update(1000);
        Check("e_wounds_regeneration", Math.Abs(target.Stats.CurrentHealth - healed - 10) < .001f, target.Stats.CurrentHealth - healed);
        target.Stats.HealthRegeneration.BaseValue = 0; target.Stats.CurrentHealth = healed;
        target.Stats.CurrentHealth += 50; Advance(5000);
        Check("e_total_damage", Math.Abs(Damage(target) - 80) < .01f, Damage(target));
        Check("e_expired", !target.HasBuff("ExplosiveShotDebuff"), target.HasBuff("ExplosiveShotDebuff"));
        hp = target.Stats.CurrentHealth; target.TakeHeal(target, 50);
        Check("e_heal_restored", Math.Abs(target.Stats.CurrentHealth - hp - 50) < .01f, target.Stats.CurrentHealth - hp);
    }
    else if (which == "w")
    {
        Learn(1); target.TeleportTo(origin + new Vector2(800, 0)); neighbor.TeleportTo(origin + new Vector2(200, 0));
        var mana = owner.Stats.CurrentMana; Check("w_cast", Cast(owner.Spells[1], point: origin + new Vector2(800, 0)), owner.Spells[1].SpellName);
        Advance(200); Check("w_no_departure_damage", Damage(target) == 0 && Damage(neighbor) == 0, new { landingHP = target.Stats.CurrentHealth, departureHP = neighbor.Stats.CurrentHealth });
        Advance(900); Check("w_landing_damage", Math.Abs(Damage(target) - 70) < .01f, Damage(target));
        Check("w_slow", target.HasBuff("RocketJumpSlow") && Math.Abs(target.Stats.GetTrueMoveSpeed() - target.Stats.MoveSpeed.BaseValue * .4f) < .01f, target.Stats.GetTrueMoveSpeed());
        Check("w_cost_cd", Math.Abs(mana - owner.Stats.CurrentMana - 60) < .01f && owner.Spells[1].CurrentCooldown > 20, new { cost = mana - owner.Stats.CurrentMana, owner.Spells[1].CurrentCooldown });
        Advance(1100); Check("w_slow_expires", !target.HasBuff("RocketJumpSlow"), target.Stats.MoveSpeed.Total);
    }
    else if (which == "r")
    {
        Learn(3); var before = target.Position; var second = neighbor.Position; var mana = owner.Stats.CurrentMana;
        Check("r_cast", Cast(owner.Spells[3], target), owner.Spells[3].SpellName); Advance(1500);
        Check("r_primary_damage", Math.Abs(Damage(target) - 300) < .01f, Damage(target)); Check("r_secondary_no_damage", Damage(neighbor) == 0, Damage(neighbor));
        Check("r_displaces_both", Vector2.Distance(before, target.Position) > 550 && Vector2.Distance(second, neighbor.Position) > 550, new { primary = Vector2.Distance(before, target.Position), secondary = Vector2.Distance(second, neighbor.Position) });
        Check("r_cc_expires", !target.Status.HasFlag(StatusFlags.Stunned) && !neighbor.Status.HasFlag(StatusFlags.Stunned), target.Status.ToString());
        Check("r_cost_cd", Math.Abs(mana - owner.Stats.CurrentMana - 100) < .01f && owner.Spells[3].CurrentCooldown > 98, new { cost = mana - owner.Stats.CurrentMana, owner.Spells[3].CurrentCooldown });
    }
    else if (which == "passive")
    {
        Check("range_level1", owner.Stats.Range.Total == 550, owner.Stats.Range.Total); owner.LevelUp(true); Check("range_level2", owner.Stats.Range.Total == 559, owner.Stats.Range.Total);
        for (int i = 2; i < 18; i++) owner.LevelUp(true);
        Check("range_level18", owner.Stats.Range.Total == 703 && other.Stats.Range.Total == 550, new { owner = owner.Stats.Range.Total, other = other.Stats.Range.Total });
        Check("targeted_ranges_scale", owner.Spells[2].GetCurrentCastRange() == 703 && owner.Spells[3].GetCurrentCastRange() == 703, new { e = owner.Spells[2].GetCurrentCastRange(), r = owner.Spells[3].GetCurrentCastRange() });
        Learn(2); Advance(100); target.Stats.CurrentHealth = 1; owner.SetTargetUnit(target, true); var attack = owner.AutoAttackSpell;
        Check("attack_target_visible", target.IsVisibleByTeam(owner.Team), target.IsVisibleByTeam(owner.Team));
        Check("basic_attack_cast", attack.Cast(target.Position, target.Position, target), attack.SpellName); Advance(1600);
        Check("e_passive_explodes", target.IsDead && Math.Abs(Damage(neighbor) - 50) < .01f, new { target.IsDead, aoe = Damage(neighbor) });
    }
    else if (which == "negative")
    {
        var e = owner.Spells[2]; Check("unlearned_rejected", !Cast(e, target), e.CastInfo.SpellLevel);
        Learn(2); Check("ally_rejected", !Cast(e, other), other.Team.ToString()); Check("null_target_rejected", !Cast(e), e.State.ToString());
        target.TeleportTo(origin + new Vector2(2000, 0)); Check("out_of_range_rejected", !Cast(e, target), Vector2.Distance(owner.Position, target.Position));
        owner.Stats.CurrentMana = 0; target.TeleportTo(origin + new Vector2(300, 0)); Check("no_mana_rejected", !Cast(e, target), owner.Stats.CurrentMana); owner.Stats.CurrentMana = 10000;
        Learn(1); var cc = ApiFunctionManager.AddBuff("Stun", 1, 1, owner.Spells[1], owner, target);
        Advance(25);
        Check("stun_rejected", !Cast(owner.Spells[1], point: origin + new Vector2(500, 0)), owner.Status.ToString()); cc.DeactivateBuff();
    }
    else if (which == "reset")
    {
        Learn(1); Learn(2); owner.Spells[1].SetCooldown(20, true); other.Spells[1].SetLevel(1); other.Spells[1].SetCooldown(20, true);
        target.Stats.CurrentHealth = 1; Check("dot_kill_cast", Cast(owner.Spells[2], target), target.Stats.CurrentHealth); Advance(2200);
        Check("champion_kill_resets_w", target.IsDead && owner.Spells[1].CurrentCooldown == 0, owner.Spells[1].CurrentCooldown);
        Check("dot_kill_does_not_explode", Damage(neighbor) == 0, Damage(neighbor));
        Check("other_instance_not_reset", other.Spells[1].CurrentCooldown > 17, other.Spells[1].CurrentCooldown);
        owner.Spells[1].SetCooldown(20, true); owner.Spells[2].SetCooldown(0, true);
        Check("assist_damage_cast", Cast(owner.Spells[2], neighbor), neighbor.Stats.CurrentHealth); Advance(1600);
        neighbor.TakeDamage(other, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(100);
        Check("assist_resets_w", neighbor.IsDead && owner.Spells[1].CurrentCooldown == 0 && owner.ChampStats.Assists > 0, new { cd = owner.Spells[1].CurrentCooldown, owner.ChampStats.Assists });
    }
    else if (which == "death")
    {
        Learn(1); target.TeleportTo(origin + new Vector2(800, 0));
        Check("jump_before_death", Cast(owner.Spells[1], point: target.Position), owner.Spells[1].State.ToString()); Advance(400);
        Check("jump_actually_airborne", owner.MovementParameters != null, owner.MovementParameters != null);
        owner.TakeDamage(target, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(1500);
        Check("dead_jump_no_damage", owner.IsDead && Damage(target) == 0, new { owner.IsDead, damage = Damage(target) });
        other.TeleportTo(origin + new Vector2(700, 0)); other.Spells[2].SetLevel(1);
        Check("second_instance_e_after_death", CastFor(other, other.Spells[2], target), other.Spells[2].State.ToString()); Advance(800);
        Check("dot_started", target.HasBuff("ExplosiveShotDebuff"), target.HasBuff("ExplosiveShotDebuff"));
        target.TakeDamage(other, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(100);
        Check("dead_target_dot_cleaned", target.IsDead && !target.HasBuff("ExplosiveShotDebuff"), new { target.IsDead, dot = target.HasBuff("ExplosiveShotDebuff") });
    }
    else if (which == "cc_overlap")
    {
        Learn(3); var stun = ApiFunctionManager.AddBuff("Stun", 3, 1, owner.Spells[3], target, owner);
        Check("r_during_other_stun", Cast(owner.Spells[3], target), target.Status.ToString()); Advance(1500);
        Check("external_stun_survives_knockback", target.Status.HasFlag(StatusFlags.Stunned), target.Status.ToString());
        stun.DeactivateBuff(); Advance(25); Check("all_cc_expires", !target.Status.HasFlag(StatusFlags.Stunned), target.Status.ToString());
    }
    else if (which == "ap")
    {
        owner.Stats.AbilityPower.BaseValue = 100; Learn(2, 5);
        Check("ap_e_cast", Cast(owner.Spells[2], target), owner.Stats.AbilityPower.Total); Advance(6000);
        Check("ap_e_360", Math.Abs(Damage(target) - 360) < .01f, Damage(target));
        Learn(3, 3); target.Stats.CurrentHealth = 10000; Check("ap_r_cast", Cast(owner.Spells[3], target), owner.Spells[3].CastInfo.SpellLevel); Advance(1800);
        Check("ap_r_650", Math.Abs(Damage(target) - 650) < .01f, Damage(target));
    }
    else if (which == "ranks")
    {
        float[] q = { .3f, .5f, .7f, .9f, 1.1f }; float[] e = { 80, 125, 170, 215, 260 };
        for (int rank = 1; rank <= 5; rank++)
        {
            Learn(0, rank); var before = owner.Stats.AttackSpeedMultiplier.Total; Check($"q{rank}_cast", Cast(owner.Spells[0]), rank); Advance(100);
            Check($"q{rank}_bonus", Math.Abs(owner.Stats.AttackSpeedMultiplier.Total - before - q[rank - 1]) < .001f, owner.Stats.AttackSpeedMultiplier.Total - before); Advance(5100);
            Learn(2, rank); target.Stats.CurrentHealth = 10000; var mana = owner.Stats.CurrentMana; Check($"e{rank}_cast", Cast(owner.Spells[2], target), rank); Advance(6000);
            Check($"e{rank}_damage", Math.Abs(Damage(target) - e[rank - 1]) < .01f, Damage(target));
            Check($"e{rank}_cost", Math.Abs(mana - owner.Stats.CurrentMana - (40 + 10 * rank)) < .01f, mana - owner.Stats.CurrentMana);
            Check($"w{rank}_cd_data", owner.Spells[1].SpellData.Cooldown[rank] == 24 - 2 * rank, owner.Spells[1].SpellData.Cooldown[rank]);
        }
    }
    else if (which == "overlap")
    {
        Learn(2); other.Spells[2].SetLevel(5); other.TeleportTo(origin + new Vector2(0, 100));
        Check("first_dot", Cast(owner.Spells[2], target), owner.Spells[2].SpellName); Advance(2000);
        Check("second_caster_dot", CastFor(other, other.Spells[2], neighbor), other.Spells[2].SpellName); Advance(4000);
        Check("instance_damage_separate", Math.Abs(Damage(target) - 80) < .01f && Damage(neighbor) > 130 && Damage(neighbor) < 261, new { first = Damage(target), second = Damage(neighbor) });
        Check("first_expired_second_active", !target.HasBuff("ExplosiveShotDebuff") && neighbor.HasBuff("ExplosiveShotDebuff"), new { first = target.HasBuff("ExplosiveShotDebuff"), second = neighbor.HasBuff("ExplosiveShotDebuff") });
        Advance(2000); Check("second_total", Math.Abs(Damage(neighbor) - 260) < .01f, Damage(neighbor));
    }
    else throw new Exception($"Unknown case {which}");
}
catch (Exception ex) { failures.Add("exception"); checks["exception"] = ex.ToString(); Console.Error.WriteLine(ex); }
Check("no_script_runtime_errors", errors.Messages.Count == 0, errors.Messages);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { checks, failed_checks = failures, passed_all = failures.Count == 0 }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class TristanaErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log)
    { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
