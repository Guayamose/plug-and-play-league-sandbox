using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 3) { Console.Error.WriteLine("LeonaTests <map11-config> <results> <port> [q|passive|w|w_miss|e|r|death|overlap]"); return 2; }
var which = args.Length > 3 ? args[3] : "q";
var checks = new Dictionary<string, object>();
var failures = new List<string>();
void Check(string name, bool passed, object observed) { checks[name] = new { passed, observed }; if (!passed) failures.Add(name); Console.WriteLine($"LEONA {name} {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float a, float b, float eps = .1f) => MathF.Abs(a - b) < eps;
try
{
    var cfg = JsonNode.Parse(File.ReadAllText(args[0]))!;
    foreach (var p in cfg["players"]!.AsArray()) p!["champion"] = "Leona";
    var game = new GameServerLauncher(ushort.Parse(args[2]), cfg.ToJsonString()).game;
    game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var players = game.PlayerManager.GetPlayers().ToArray();
    var owner = players[0].Champion;
    var ally = players.First(p => p.Team == players[0].Team && p.Champion != owner).Champion;
    var enemies = players.Where(p => p.Team != players[0].Team).Select(p => p.Champion).ToArray();
    var target = enemies[0]; var outer = enemies[1]; var distant = enemies[2];
    var singleAttacks = new HashSet<Champion>();
    void Advance(float ms)
    {
        while (ms > 0) { var step = Math.Min(ms, 25); game.Update(step); ms -= step; }
        foreach (var c in singleAttacks) { c.SetTargetUnit(null, true); c.UpdateMoveOrder(OrderType.Hold, true); c.CancelAutoAttack(true, true); }
        singleAttacks.Clear();
    }
    foreach (var p in players)
    {
        var c = p.Champion; c.SetPosition(new Vector2(5000 + p.PlayerId * 10, 5000));
        c.Stats.HealthPoints.BaseValue = 10000; c.Stats.CurrentHealth = 10000;
        c.Stats.ManaPoints.BaseValue = 10000; c.Stats.CurrentMana = 10000;
        c.Stats.HealthRegeneration.BaseValue = 0; c.Stats.ManaRegeneration.BaseValue = 0;
        c.Stats.Armor.BaseValue = 0; c.Stats.MagicResist.BaseValue = 0;
        c.Stats.AttackDamage.BaseValue = 100;
    }
    owner.SetPosition(new Vector2(7000, 7000)); ally.SetPosition(new Vector2(7000, 7100));
    target.SetPosition(new Vector2(7100, 7000)); outer.SetPosition(new Vector2(7500, 7500)); distant.SetPosition(new Vector2(8000, 8000));
    owner.Stats.AbilityPower.BaseValue = 100;
    void Rank(Champion c, int slot, int rank) { var s = c.Spells[(short)slot]; while (s.CastInfo.SpellLevel < rank) s.LevelUp(); s.SetCooldown(0); }
    bool Cast(Champion c, int slot, Vector2? pos = null) { var s = c.Spells[(short)slot]; var at = pos ?? c.Position; return c.CanCast(s) && s.Cast(at, at, null); }
    bool Attack(Champion c, Champion t)
    {
        c.CancelAutoAttack(true, true); c.AutoAttackSpell.SetCooldown(0);
        var accepted = c.CanAttack() && c.AutoAttackSpell.Cast(t.Position, t.Position, t);
        if (accepted) singleAttacks.Add(c);
        return accepted;
    }
    Rank(owner, 0, 1); Rank(owner, 1, 1); Rank(owner, 2, 1); Rank(owner, 3, 1);
    Advance(50);
    if (which == "q")
    {
        var mana = owner.Stats.CurrentMana; var range = owner.Stats.Range.Total; var hp = target.Stats.CurrentHealth;
        Check("q_cast", Cast(owner, 0), new { }); Advance(300);
        Check("q_cost_range_and_recast", Near(mana - owner.Stats.CurrentMana, 45) && Near(owner.Stats.Range.Total, range + 30) && !Cast(owner, 0), new { cost = mana - owner.Stats.CurrentMana, range = owner.Stats.Range.Total });
        Check("q_real_attack", Attack(owner, target), new { }); Advance(400);
        Check("q_physical_plus_magic_once", Near(hp - target.Stats.CurrentHealth, 170), new { damage = hp - target.Stats.CurrentHealth });
        Check("q_stun_and_mark", !target.CanMove() && !target.CanAttack() && target.HasBuff("LeonaSunlight"), new { status = target.Status.ToString() });
        Check("q_consumption_cleans_range_and_starts_cd", Near(owner.Stats.Range.Total, range) && owner.Spells[0].CurrentCooldown > 10 && !owner.HasBuff("LeonaShieldOfDaybreak"), new { range = owner.Stats.Range.Total, cd = owner.Spells[0].CurrentCooldown });
        Advance(1300); Check("q_stun_expiry", target.CanMove() && target.CanCast(), new { status = target.Status.ToString() });
        hp = target.Stats.CurrentHealth; Check("q_second_attack", Attack(owner, target), new { }); Advance(400);
        Check("q_no_duplicate_bonus", Near(hp - target.Stats.CurrentHealth, 100), new { damage = hp - target.Stats.CurrentHealth });
        Rank(owner, 0, 1); Check("q_rearm", Cast(owner, 0), new { }); Advance(6500);
        Check("q_unspent_expiry", Near(owner.Stats.Range.Total, range) && !owner.HasBuff("LeonaShieldOfDaybreak") && owner.Spells[0].CurrentCooldown > 10, new { range = owner.Stats.Range.Total, cd = owner.Spells[0].CurrentCooldown });
    }
    else if (which == "passive")
    {
        owner.Stats.Level = 9;
        Check("p_q_cast", Cast(owner, 0), new { }); Advance(300); Check("p_q_attack", Attack(owner, target), new { }); Advance(400);
        var hp = target.Stats.CurrentHealth;
        target.TakeDamage(owner, 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
        Check("p_caster_does_not_trigger", Near(hp - target.Stats.CurrentHealth, 1) && target.HasBuff("LeonaSunlight"), new { damage = hp - target.Stats.CurrentHealth });
        ally.SetPosition(new Vector2(7100, 7100)); hp = target.Stats.CurrentHealth;
        Check("p_allied_real_attack", Attack(ally, target), new { }); Advance(400);
        Check("p_level9_once", Near(hp - target.Stats.CurrentHealth, 180) && !target.HasBuff("LeonaSunlight"), new { damage = hp - target.Stats.CurrentHealth });
        hp = target.Stats.CurrentHealth; Check("p_repeat_attack", Attack(ally, target), new { }); Advance(400);
        Check("p_no_retrigger", Near(hp - target.Stats.CurrentHealth, 100), new { damage = hp - target.Stats.CurrentHealth });
        Rank(owner, 0, 1); Check("p_mark_again", Cast(owner, 0), new { }); Advance(300); Attack(owner, target); Advance(400); Advance(3550);
        Check("p_mark_expires", !target.HasBuff("LeonaSunlight"), new { });
        Rank(ally, 0, 1); Check("p_second_instance_cast", Cast(ally, 0), new { }); Advance(300); Attack(ally, target); Advance(400);
        Check("p_second_instance_independent", target.HasBuff("LeonaSunlight"), new { });
        hp = target.Stats.CurrentHealth; Attack(owner, target); Advance(400);
        Check("p_uses_second_caster_level", Near(hp - target.Stats.CurrentHealth, 120), new { damage = hp - target.Stats.CurrentHealth });
    }
    else if (which == "w" || which == "w_miss")
    {
        owner.Stats.Armor.FlatBonus = 100; owner.Stats.MagicResist.FlatBonus = 50;
        if (which == "w_miss") target.SetPosition(new Vector2(8000, 7000));
        var hp = target.Stats.CurrentHealth; var mana = owner.Stats.CurrentMana;
        Check("w_cast", Cast(owner, 1), new { }); Advance(100);
        Check("w_resists_and_cost", Near(owner.Stats.Armor.Total, 140) && Near(owner.Stats.MagicResist.Total, 80) && Near(mana - owner.Stats.CurrentMana, 60), new { armor = owner.Stats.Armor.Total, mr = owner.Stats.MagicResist.Total, cost = mana - owner.Stats.CurrentMana });
        Advance(2800); Check("w_no_early_explosion", Near(target.Stats.CurrentHealth, hp), new { damage = hp - target.Stats.CurrentHealth });
        Advance(200);
        Check("w_explosion_or_miss", Near(hp - target.Stats.CurrentHealth, which == "w" ? 100 : 0), new { damage = hp - target.Stats.CurrentHealth });
        Check("w_extension_only_on_hit", Near(owner.Stats.Armor.Total, which == "w" ? 140 : 100), new { armor = owner.Stats.Armor.Total });
        if (which == "w")
        {
            owner.Stats.Armor.FlatBonus += 100; Advance(25);
            Check("w_dynamic_bonus_resist", Near(owner.Stats.Armor.Total, 260), new { armor = owner.Stats.Armor.Total });
            owner.Stats.Armor.FlatBonus -= 100; Advance(25);
            Check("w_ratio_no_self_amplification", Near(owner.Stats.Armor.Total, 140), new { armor = owner.Stats.Armor.Total });
        }
        Advance(3100); Check("w_final_cleanup", Near(owner.Stats.Armor.Total, 100) && Near(owner.Stats.MagicResist.Total, 50), new { armor = owner.Stats.Armor.Total, mr = owner.Stats.MagicResist.Total });
    }
    else if (which == "e")
    {
        ApiEventManager.OnLaunchMissile.AddListener(checks, owner.Spells[(short)((int)SpellSlotType.ExtraSlots + 1)], (s, m) =>
        {
            Console.WriteLine($"E_LAUNCH time={game.GameTime} speed={m.GetSpeed()} start={m.Position} end={m.GetTargetPosition()}");
            ApiEventManager.OnSpellMissileEnd.AddListener(checks, m, ended => Console.WriteLine($"E_END time={game.GameTime} pos={ended.Position} first={target.Status} last={outer.Status} lastBuff={outer.HasBuff("LeonaZenithBladeRoot")}"), true);
        });
        target.SetPosition(new Vector2(7300, 7000)); outer.SetPosition(new Vector2(7600, 7000)); distant.SetPosition(new Vector2(7400, 7400));
        var hp = target.Stats.CurrentHealth; var ohp = outer.Stats.CurrentHealth; var dhp = distant.Stats.CurrentHealth; var mana = owner.Stats.CurrentMana;
        Check("e_cast", Cast(owner, 2, new Vector2(7900, 7000)), new { }); Advance(800);
        Check("e_pierces_two_once", Near(hp - target.Stats.CurrentHealth, 100) && Near(ohp - outer.Stats.CurrentHealth, 100) && Near(dhp - distant.Stats.CurrentHealth, 0), new { first = hp - target.Stats.CurrentHealth, last = ohp - outer.Stats.CurrentHealth, miss = dhp - distant.Stats.CurrentHealth });
        Check("e_cost_and_last_root", Near(mana - owner.Stats.CurrentMana, 60) && !outer.CanMove(), new { cost = mana - owner.Stats.CurrentMana, status = outer.Status.ToString(), firstStatus = target.Status.ToString(), lastX = outer.Position.X, ownerX = owner.Position.X });
        Advance(400); Check("e_dashes_to_last_champion", Vector2.Distance(owner.Position, outer.Position) < 150, new { x = owner.Position.X, y = owner.Position.Y });
        Advance(500); Check("e_root_expires", outer.CanMove(), new { status = outer.Status.ToString() });
        Advance(4000);
        foreach (var c in new[] { owner, ally, target, outer, distant }) { c.SetTargetUnit(null, true); c.StopMovement(); c.UpdateMoveOrder(OrderType.Hold, true); c.CancelAutoAttack(true, true); }
        owner.SetPosition(new Vector2(7000, 7000)); ally.SetPosition(new Vector2(7000, 8000));
        target.SetPosition(new Vector2(7300, 7000)); outer.SetPosition(new Vector2(7300, 8000)); distant.SetPosition(new Vector2(8500, 8500));
        Rank(owner, 2, 5); Rank(ally, 2, 1); Advance(50);
        hp = target.Stats.CurrentHealth; ohp = outer.Stats.CurrentHealth;
        Check("e_second_cast_two_instances", Cast(owner, 2, new Vector2(7900, 7000)) && Cast(ally, 2, new Vector2(7900, 8000)), new { });
        Advance(300); owner.Stats.AbilityPower.BaseValue = 1000; Advance(900);
        Check("e_snapshot_rank_and_instances", Near(hp - target.Stats.CurrentHealth, 260) && Near(ohp - outer.Stats.CurrentHealth, 60), new { rank5 = hp - target.Stats.CurrentHealth, otherRank1 = ohp - outer.Stats.CurrentHealth });
        Check("e_independent_dash_targets", Vector2.Distance(owner.Position, target.Position) < 150 && Vector2.Distance(ally.Position, outer.Position) < 150, new { ownerX = owner.Position.X, ownerY = owner.Position.Y, allyX = ally.Position.X, allyY = ally.Position.Y });
    }
    else if (which == "r")
    {
        var center = new Vector2(7600, 7000);
        target.SetPosition(center); outer.SetPosition(center + new Vector2(200, 0)); distant.SetPosition(center + new Vector2(350, 0));
        var hp = target.Stats.CurrentHealth; var ohp = outer.Stats.CurrentHealth; var dhp = distant.Stats.CurrentHealth; var mana = owner.Stats.CurrentMana;
        Check("r_cast", Cast(owner, 3, center), new { }); Advance(400);
        Check("r_delay", Near(target.Stats.CurrentHealth, hp), new { damage = hp - target.Stats.CurrentHealth });
        Advance(450);
        Check("r_damage_radii_and_cost", Near(hp - target.Stats.CurrentHealth, 230) && Near(ohp - outer.Stats.CurrentHealth, 230) && Near(dhp - distant.Stats.CurrentHealth, 0) && Near(mana - owner.Stats.CurrentMana, 100), new { center = hp - target.Stats.CurrentHealth, outer = ohp - outer.Stats.CurrentHealth, outside = dhp - distant.Stats.CurrentHealth, cost = mana - owner.Stats.CurrentMana });
        Check("r_center_stun_outer_slow", !target.CanMove() && outer.CanMove() && outer.HasBuff("LeonaSolarFlareSlow"), new { center = target.Status.ToString(), outer = outer.Status.ToString() });
        Check("r_vision_region", game.ObjectManager.GetObjects().Values.OfType<Region>().Any(x => x.Team == owner.Team && Near(x.VisionRadius, 800) && Vector2.Distance(x.Position, center) < 1), new { });
        Advance(1600); Check("r_cc_expiry", target.CanMove() && !outer.HasBuff("LeonaSolarFlareSlow"), new { });
        Advance(1500); Check("r_vision_expiry", !game.ObjectManager.GetObjects().Values.OfType<Region>().Any(x => x.Team == owner.Team && Near(x.VisionRadius, 800) && Vector2.Distance(x.Position, center) < 1), new { });
        owner.Spells[3].SetCooldown(0); var m = owner.Stats.CurrentMana;
        Check("r_out_of_range_rejected", !Cast(owner, 3, new Vector2(9000, 7000)) && Near(owner.Stats.CurrentMana, m), new { mana = owner.Stats.CurrentMana });
    }
    else if (which == "overlap")
    {
        Check("overlap_q_cast", Cast(owner, 0), new { }); Advance(100);
        Check("overlap_q_attack", Attack(owner, target), new { }); Advance(400);
        Check("overlap_r_cast", Cast(owner, 3, target.Position), new { }); Advance(850);
        Check("overlap_both_stuns", target.HasBuff("LeonaDaybreakStun") && target.HasBuff("LeonaSolarFlareStun") && !target.CanMove(), new { status = target.Status.ToString() });
        Advance(500);
        Check("overlap_q_expiry_preserves_r", !target.HasBuff("LeonaDaybreakStun") && target.HasBuff("LeonaSolarFlareStun") && !target.CanMove(), new { status = target.Status.ToString() });
        Advance(1200); Check("overlap_final_expiry", target.CanMove() && target.CanCast(), new { status = target.Status.ToString() });
    }
    else if (which == "death")
    {
        var armor = owner.Stats.Armor.Total; var range = owner.Stats.Range.Total;
        Check("death_q", Cast(owner, 0), new { }); Advance(300);
        Check("death_w", Cast(owner, 1), new { }); Advance(100);
        var hp = target.Stats.CurrentHealth;
        owner.TakeDamage(target, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(3500);
        Check("death_no_w_explosion_and_cleanup", owner.IsDead && Near(target.Stats.CurrentHealth, hp) && Near(owner.Stats.Armor.Total, armor) && Near(owner.Stats.Range.Total, range), new { owner.IsDead, damage = hp - target.Stats.CurrentHealth, armor = owner.Stats.Armor.Total, range = owner.Stats.Range.Total });
    }
    else throw new ArgumentException("Unknown case " + which);
    game.Stop();
}
catch (Exception ex) { failures.Add("exception"); checks["exception"] = ex.ToString(); Console.Error.WriteLine(ex); }
var output = new { champion = "Leona", scenario = which, passed_all = failures.Count == 0, failures, checks };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
