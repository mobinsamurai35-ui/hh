// Renders every sound to WAV and measures it: level, clipping, seam of the loops, time to make.
using UnityEngine;
var out_=args.Length>0?args[0]:"wav"; Directory.CreateDirectory(out_); bool ok=true;
foreach(var name in SoundForge.Names.SelectMany(k=>Enumerable.Range(0,SoundForge.Takes(k)).Select(i=>i==0?k:k+"#"+i))){var w=System.Diagnostics.Stopwatch.StartNew(); var s=SoundForge.Make(name); w.Stop();
 int n=s.Left.Length; double rms=0,top=0; bool bad=false; foreach(var v in s.Left){rms+=v*v; top=Math.Max(top,Math.Abs(v)); bad|=float.IsNaN(v)||float.IsInfinity(v);} rms=Math.Sqrt(rms/n);
 double seam=Math.Abs(s.Left[0]-s.Left[n-1]), dc=s.Left.Average(); if(bad||top>1||rms<.002) ok=false;
 Console.WriteLine($"{name,-14}{n/(double)SoundForge.Rate,6:0.00}s peak {top:0.00} level {20*Math.Log10(rms),6:0.0} dB  dc {dc,7:0.000}  seam {(s.Loops?seam:0):0.000}  made in {w.ElapsedMilliseconds,5} ms{(bad?"  BROKEN":"")}");
 using var f=new BinaryWriter(File.Create(Path.Combine(out_,name+".wav"))); int ch=s.Right!=null?2:1; f.Write("RIFF"u8); f.Write(36+n*ch*2); f.Write("WAVEfmt "u8); f.Write(16); f.Write((short)1); f.Write((short)ch); f.Write(SoundForge.Rate); f.Write(SoundForge.Rate*ch*2); f.Write((short)(ch*2)); f.Write((short)16); f.Write("data"u8); f.Write(n*ch*2);
 for(int i=0;i<n;i++){f.Write((short)(s.Left[i]*32767)); if(ch==2) f.Write((short)(s.Right[i]*32767));}}
foreach(var hz in new[]{73.4f,146.83f,293.66f,440f,587.33f,880f}){var x=new float[SoundForge.Rate*2]; SoundForge.Pluck(x,0,hz,1,.6f,3,new SoundForge.Dice(3)); int from=6000,span=9000; double best=-1,at=0; for(double lag=SoundForge.Rate/hz*.94;lag<SoundForge.Rate/hz*1.06;lag+=.02){double sum=0; for(int i=from;i<from+span;i++){double q=i+lag*8; int k=(int)q; double f=q-k; sum+=x[i]*(x[k]*(1-f)+x[k+1]*f);} if(sum>best){best=sum;at=lag;}} double cents=1200*Math.Log2(SoundForge.Rate/at/hz); if(Math.Abs(cents)>8) ok=false; Console.WriteLine($"string {hz,7:0.0} Hz is {cents,6:0.0} cents off");}
Console.WriteLine(ok?"ALL SOUND":"SOMETHING IS WRONG");
namespace UnityEngine{public class AudioClip{public static AudioClip Create(string n,int l,int c,int f,bool s)=>null; public bool SetData(float[] d,int o)=>true;}}
