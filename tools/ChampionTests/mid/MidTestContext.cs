using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

namespace ChampionTests.Mid;

// Setup helpers alter fixture state; casts and impacts always use the real
// request handler, Game.Update, script callbacks, missiles and damage pipeline.
public sealed class MidTestContext
{
    public Game Game { get; }
    public Champion Actor { get; }
    public Champion Twin { get; }
    public Champion Target { get; }
    public Champion OtherTarget { get; }
    public string CaseName { get; }
    public List<string> RegisteredCases { get; } = new();
    public Dictionary<string, object> Checks { get; } = new();
    public List<string> Failures { get; } = new();
    public bool ExecutedCase { get; private set; }

    public MidTestContext(Game game, string caseName)
    {
        Game = game;
        CaseName = caseName;
        var champions = game.PlayerManager.GetPlayers().Select(x => x.Champion).ToArray();
        var blue = champions.Where(x => x.Team == TeamId.TEAM_BLUE).ToArray();
        var purple = champions.Where(x => x.Team == TeamId.TEAM_PURPLE).ToArray();
        if (blue.Length != 2 || purple.Length != 2 || blue[0].Model != blue[1].Model)
            throw new InvalidOperationException("MID requires two identical blue actors and two purple targets.");
        Actor = blue[0]; Twin = blue[1]; Target = purple[0]; OtherTarget = purple[1];
        foreach (var champion in champions) champion.Stats.Level = 18;
        Place(Actor, new Vector2(7000, 7000));
        Place(Twin, new Vector2(9000, 9000));
        Place(Target, new Vector2(7300, 7000));
        Place(OtherTarget, new Vector2(7500, 7000));
        Step(25); // Update collision and vision after fixture placement.
    }

    public void RunCase(string name, Action body)
    {
        if (RegisteredCases.Contains(name)) throw new InvalidOperationException($"Duplicate case: {name}");
        RegisteredCases.Add(name);
        if (name != CaseName) return;
        if (ExecutedCase) throw new InvalidOperationException("One game world may execute only one case.");
        ExecutedCase = true;
        body();
    }

    public void Check(string name, bool passed, object observed)
    {
        if (!Checks.TryAdd(name, new { passed, observed })) throw new InvalidOperationException($"Duplicate check: {name}");
        if (!passed) Failures.Add(name);
        Console.WriteLine($"MID {CaseName}/{name}: {(passed ? "PASS" : "FAIL")}");
    }

    public void Step(float milliseconds, float tick = 25)
    {
        if (!float.IsFinite(milliseconds) || milliseconds < 0 || !float.IsFinite(tick) || tick <= 0)
            throw new ArgumentOutOfRangeException(nameof(milliseconds));
        var remaining = milliseconds;
        while (remaining > 0)
        {
            var delta = Math.Min(remaining, tick);
            Game.Update(delta);
            remaining -= delta;
        }
    }

    public Spell Learn(Champion owner, int slot, int rank = 1)
    {
        if (slot is < 0 or > 3 || rank < 1 || rank > owner.CharData.MaxLevels[slot])
            throw new ArgumentOutOfRangeException(nameof(rank));
        var spell = owner.Spells[(short)slot];
        spell.CastInfo.SpellLevel = (byte)(rank - 1);
        spell.LevelUp();
        owner.Stats.SetSpellEnabled((byte)slot, true);
        return spell;
    }

    public void Ready(Champion owner, int slot)
    {
        owner.SetSpellToCast(null, Vector2.Zero);
        owner.SetCastSpell(null);
        owner.SetTargetUnit(null, true);
        owner.UpdateMoveOrder(OrderType.Stop, false);
        var spell = owner.Spells[(short)slot];
        spell.ResetSpellCast();
        spell.SetCooldown(0, true);
    }

    public bool Cast(Champion owner, int slot, AttackableUnit? target = null, Vector2? position = null)
    {
        var point = position ?? target?.Position ?? owner.Position;
        return Game.RequestHandler.OnMessage(owner.ClientId,
            new CastSpellRequest((byte)slot, false, false, point, point, target?.NetId ?? 0));
    }

    public void Place(Champion unit, Vector2 position, float health = 10000, float mana = 10000)
    {
        unit.SetSpellToCast(null, Vector2.Zero);
        unit.SetTargetUnit(null, true);
        unit.UpdateMoveOrder(OrderType.Stop, false);
        unit.StopMovement();
        unit.SetPosition(position);
        Normalize(unit.Stats.HealthPoints, health);
        Normalize(unit.Stats.ManaPoints, mana);
        Normalize(unit.Stats.HealthRegeneration, 0);
        Normalize(unit.Stats.ManaRegeneration, 0);
        Normalize(unit.Stats.Armor, 0);
        Normalize(unit.Stats.MagicResist, 0);
        Normalize(unit.Stats.AbilityPower, 0);
        Normalize(unit.Stats.CooldownReduction, 0);
        unit.Stats.CurrentHealth = health;
        unit.Stats.CurrentMana = mana;
        unit.Stats.IsGeneratingGold = false;
    }

    public void ClearTarget(Champion unit)
    {
        foreach (var buff in unit.GetBuffs().ToArray()) buff.DeactivateBuff();
        Step(25);
    }

    private static void Normalize(Stat stat, float value)
    {
        stat.BaseValue = value;
        stat.BaseBonus = 0;
        stat.FlatBonus = 0;
        stat.PercentBonus = 0;
        stat.PercentBaseBonus = 0;
    }
}
