using System; using System.Linq; using System.Reflection; using UnityEngine;
public class DamageInfo { public float Damage,PoiseDamage,Knockback; public bool IsHeavy; public Transform Source; }
public interface ISlowable { void ApplySlow(float a,float b); }
public static class CombatVfx { public static void Ripple(Vector3 a,float b,float c,Color d,float e){} }
public static class CombatVfxKit { public static void Slam(Vector3 a,float b,Color c){} }
public static class CombatUtility { public static int EnemyMask()=>1; public static void Shake(float a,float b){} public static int DamageArea(Vector3 a,float r,int m,int o,DamageInfo i,Transform t,object f,Vector3 d,float h)=>0; }
public static class Prims { public static GameObject Part(Transform p,string s,Vector3 a,Vector3 b,Color c)=>new GameObject(s); public static Material Mat(Color c,float g)=>null; }
public class LevelSystem:MonoBehaviour { public int Money=100000, Level=1; public bool TrySpend(int a){ if(a>Money) return false; Money-=a; return true;} public void AddHope(int h){} }
public class Form { public string id="flicker"; }
public class GuestManager:MonoBehaviour { public bool IsTransformed; public Form CurrentForm=new(); public System.Collections.Generic.HashSet<string> Un=new(); public bool UnlockForm(string i)=>Un.Add(i); public void AddEnergy(float a){} }
public class ActionPlayerController:MonoBehaviour { public event Action<Transform,DamageInfo> HitLanded; public event Action Parried,BlowDodged; public event Action<float> ComboFinished; public Func<bool> CheatDeath; public bool InputBlocked,CanUseAbility=true; public Transform VisualRoot=new(); public float Healed, HealthNormalized=1; public int Swings; public BodyMods M; public void Heal(float h)=>Healed+=h; public void SetBody(StyleInfo s,BodyMods m,int n){Swings=n;M=m;} public void Hit(bool h)=>HitLanded?.Invoke(new Transform(),new DamageInfo{IsHeavy=h}); public void Parry()=>Parried?.Invoke(); }
class P { static int bad; static void Is(bool ok,string what){ if(!ok) bad++; Console.WriteLine((ok?"ok    ":"FAIL  ")+what);} 
 static void Call(object o,string m)=>o.GetType().GetMethod(m,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,null);
 static float Dps(StyleInfo s,BodySystem b,int n){ var mm=b.Mods; float d=0,t=0; var x=new StrikeData(0,0,0,0,0,0,0,0,false); for(int i=0;i<n;i++){ x.Fill(s.Combo[i],mm.AttackSpeed,mm.Melee,mm.HeavyDamage,mm.Poise,mm.Reach); d+=x.Damage; t+=x.Startup+x.Active+x.Recovery*(i==n-1?1f:.3f);} return d/t; }
 static void Main(){ var lv=new LevelSystem(); var f=new GuestManager(); var pl=new ActionPlayerController(); var m=new MassProgression(); var b=new BodySystem(); Reg.All.AddRange(new object[]{lv,f,pl,m,b});
  Call(m,"Awake"); Call(m,"Update"); Call(b,"Awake"); Call(b,"Update");
  Is(f.Un.SetEquals(new[]{"flicker"}),"only Flicker is awake at the start");
  Is(!m.Bind("tollwarden"),"Tollwarden cannot be bound at depth 0");
  string msg; Is(!b.Buy("second_voice",out msg),"deep graft refused at depth 0: "+msg);
  Is(!b.Buy("basalt_skin",out msg),"graft refused without Mass: "+msg);
  int before=pl.Swings; for(int i=0;i<259;i++) pl.Hit(false); Is(pl.Swings==before,"no finisher below mastery 3"); pl.Hit(false); Is(pl.Swings==before+1&&b.Mastery(StyleId.Brawler)==3,"mastery 3 adds the finisher"); int days=0; while(m.Depth<6){ m.OnEnemyDefeated("Latch Raider"); days++; } Console.WriteLine($"      raiders alone to the last depth: {days}");
  Is(MassProgression.Beings.All(x=>x.Depth<=m.Depth),"every being can hear at the last depth");
  int cost=MassProgression.Beings.Sum(x=>x.Cost)+BodySystem.Grafts.Sum(x=>x.Mass); Console.WriteLine($"      Mass to bind and buy everything: {cost}");
  m.AddMass(20000); foreach(var x in MassProgression.Beings) if(!m.IsBound(x.Id)&&!m.Bind(x.Id)) Is(false,"bind "+x.Id); Is(f.Un.Count==8,"all eight beings unlock");
  int over=0; foreach(var g in BodySystem.Grafts){ b.Buy(g.Id,out msg); if(!b.Owns(g.Id)) Is(false,"buy "+g.Id); if(b.Strain>b.StrainLimit+4) over++; }
  Is(over==0,"Strain never passes limit + 4"); Is(Enum.GetValues<GraftSlot>().All(s=>BodySystem.Grafts.Count(g=>g.Slot==s&&b.IsInstalled(g.Id))<=1),"one graft per slot at most");
  Is(BodySystem.Grafts.Select(g=>g.Id).Distinct().Count()==BodySystem.Grafts.Length,"graft ids unique, "+BodySystem.Grafts.Length+" grafts");
  foreach(var g in BodySystem.Grafts) b.Remove(g.Id); Is(b.Strain==0&&b.Overload==0,"removing everything returns Strain to 0");
   Is(b.Mods.Has(BodyPerk.Shockwave),"mastery 6 gives Brawler its perk");
  b.SetStyle(StyleId.Edge); Is(!b.Mods.Has(BodyPerk.Shockwave),"the perk stays with its style"); b.Install("mirror_nerve",out msg); pl.Parry(); Is(b.BlowMultiplier==2f,"riposte doubles"); pl.Hit(false); Is(b.BlowMultiplier==1f,"riposte is used once");
  b.Install("spare_heart",out msg); Is(pl.CheatDeath(),"spare heart saves once"); Is(!pl.CheatDeath(),"and not twice in a row"); Time.time+=121; Is(pl.CheatDeath(),"and again after two minutes");
  f.IsTransformed=true; f.CurrentForm.id="tollwarden"; for(int i=0;i<1100;i++) pl.Hit(false); Is(m.CanAwaken("tollwarden"),"trust 5 lets a being awaken"); Is(m.Rank("orrery")==0,"trust stays with the being that fought");
  m.OfferCore(400,"Gardens"); int t=m.Trust("orrery"), g0=m.Mass; m.ResolveCore(false); Is(m.Trust("orrery")==t+120&&m.Mass==g0+100,"giving a core back: trust and a quarter of the Mass"); m.ResolveCore(true); Is(m.Kept==0,"a core is chosen only once");
  var md=m.Capture(); var bd=b.Capture(); var s1=JsonUtility.ToJson(md)+JsonUtility.ToJson(bd); m.Restore(md); b.Restore(bd); Is(s1==JsonUtility.ToJson(m.Capture())+JsonUtility.ToJson(b.Capture()),"save and load give the same state"); m.Restore(null); b.Restore(null); Is(m.Depth==0&&b.Strain==0,"a missing save starts clean");

  // ---- tree, vows, hunters, districts
  m.Restore(null); b.Restore(null); f.IsTransformed=false; lv.Money=100000;
  Is(TechTree.Nodes.Length==35&&TechTree.Nodes.Select(n=>n.Id).Distinct().Count()==35,"35 tree steps, all different");
  bool order=true; for(int br=0;br<7;br++) for(int ti=1;ti<=5;ti++) order&=TechTree.At(br,ti).Branch==br&&TechTree.At(br,ti).Tier==ti; Is(order,"every step sits in its own place");
  Is(!b.TakeNode(TechTree.At(1,1),out msg),"first step refused with nothing: "+msg);
  m.AddMass(99999); m.AddSeals(500); Is(!b.TakeNode(TechTree.At(1,2),out msg),"skipping a step refused: "+msg); Is(!b.TakeNode(TechTree.At(1,1),out msg),"Mass cannot buy mastery: "+msg);
  foreach(var st in FightStyles.All){ b.SetStyle(st.Id); b.Practise(5000); } int took=0; foreach(var n in TechTree.Nodes) if(b.TakeNode(n,out msg)) took++; Is(took==35,"all 35 can be taken in the end");
  int tm=TechTree.Nodes.Sum(n=>n.Mass), ts=TechTree.Nodes.Sum(n=>n.Seals); Is(m.Seals==500-ts,"seals are paid"); Console.WriteLine($"      whole tree: {tm} Mass and {ts} Seals");
  b.SetStyle(StyleId.Edge); Is(b.Title=="Sword Saint","title at the end of the Ronin road: "+b.Title); Is(b.Mods.Has(BodyPerk.FourSigns)&&b.Mods.Has(BodyPerk.EmptySheath)&&b.Mods.Has(BodyPerk.Afterimage),"last steps work in every style"); Is(b.Mods.SignPower<1.4f,"earlier Shinobi steps do not leak into Ronin");
  foreach(var x in MassProgression.Beings) m.Bind(x.Id);
  bool any=true; foreach(var st in FightStyles.All){ b.SetStyle(st.Id); foreach(var x in MassProgression.Beings){ b.ToggleVow(x.Id); any&=b.IsVowed(st.Id,x.Id); } any&=b.Vowed(st.Id).Count==b.Mods.VowSlots; } Is(any,"any style can vow to any being, up to its slots");
  b.SetStyle(StyleId.Edge); float d0=m.DamageMultiplier("flicker"); b.ToggleVow("flicker"); Is(m.DamageMultiplier("flicker")>d0,"a vow makes the being stronger"); b.SetStyle(StyleId.Swift); Is(!b.IsVowed(StyleId.Swift,"flicker")&&System.Math.Abs(m.DamageMultiplier("flicker")-d0)<.001f,"only while that style is worn");
  b.SetStyle(StyleId.Edge); Is(SummonX.Guests(b,m)[0]==b.Vowed(StyleId.Edge)[0],"called beings: the vowed one comes first"); int n1=SummonX.Guests(b,m).Count; b.SetStyle(StyleId.Choir); Console.WriteLine($"      beings called with a full tree: Ronin {n1}, Summoner {SummonX.Guests(b,m).Count}");
  Is(new[]{0,149,150,450,1100,2400}.Select(HuntX.WeightOf).SequenceEqual(new[]{0,0,1,2,3,4}),"weight steps"); Is(m.Mass>0,"wallet still counted");
  float SealsPerHour(int wt)=>60f/(HuntX.MinutesToFind(wt)+.25f)*HuntX.Party(wt).Sum(r=>r==2?3:r==1?2:1); for(int q=1;q<5;q++) Console.WriteLine($"      weight {q}: hunters every {HuntX.MinutesToFind(q):0.0} min, {SealsPerHour(q):0} Seals an hour, all {ts-12} in {(ts-12)/SealsPerHour(q):0.0} h");
  m.Restore(null); m.OfferCore(260,"Gardens"); m.ResolveCore(true); Is(!m.IsFreed("Gardens")&&m.Owed("Gardens")==260&&m.Mass==260,"kept core: district stays grey and is owed 260"); Is(m.LeansToThrone,"leans to the throne"); string fr=null; m.Freed+=x=>fr=x; Is(m.Repay("Gardens")&&fr=="Gardens"&&m.IsFreed("Gardens")&&m.Owed("Gardens")==0&&m.Mass==0,"paying it back later frees the district"); Is(!m.LeansToThrone&&!m.Repay("Gardens"),"and changes the ending, once");
  var c1=m.Capture(); m.Restore(c1); Is(m.IsFreed("Gardens"),"freed districts are saved");
  // strongest and weakest melee damage per second
  Console.WriteLine("\nstyle        start dmg/s   finished dmg/s"); foreach(var st in FightStyles.All){ m.Restore(null); b.Restore(null); b.SetStyle(st.Id); float A()=>Dps(st,b,b.Mastery(st.Id)>=3?st.Combo.Length:st.Combo.Length-1); float s0=A(); m.AddMass(99999); m.AddSeals(500); foreach(var q in FightStyles.All){b.SetStyle(q.Id); b.Practise(5000);} foreach(var n in TechTree.Nodes) b.TakeNode(n,out _); b.SetStyle(st.Id); foreach(var g in BodySystem.Grafts.OrderByDescending(g=>g.Style==st.Id)) if(b.In(g.Slot)==null) b.Buy(g.Id,out _); Console.WriteLine($"{st.Name,-12} {s0,8:0.0} {A(),14:0.0}   x{A()/s0:0.0}"); }
  Console.WriteLine("\nstyle      swings  dmg/s  poise/s  opening swing (s)"); foreach(var s in FightStyles.All){ int n=s.Combo.Length; float d=0,p=0,tt=0; var mm=new BodyMods(); s.Apply(mm); for(int i=0;i<n;i++){ var a=s.Combo[i]; d+=a.Damage*mm.Melee; p+=a.Poise*mm.Poise; tt+=a.Startup+a.Active+a.Recovery*(i==n-1?1f:.3f);} Console.WriteLine($"{s.Name,-10} {n,5} {d/tt,8:0.0} {p/tt,8:0.0} {s.Combo[0].Startup,12:0.00}"); }
  Console.WriteLine(bad==0?"\nALL PASSED":"\nFAILED "+bad); } }
