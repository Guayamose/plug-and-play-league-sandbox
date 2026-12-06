using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 3 || args.Length > 4) { Console.Error.WriteLine("EzrealProbe <config> <results> <port> [q|w|e|r|passive|negative|selfcatch|overlap]"); return 2; }
var checks = new Dictionary<string, object?>();
var failures = new List<string>();
var errors = new Errors();
void Check(string key, bool passed, object? observed)
{
    checks[key] = new { passed, observed };
    if (!passed) failures.Add(key);
    Console.WriteLine($"EZREAL {key} {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
bool Near(float actual, float expected, float epsilon = 0.05f) => Math.Abs(actual - expected) <= epsilon;
try
{
    _ = LoggerProvider.GetLogger();
    errors.ActivateOptions();
    foreach (var repository in LogManager.GetAllRepositories())
        if (repository is Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
    var game = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0]), 420).game;
    if (game.Map?.Id != 11) throw new InvalidOperationException("Map11 is required.");
    var people = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var blue = people.Where(p => p.Team == TeamId.TEAM_BLUE && p.Model == "Ezreal").ToArray();
    var purple = people.Where(p => p.Team == TeamId.TEAM_PURPLE).ToArray();
    if (blue.Length < 2 || purple.Length < 2) throw new InvalidOperationException("Two allied Ezreals and two enemies are required.");
    var owner = blue[0]; var ally = blue[1]; var first = purple[0]; var second = purple[1];
    void Advance(float milliseconds)
    {
        while (milliseconds > 0) { var step = Math.Min(25, milliseconds); game.Update(step); milliseconds -= step; }
    }
    void CleanStats(AttackableUnit unit)
    {
        unit.Stats.HealthPoints.BaseValue = 10000;
        unit.Stats.CurrentHealth = 10000;
        unit.Stats.HealthRegeneration.BaseValue = 0;
        unit.Stats.ManaPoints.BaseValue = 10000;
        unit.Stats.CurrentMana = 10000;
        unit.Stats.ManaRegeneration.BaseValue = 0;
        unit.Stats.Armor.BaseValue = 0;
        unit.Stats.MagicResist.BaseValue = 0;
        unit.Stats.AttackDamage.BaseValue = 100;
        unit.Stats.AbilityPower.BaseValue = 100;
        if (unit is ObjAIBase ai) { ai.PauseAI(true); ai.UpdateMoveOrder(OrderType.Hold, true); }
    }
    foreach (var unit in people)
    {
        CleanStats(unit);
        for (short slot = 0; slot < 4; slot++) unit.Spells[slot].SetLevel(1);
        unit.Stats.Level = 18;
    }
    var origin = new Vector2(7000, 7000);
    owner.TeleportTo(origin.X, origin.Y);
    ally.TeleportTo(7000, 7600);
    first.TeleportTo(7500, 7000);
    second.TeleportTo(7800, 7000);
    game.Start();
    Advance(50);
    bool Fire(Champion caster, short slot, Vector2 point) => caster.CanCast(caster.Spells[slot]) && caster.Spells[slot].Cast(point, point);
    var test = args.Length == 4 ? args[3] : "q";
    Check("scripts_bound", owner.Spells.Where(s => s.Key >= 0 && s.Key < 4).All(s => !s.Value.HasEmptyScript)
        && !owner.Spells[45].HasEmptyScript && !owner.Spells[46].HasEmptyScript && !owner.Spells[47].HasEmptyScript,
        owner.Spells.Where(s => s.Key < 4 || s.Key >=45 && s.Key <=48).Select(s => new { slot = s.Key, s.Value.SpellName, type = s.Value.Script?.GetType().FullName }));
    if (test == "q")
    {
        int onHit = 0, launched = 0;
        float distance = 0;
        ApiEventManager.OnHitUnit.AddListener(checks, owner, _ => onHit++, false);
        ApiEventManager.OnLaunchMissile.AddListener(checks, owner.Spells[45], (_, missile) =>
        { launched++; if (missile is SpellCircleMissile circle) distance = Vector2.Distance(circle.Position, circle.Destination); }, false);
        var mana = owner.Stats.CurrentMana;
        Check("q_cast", Fire(owner, 0, new Vector2(9000, 7000)), owner.Spells[0].State);
        Check("q_cost", Near(mana - owner.Stats.CurrentMana, 28), mana - owner.Stats.CurrentMana);
        Advance(1000);
        Check("q_projectile_range", launched == 1 && Near(distance, 1150), new { launched, distance });
        Check("q_first_hit_only", Near(10000 - first.Stats.CurrentHealth, 185) && Near(second.Stats.CurrentHealth, 10000), new { first = first.Stats.CurrentHealth, second = second.Stats.CurrentHealth });
        Check("q_on_hit_once", onHit == 1, onHit);
        Check("q_cooldown_reduction", owner.Spells[0].CurrentCooldown < 5.1f, owner.Spells[0].CurrentCooldown);
        Check("q_passive", owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount == 1, owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount);
        owner.Spells[0].SetCooldown(0); owner.Spells[0].SetLevel(5);
        var health = first.Stats.CurrentHealth;
        Check("q_rank5_cast", Fire(owner, 0, first.Position), owner.Spells[0].State); Advance(1000);
        Check("q_rank5_damage", Near(health - first.Stats.CurrentHealth, 265), health - first.Stats.CurrentHealth);
    }
    else if (test == "w")
    {
        ally.TeleportTo(7250,7000); Advance(50);
        var mana = owner.Stats.CurrentMana;
        Check("w_cast", Fire(owner, 1, second.Position), owner.Spells[1].State);
        Check("w_cost", Near(mana-owner.Stats.CurrentMana,50), mana-owner.Stats.CurrentMana);
        Advance(1100);
        Check("w_pierces_enemy_champions", Near(10000-first.Stats.CurrentHealth,150) && Near(10000-second.Stats.CurrentHealth,150), new { first=first.Stats.CurrentHealth,second=second.Stats.CurrentHealth });
        Check("w_ally_buff", ally.HasBuff("EzrealWBuff") && Near(ally.Stats.AttackSpeedMultiplier.PercentBonus,.2f), ally.Stats.AttackSpeedMultiplier.PercentBonus);
        Check("w_no_free_self_buff", !owner.HasBuff("EzrealWBuff"), owner.HasBuff("EzrealWBuff"));
        Check("w_passive_per_champion", owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount==3, owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount);
        Check("w_cooldown", owner.Spells[1].CurrentCooldown > 8 && owner.Spells[1].CurrentCooldown <9,owner.Spells[1].CurrentCooldown);
        Advance(6100);
        Check("w_expiry", !ally.HasBuff("EzrealWBuff") && Near(ally.Stats.AttackSpeedMultiplier.PercentBonus,0),ally.Stats.AttackSpeedMultiplier.PercentBonus);
    }
    else if (test == "selfcatch")
    {
        first.TeleportTo(10000,10000); second.TeleportTo(10500,10500); Advance(50);
        Check("selfcatch_w",Fire(owner,1,new Vector2(8000,7000)),owner.Spells[1].State); Advance(300);
        Check("selfcatch_not_initial",!owner.HasBuff("EzrealWBuff"),owner.HasBuff("EzrealWBuff"));
        Check("selfcatch_e",Fire(owner,2,new Vector2(7475,7000)),owner.Spells[2].State); Advance(500);
        Check("selfcatch_buff",owner.HasBuff("EzrealWBuff"),new { owner.Position,hasBuff=owner.HasBuff("EzrealWBuff") });
    }
    else if (test == "e")
    {
        first.TeleportTo(7675,7000); second.TeleportTo(7775,7000); Advance(50);
        var mana=owner.Stats.CurrentMana;
        Check("e_cast",Fire(owner,2,new Vector2(8000,7000)),owner.Spells[2].State);
        Check("e_cost",Near(mana-owner.Stats.CurrentMana,90),mana-owner.Stats.CurrentMana);
        Advance(1000);
        Check("e_blink_clamp",Near(Vector2.Distance(origin,owner.Position),475,1),owner.Position);
        Check("e_nearest_only",Near(10000-first.Stats.CurrentHealth,150) && Near(second.Stats.CurrentHealth,10000),new { first=first.Stats.CurrentHealth,second=second.Stats.CurrentHealth });
        Check("e_cooldown",owner.Spells[2].CurrentCooldown>18 && owner.Spells[2].CurrentCooldown<19,owner.Spells[2].CurrentCooldown);
        Check("e_passive",owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount==1,owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount);
    }
    else if (test == "r")
    {
        var victims=new List<AttackableUnit>();
        for(int i=0;i<9;i++)
        {
            var minion=new Minion(game,first,new Vector2(7300+160*i,7000),"SRU_ChaosMinionMelee","EzrealRProbe"+i,team:TeamId.TEAM_PURPLE,AIScript:"");
            CleanStats(minion); game.ObjectManager.AddObject(minion); victims.Add(minion);
        }
        first.TeleportTo(10000,10000); second.TeleportTo(10500,10500); Advance(50);
        var damage=new List<float>();
        foreach(var victim in victims) ApiEventManager.OnTakeDamage.AddListener(checks,victim,data=>damage.Add(data.Damage),false);
        var mana=owner.Stats.CurrentMana;
        Check("r_cast",Fire(owner,3,new Vector2(10000,7000)),owner.Spells[3].State);
        Check("r_cost",Near(mana-owner.Stats.CurrentMana,100),mana-owner.Stats.CurrentMana);
        Advance(900);
        Check("r_one_second_windup",damage.Count==0 && owner.Spells[3].State==SpellState.STATE_CASTING,new { hits=damage.Count,state=owner.Spells[3].State });
        Advance(1700);
        var expected=Enumerable.Range(0,9).Select(i=>440*Math.Max(.3f,1-.1f*i)).OrderByDescending(x=>x).ToArray();
        var actual=damage.OrderByDescending(x=>x).ToArray();
        Check("r_damage_falloff_floor",actual.Length==9 && actual.Zip(expected).All(pair=>Near(pair.First,pair.Second)),new { actual,expected });
        Check("r_once_per_victim",victims.All(v=>v.Stats.CurrentHealth<10000) && damage.Count==9,new { hits=damage.Count,health=victims.Select(v=>v.Stats.CurrentHealth) });
        Check("r_cooldown",owner.Spells[3].CurrentCooldown>78 && owner.Spells[3].CurrentCooldown<79,owner.Spells[3].CurrentCooldown);
        Check("r_passive_cap",owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount==5,owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount);
    }
    else if(test=="ranks")
    {
        foreach (short slot in new short[] { 0, 1, 2, 3 })
        {
            var limit = slot == 3 ? 3 : 5;
            for (byte rank = 1; rank <= limit; rank++)
            {
                owner.TeleportTo(origin.X, origin.Y);
                first.TeleportTo(slot == 2 ? 7675 : 7500, 7000);
                second.TeleportTo(10000, 10000);
                owner.Spells[slot].SetLevel(rank);
                owner.Spells[slot].SetCooldown(0);
                Advance(50);
                var health = first.Stats.CurrentHealth;
                var mana = owner.Stats.CurrentMana;
                var point = slot == 2 ? new Vector2(7475, 7000) : first.Position;
                Check($"rank_{slot}_{rank}_cast", Fire(owner, slot, point), owner.Spells[slot].State);
                var cost = slot == 0 ? 25 + rank * 3 : slot == 1 ? 40 + rank * 10 : slot == 2 ? 90 : 100;
                Check($"rank_{slot}_{rank}_cost", Near(mana-owner.Stats.CurrentMana,cost), mana-owner.Stats.CurrentMana);
                Advance(slot == 3 ? 1600 : 1100);
                var expected = slot == 0 ? 165 + rank * 20 : slot == 1 ? 105 + rank * 45 : slot == 2 ? 100 + rank * 50 : 290 + rank * 150;
                Check($"rank_{slot}_{rank}_damage",Near(health-first.Stats.CurrentHealth,expected),new { actual=health-first.Stats.CurrentHealth,expected });
            }
        }
    }
    else if(test=="passive")
    {
        second.TeleportTo(7500,7600); Advance(50);
        Check("passive_other_instance_cast",Fire(ally,0,second.Position),ally.Spells[0].State); Advance(1000);
        for(int i=0;i<6;i++) { owner.Spells[0].SetCooldown(0); Check("passive_cast_"+i,Fire(owner,0,first.Position),owner.Spells[0].State); Advance(800); }
        Check("passive_cap",owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount==5 && Near(owner.Stats.AttackSpeedMultiplier.PercentBonus,.5f),new { stacks=owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount,bonus=owner.Stats.AttackSpeedMultiplier.PercentBonus });
        Check("passive_isolation",ally.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount==1 && Near(ally.Stats.AttackSpeedMultiplier.PercentBonus,.1f),new { stacks=ally.GetBuffWithName("EzrealRisingSpellForceBuff")?.StackCount,bonus=ally.Stats.AttackSpeedMultiplier.PercentBonus });
        Advance(6200);
        Check("passive_expiry",!owner.HasBuff("EzrealRisingSpellForceBuff") && Near(owner.Stats.AttackSpeedMultiplier.PercentBonus,0),owner.Stats.AttackSpeedMultiplier.PercentBonus);
    }
    else if(test=="overlap")
    {
        // Rank1 and rank5 W missiles coexist; each ally buff must use its missile's captured rank.
        first.TeleportTo(10000,10000); second.TeleportTo(10500,10500);
        ally.TeleportTo(7900,7000); Advance(50);
        Check("overlap_first_cast",Fire(owner,1,new Vector2(8000,7000)),owner.Spells[1].State); Advance(300);
        owner.Spells[1].SetLevel(5); owner.Spells[1].SetCooldown(0);
        Check("overlap_second_cast",Fire(owner,1,new Vector2(7000,8000)),owner.Spells[1].State); Advance(600);
        Check("overlap_rank_snapshot",ally.HasBuff("EzrealWBuff") && Near(ally.Stats.AttackSpeedMultiplier.PercentBonus,.2f),ally.Stats.AttackSpeedMultiplier.PercentBonus);
    }
    else if(test=="negative")
    {
        owner.Spells[0].SetLevel(0); var mana=owner.Stats.CurrentMana;
        Check("unlearned_rejected",!Fire(owner,0,first.Position),owner.Spells[0].State);
        Check("unlearned_no_cost",Near(owner.Stats.CurrentMana,mana),owner.Stats.CurrentMana);
        owner.Spells[0].SetLevel(1); owner.Stats.CurrentMana=0;
        Check("no_mana_rejected",!Fire(owner,0,first.Position),owner.Spells[0].State);
        owner.Stats.CurrentMana=10000; owner.SetStatus(StatusFlags.Silenced,true);
        Check("silence_rejected",!Fire(owner,0,first.Position),owner.Spells[0].State);
        owner.SetStatus(StatusFlags.Silenced,false);
        Check("negative_valid_cast",Fire(owner,0,first.Position),owner.Spells[0].State); Advance(1000);
        Check("cooldown_rejected",!Fire(owner,0,first.Position),owner.Spells[0].State);
        owner.Spells[0].SetCooldown(0);
        owner.TakeDamage(first,20000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
        Check("death_rejected",owner.IsDead && !Fire(owner,0,first.Position),new { owner.IsDead,state=owner.Spells[0].State });
        Advance(25); // TakeDamage queues the death; the next unit update invokes Champion.Die.
        Check("death_deactivates_passive",owner.GetBuffWithName("EzrealRisingSpellForceBuff")?.Elapsed()!=false
            && Near(owner.Stats.AttackSpeedMultiplier.PercentBonus,0),owner.Stats.AttackSpeedMultiplier.PercentBonus);
        Advance(25);
        Check("death_cleans_passive",!owner.HasBuff("EzrealRisingSpellForceBuff"),owner.HasBuff("EzrealRisingSpellForceBuff"));
    }
    else throw new ArgumentException("Unknown test case "+test);
    Check("runtime_errors",errors.Count==0,new { errors.Count,errors.Messages });
}
catch(Exception error) { Check("exception",false,error.ToString()); }
checks["passed_all"]=failures.Count==0;
checks["failures"]=failures;
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1],JsonSerializer.Serialize(checks,new JsonSerializerOptions { WriteIndented=true }));
return failures.Count==0 ? 0 : 1;

sealed class Errors : AppenderSkeleton
{
    public int Count;
    public List<string> Messages=new();
    protected override void Append(LoggingEvent item)
    {
        if(item.Level>=Level.Error) { Count++; if(Messages.Count<12) Messages.Add(item.RenderedMessage); }
    }
}

