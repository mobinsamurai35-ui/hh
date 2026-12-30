// The country, written small for the browser and for a printed map.
using System; using System.IO; using UnityEngine;
var o=args[0];Directory.CreateDirectory(o);var clock=System.Diagnostics.Stopwatch.StartNew();var g=Land.Make(2049);Console.WriteLine($"made in {clock.ElapsedMilliseconds} ms");
float lo=1e9f,hi=-1e9f;foreach(var h in g.Height){lo=MathF.Min(lo,h);hi=MathF.Max(hi,h);if(float.IsNaN(h))throw new Exception("nan");}Console.WriteLine($"heights {lo:0} .. {hi:0}");
int n=1024,s=2;using(var w=new BinaryWriter(File.Create(Path.Combine(o,"height.raw"))))for(int j=0;j<g.Count;j++)for(int i=0;i<g.Count;i++)w.Write((ushort)Math.Clamp((g.Height[j*g.Count+i]+60)*40,0,65535));
using(var w=new BinaryWriter(File.Create(Path.Combine(o,"mask.raw"))))for(int j=0;j<n;j++)for(int i=0;i<n;i++){int k=j*s*g.Count+i*s;byte B(float v)=>(byte)Math.Clamp(v*255,0,255);w.Write(B(g.Forest[k]));w.Write(B(g.Meadow[k]));w.Write(B(g.Dry[k]));w.Write(B(g.Paved[k]));}
using(var w=new BinaryWriter(File.Create(Path.Combine(o,"water.raw"))))for(int j=0;j<n;j++)for(int i=0;i<n;i++)w.Write((ushort)Math.Clamp((g.Water[j*s*g.Count+i*s]+60)*40,0,65535));
