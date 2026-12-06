using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
namespace Buffs
{
 public class Spellblade420Cooldown : IBuffGameScript
 {
  public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType=BuffType.INTERNAL, BuffAddType=BuffAddType.REPLACE_EXISTING };
  public StatsModifier StatsModifier { get; } = new StatsModifier();
 }
 public class Trinity420Ready : IBuffGameScript
 {
  public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType=BuffType.COMBAT_ENCHANCER, BuffAddType=BuffAddType.REPLACE_EXISTING };
  public StatsModifier StatsModifier { get; } = new StatsModifier();
 }
 public class Trinity420Rage : IBuffGameScript
 {
  public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType=BuffType.HASTE, BuffAddType=BuffAddType.REPLACE_EXISTING };
  public StatsModifier StatsModifier { get; } = new StatsModifier();
  public void OnActivate(AttackableUnit unit,Buff buff,Spell spell)
  { StatsModifier.MoveSpeed.FlatBonus=(unit is ObjAIBase ai && ai.IsMelee)?20:10; unit.AddStatModifier(StatsModifier); }
 }
 public class Trinity420KillRage : IBuffGameScript
 {
  public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType=BuffType.HASTE, BuffAddType=BuffAddType.REPLACE_EXISTING };
  public StatsModifier StatsModifier { get; } = new StatsModifier();
  public void OnActivate(AttackableUnit unit,Buff buff,Spell spell)
  { StatsModifier.MoveSpeed.FlatBonus=(unit is ObjAIBase ai && ai.IsMelee)?60:30; unit.AddStatModifier(StatsModifier); }
 }
 public class RuinedKing420Slow : IBuffGameScript
 {
  public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType=BuffType.SLOW, BuffAddType=BuffAddType.REPLACE_EXISTING };
  public StatsModifier StatsModifier { get; } = new StatsModifier();
  public void OnActivate(AttackableUnit unit,Buff buff,Spell spell)
  { StatsModifier.MoveSpeed.PercentBonus=-.25f; unit.AddStatModifier(StatsModifier); }
 }
 public class RuinedKing420Haste : IBuffGameScript
 {
  public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData { BuffType=BuffType.HASTE, BuffAddType=BuffAddType.REPLACE_EXISTING };
  public StatsModifier StatsModifier { get; } = new StatsModifier();
  private AttackableUnit _unit;
  public void OnActivate(AttackableUnit unit,Buff buff,Spell spell) { _unit=unit; }
  public void SetStolenSpeed(float speed) { StatsModifier.MoveSpeed.FlatBonus=speed; _unit.AddStatModifier(StatsModifier); }
 }
}
