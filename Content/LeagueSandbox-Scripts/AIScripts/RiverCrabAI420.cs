using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace AIScripts
{
    // Coordinates and timers come from the 4.20 RiverRegions/RiverCrab components.
    public class RiverCrabAI420 : IAIScript
    {
        public AIScriptMetaData AIScriptMetaData { get; set; } = new AIScriptMetaData();
        private Monster owner;
        private Vector2[] path, top, bottom;
        private Vector2 center;
        private int waypoint = 3, direction = -1;
        private float clock, actionTimer, regenTimer;
        private readonly List<Threat> threats = new List<Threat>();
        private class Threat { public AttackableUnit Unit; public float Until; }
        public Vector2 RiverCenter => center;
        public bool IsFleeing => threats.Count > 0;
        public void OnActivate(ObjAIBase unit)
        {
            owner = unit as Monster;
            var north = Vector2.DistanceSquared(owner.Position,new Vector2(4200,9800))
                < Vector2.DistanceSquared(owner.Position,new Vector2(10500,5000));
            center = north ? new Vector2(4200,9800) : new Vector2(10500,5000);
            path = north ? Points(3720,9920,4030,9460,4710,9190,5240,8950,5890,8810)
                : Points(11190,4660,11020,5130,10440,5520,9830,5780,9190,6030);
            top = north ? Points(2840,11270,3100,11500,3800,11000,4500,9900,6750,8650)
                : Points(8150,6100,8850,6650,9500,6200,10800,5500,11300,4900,11900,4000);
            bottom = north ? Points(2840,11270,3600,9700,4700,8900,6115,8100,6800,8600)
                : Points(8150,6100,9500,5300,10200,4800,11000,4100,11300,3900,11900,4000);
            owner.SetStatus(StatusFlags.CanAttack,false);
            owner.SetTargetUnit(null);
            ApiEventManager.OnTakeDamage.AddListener(this,owner,OnDamage,false);
        }
        private static Vector2[] Points(params float[] values)
        { var result=new Vector2[values.Length/2]; for(var i=0;i<result.Length;i++) result[i]=new Vector2(values[i*2],values[i*2+1]); return result; }
        private void OnDamage(DamageData damage)
        {
            if(damage.HealthDamage<=0 || damage.Attacker==null || owner.IsDead || damage.Attacker.Team==TeamId.TEAM_NEUTRAL) return;
            var old=threats.FirstOrDefault(t=>t.Unit==damage.Attacker);
            if(old==null) threats.Add(new Threat{Unit=damage.Attacker,Until=clock+5000}); else old.Until=clock+5000;
            regenTimer=0;
            actionTimer=500;
        }
        private static float BorderY(Vector2[] border,float x)
        {
            for(var i=0;i<border.Length-1;i++) if(x>=border[i].X&&x<=border[i+1].X)
                return border[i].Y+(border[i+1].Y-border[i].Y)*(x-border[i].X)/(border[i+1].X-border[i].X);
            return x<border[0].X?border[0].Y:border[border.Length-1].Y;
        }
        public Vector2 ClampToRiver(Vector2 point)
        { return ClampToRiver(point,out _); }
        private Vector2 ClampToRiver(Vector2 point,out int clamps)
        {
            clamps=0;
            var x=Math.Clamp(point.X,top[0].X,top[top.Length-1].X);
            if(x!=point.X) { point.X=x; clamps++; }
            var upper=BorderY(top,point.X); var lower=BorderY(bottom,point.X);
            if(point.Y>upper) { point.Y=upper; clamps++; }
            if(point.Y<lower) { point.Y=lower; clamps++; }
            return point;
        }
        private void Move(Vector2 destination)
        {
            var clamped=ClampToRiver(destination,out var clamps);
            if(clamps>1)
            {
                // RiverCornered.lua casts a dash towards the middle. Preserve
                // its ability to cross a body-blocking attacker. The hidden
                // original dash speed is unavailable: use the client's base
                // movement speed as the documented timing approximation.
                direction=-direction;
                owner.SetTargetUnit(null);
                owner.DashToLocation(center,owner.Stats.MoveSpeed.Total,"Spell1",consideredCC:false);
                return;
            }
            owner.UpdateMoveOrder(OrderType.MoveTo,false);
            owner.SetPathTrueEnd(clamped);
        }
        public void OnUpdate(float diff)
        {
            if(owner==null || owner.IsDead) return;
            clock+=diff;
            owner.SetTargetUnit(null);
            owner.SetStatus(StatusFlags.CanAttack,false);
            threats.RemoveAll(t=>t.Until<=clock || t.Unit.IsDead || t.Unit.IsToRemove());
            if(owner.MovementParameters!=null) return;
            // Spawn is 147.8s plus the 2.2s emergence animation in the map data.
            if(clock<2200) return;
            actionTimer+=diff;
            if(threats.Count>0)
            {
                regenTimer=0;
                if(actionTimer<500) return;
                actionTimer%=500;
                var away=owner.Position-threats[0].Unit.Position;
                if(away.LengthSquared()<1) away=center-owner.Position;
                if(away.LengthSquared()<1) away=Vector2.UnitX;
                Move(owner.Position+Vector2.Normalize(away)*600);
            }
            else
            {
                regenTimer+=diff;
                while(regenTimer>=1000) { regenTimer-=1000; owner.Stats.CurrentHealth=Math.Min(owner.Stats.HealthPoints.Total,owner.Stats.CurrentHealth+owner.Stats.HealthPoints.Total*.125f); }
                if(actionTimer<250) return;
                actionTimer%=250;
                Move(path[waypoint]);
                if(Vector2.DistanceSquared(owner.Position,path[waypoint])<300*300)
                {
                    if(waypoint==0) direction=1; else if(waypoint==path.Length-1) direction=-1;
                    waypoint+=direction;
                }
            }
        }
    }
}
