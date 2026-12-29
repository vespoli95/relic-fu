using System.Collections.Generic;
using RelicRumble.Config;
using UnityEngine;

namespace RelicRumble.UI
{
    // The title brawl as a function of time: two duels in front, four casters trading shots
    // over their heads. No health, winners or random numbers, so it can run forever.
    // The camera looks along -Z, so moving right on screen means moving along -X.
    internal static class TitleFight
    {
        internal struct Actor
        {
            public Vector3 Position;
            public float Yaw, Lean, Progress;
            public string Pose;
            public bool Nocked;
        }

        // One stretched diamond. Shots, sword trails and sparks are all built from these.
        internal struct Shard
        {
            public Vector3 Position, Direction;
            public float Length, Width, Alpha;
            public Color Color;
        }

        private const float RunSpeed = 5.2f, FightStart = 1.75f;
        private const float DuelLoop = 4.2f, ShotLoop = 4.4f, Release = .42f, Flight = .9f;

        // Screen position, depth and side (1 faces right), by ClassId.
        private static readonly Vector3[] Marks =
        {
            new(-2.15f,.7f,1), new(-3.85f,-.3f,1), new(3.85f,-.3f,-1), new(-3.75f,-2.6f,1),
            new(-.65f,.7f,-1), new(.8f,.95f,1), new(3.75f,-2.6f,-1), new(2.3f,.95f,-1)
        };
        private static readonly Color[] Accents =
        {
            new(1,.84f,.24f), new(.56f,1,.44f), new(.76f,.44f,1), new(1,.56f,.14f),
            new(.3f,.96f,1), new(1,.48f,.09f), new(.62f,.96f,1), new(1,.85f,.39f)
        };
        private static readonly Color Steel = new(1,.93f,.7f);

        internal static void Evaluate(float time, Actor[] actors, List<Shard> shards)
        {
            shards.Clear();
            for (int i=0;i<actors.Length;i++) actors[i] = Enter(i,time);
            float fight = time-FightStart;
            if (fight < 0) return;
            Duel(actors,shards,ClassId.Templar,ClassId.Bandit,fight,0);
            Duel(actors,shards,ClassId.Warlord,ClassId.Priest,fight-.75f,3);
            Shoot(actors,shards,ClassId.Ranger,ClassId.Witch,fight,true);
            Shoot(actors,shards,ClassId.Necromancer,ClassId.Ranger,fight-1.1f,true);
            Shoot(actors,shards,ClassId.Pyromancer,ClassId.Necromancer,fight-2.2f,false);
            Shoot(actors,shards,ClassId.Witch,ClassId.Pyromancer,fight-3.3f,false);
        }

        private static Vector3 Place(int i, float forward = 0, float height = 0) =>
            new(-(Marks[i].x+Marks[i].z*forward),height,Marks[i].y);

        // Everyone charges in from their own side, then holds a guard until the first blow.
        private static Actor Enter(int i, float time)
        {
            float side = Marks[i].z;
            float left = Mathf.Max(0,Marks[i].x*side+6.4f-Mathf.Max(0,time)*RunSpeed);
            return new Actor
            {
                Position = Place(i,-left),
                Yaw = -side*(left > 0 ? 74 : 60),
                Pose = left > 0 ? "Run" : "Idle",
                Progress = Mathf.Repeat(time*(left > 0 ? 1.9f : .25f)+i*.13f,1),
                Nocked = true
            };
        }

        private static void Duel(Actor[] actors, List<Shard> shards, ClassId first, ClassId second, float time, int seed)
        {
            if (time < 0) return;
            int a = (int)first, b = (int)second;
            float u = Mathf.Repeat(time,DuelLoop);
            float clash = Pulse(u,2.2f,2.37f,2.5f)*.35f-Pulse(u,2.42f,2.72f,3.2f)*.45f+Pulse(u,3.4f,3.57f,3.9f)*.25f;
            float moveA = Pulse(u,0,.17f,.5f)*.45f-Pulse(u,1.05f,1.5f,2.05f)*.35f+clash;
            float moveB = Pulse(u,1.1f,1.27f,1.65f)*.6f-Pulse(u,.17f,.45f,1f)*.55f+clash;
            float knock = Pulse(u,2.37f,2.55f,2.95f)*9;

            // First lands a blow, Second answers and First leaps clear, then they lock blades twice.
            var one = Step(actors[a],a,moveA,-knock);
            if (!Play(ref one,"Attack1",u,0,.36f) && !Play(ref one,"Jump1",u,1.02f,.6f) &&
                !Play(ref one,"Attack-1",u,2.2f,.36f) && !Play(ref one,"Attack1",u,3.4f,.36f))
                Return(ref one,u,1.65f,2.05f,2.8f,3.2f);
            one.Position.y = Arc(u,1.02f,.6f)*1.1f;
            actors[a] = one;

            var two = Step(actors[b],b,moveB,-knock-Pulse(u,.17f,.32f,.75f)*17);
            if (!Play(ref two,"Attack1",u,1.1f,.36f) && !Play(ref two,"Attack-1",u,2.2f,.36f) &&
                !Play(ref two,"Attack-1",u,3.4f,.36f))
                Return(ref two,u,.7f,1.05f,2.8f,3.2f);
            actors[b] = two;

            Swing(shards,actors[a],a,u,1);
            Swing(shards,actors[b],b,u-1.1f,1);
            Swing(shards,actors[a],a,u-2.2f,-1);
            Swing(shards,actors[b],b,u-2.2f,-1);
            Swing(shards,actors[a],a,u-3.4f,1);
            Swing(shards,actors[b],b,u-3.4f,-1);
            var middle = (Place(a)+Place(b))*.5f+Vector3.up*1.15f;
            Burst(shards,Place(b,.25f,1.15f),u-.17f,12,Accents[a],1.5f,seed);
            Burst(shards,middle,u-2.37f,18,Steel,2.1f,seed+1);
            Burst(shards,middle+Vector3.up*.25f,u-3.57f,12,Steel,1.5f,seed+2);
        }

        private static void Shoot(Actor[] actors, List<Shard> shards, ClassId from, ClassId to, float time, bool dodge)
        {
            if (time < 0) return;
            int a = (int)from, b = (int)to;
            float u = Mathf.Repeat(time,ShotLoop);
            var shooter = actors[a];
            if (from == ClassId.Ranger)
            {
                if (!Play(ref shooter,"Draw",u,0,Release)) Play(ref shooter,"Attack1",u,Release,.24f);
                shooter.Nocked = u < Release || u > 1.3f;
            }
            else Play(ref shooter,"Cast",u,0,.62f);
            shooter.Position = Place(a,Pulse(u,.2f,Release,.9f)*.18f,shooter.Position.y);
            actors[a] = shooter;

            Vector3 start = Place(a,.75f,1.35f), end = Place(b,dodge ? .1f : .35f,dodge ? .15f : 1.1f);
            float shot = (u-Release)/Flight;
            if (shot >= 0 && shot < 1) Missile(shards,a,start,end,shot);

            // The target's reaction can finish after this loop restarts, so it keeps its own clock.
            float landed = time-Release-Flight;
            if (landed < -.2f) return;
            float hit = Mathf.Repeat(landed+.2f,ShotLoop)-.2f;
            var target = actors[b];
            if (dodge)
            {
                // Hop toward the middle, so the flip stays on screen.
                if (Play(ref target,"Jump0",hit,-.2f,.6f))
                    target.Position = Place(b,Arc(hit,-.2f,.6f)*.4f,Arc(hit,-.2f,.6f)*1.2f);
            }
            else
            {
                float back = Pulse(hit,0,.2f,.75f);
                target.Position = Place(b,-back*.4f);
                target.Lean = -back*17;
            }
            actors[b] = target;
            Burst(shards,end,hit,16,Accents[a],1.7f,a+7);
        }

        private static Actor Step(Actor actor, int i, float forward, float lean)
        {
            actor.Position = Place(i,forward);
            actor.Lean = lean;
            return actor;
        }

        private static bool Play(ref Actor actor, string pose, float u, float start, float length)
        {
            if (u < start || u >= start+length) return false;
            actor.Pose = pose;
            actor.Progress = (u-start)/length;
            return true;
        }

        private static void Return(ref Actor actor, float u, float start, float end, float again, float last)
        {
            if ((u < start || u > end) && (u < again || u > last)) return;
            actor.Pose = "Run";
            actor.Progress = Mathf.Repeat(u*1.9f,1);
        }

        private static float Pulse(float u, float start, float peak, float end) =>
            u <= start || u >= end ? 0 : u < peak ? Mathf.SmoothStep(0,1,(u-start)/(peak-start)) : Mathf.SmoothStep(1,0,(u-peak)/(end-peak));

        private static float Arc(float u, float start, float length)
        {
            float t = (u-start)/length;
            return t <= 0 || t >= 1 ? 0 : 4*t*(1-t);
        }

        private static float Scatter(int seed) => Mathf.Repeat(Mathf.Sin(seed*12.9898f)*43758.547f,1);

        private static void Add(List<Shard> shards, Vector3 at, Vector3 along, float length, float width, Color color, float alpha)
        {
            if (alpha > .01f) shards.Add(new Shard { Position=at, Direction=along, Length=length, Width=width, Color=color, Alpha=alpha });
        }

        // A crescent that follows the weapon down across the body.
        private static void Swing(List<Shard> shards, Actor actor, int i, float u, int hand)
        {
            if (u < .04f || u > .42f) return;
            const int count = 11;
            float side = Marks[i].z;
            for (int k=0;k<count;k++)
            {
                float t = k/(count-1f), age = u-.06f-t*.13f;
                if (age < 0 || age > .16f) continue;
                float angle = Mathf.Lerp(1.9f,-.75f,t);
                var out_ = new Vector3(-side*Mathf.Cos(angle)*1.15f,Mathf.Sin(angle)*1.05f,hand*(.5f-t)*.7f+.35f);
                var along = new Vector3(side*Mathf.Sin(angle),Mathf.Cos(angle),0);
                float fade = 1-age/.16f, body = Mathf.Sin((t*.85f+.1f)*Mathf.PI);
                Add(shards,actor.Position+Vector3.up*1.05f+out_,along,.26f,.2f*body*fade,Accents[i],.8f*fade);
                Add(shards,actor.Position+Vector3.up*1.05f+out_,along,.22f,.07f*body*fade,Color.white,.9f*fade);
            }
        }

        private static void Missile(List<Shard> shards, int kind, Vector3 start, Vector3 end, float t)
        {
            var path = end-start;
            var color = Accents[kind];
            for (int k=6;k>=0;k--)
            {
                float s = t-k*.028f;
                if (s < 0) continue;
                var at = start+path*s+Vector3.up*(5.2f*s*(1-s));
                var along = path+Vector3.up*(5.2f*(1-2*s));
                if (k > 0)
                {
                    float thin = 1-k/7f;
                    Add(shards,at,along,.2f,(kind == (int)ClassId.Ranger ? .05f : .13f)*thin,color,.55f*thin);
                    continue;
                }
                if (kind == (int)ClassId.Ranger)
                {
                    Add(shards,at,along,.42f,.045f,new Color(.62f,.42f,.24f),1);
                    Add(shards,at+along.normalized*.38f,along,.15f,.1f,color,1);
                    continue;
                }
                bool ice = kind == (int)ClassId.Witch;
                Add(shards,at,along,ice ? .62f : .42f,ice ? .2f : .34f,color,.38f);
                Add(shards,at,along,ice ? .46f : .27f,ice ? .1f : .2f,Color.Lerp(color,Color.white,.55f),1);
            }
        }

        private static void Burst(List<Shard> shards, Vector3 at, float age, int count, Color color, float reach, int seed)
        {
            const float length = .42f;
            if (age < 0 || age >= length) return;
            float t = age/length, spread = 1-(1-t)*(1-t);
            float flash = 1-age/.13f;
            if (flash > 0 && !PersonalSettings.Current.reducedFlashing)
            {
                Add(shards,at,Vector3.up,.75f*flash+.1f,.17f*flash,Color.white,flash);
                Add(shards,at,Vector3.right,.75f*flash+.1f,.17f*flash,Color.white,flash);
            }
            for (int k=0;k<count;k++)
            {
                float angle = (k+Scatter(seed*31+k))*2*Mathf.PI/count;
                float speed = reach*(.45f+.55f*Scatter(seed*57+k));
                var out_ = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),(Scatter(seed*13+k)-.3f)*.8f);
                var drop = Vector3.down*(t*t*.5f);
                Add(shards,at+out_*(spread*speed)+drop,out_,.17f*(1-t)+.03f,.055f*(1-t)+.012f,
                    k%3 == 0 ? Color.Lerp(color,Color.white,.6f) : color,1-t*t);
            }
        }
    }
}
