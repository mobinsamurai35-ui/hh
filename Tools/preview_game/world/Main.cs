// The Gardens district as the game builds it, written small for the browser: near blocks in full, the rest as far shapes.
using UnityEngine; using System.IO; using System.Linq; using System.Collections.Generic; using System;
var out_=args[0]; Directory.CreateDirectory(out_);
var root=new GameObject("City"); var owned=new List<UnityEngine.Object>(); Material M(string n,Color c,float s,float g=0)=>Prims.NewLit(n,c,0.1f,s,g);
var city=new CityDistricts(root.transform,owned,7,M("Asphalt",new Color(.05f,.053f,.062f),.8f),M("Puddle",new Color(.02f,.025f,.03f),.98f),M("White",new Color(.75f,.75f,.72f),.6f),M("Yellow",new Color(.9f,.65f,.08f),.6f));
city.Build();
var heart=CityMap.ParkGreen; const float Near=118f,Far=340f;
var parts=new Dictionary<string,(Material m,List<Vector3> v,List<Vector2> uv,List<int> t)>();
void Take(Renderer r,string tag){var m=r.GetComponent<MeshFilter>().sharedMesh;var mt=r.sharedMaterial;var k=tag+mt.name;if(!parts.TryGetValue(k,out var p))parts[k]=p=(mt,new(),new(),new());int b=p.v.Count;p.v.AddRange(m.vertices);p.uv.AddRange(m.uv);foreach(var i in m.tris[0])p.t.Add(b+i);}
var inBlocks=new HashSet<Renderer>();
foreach(var g in GameObject.all.Select(x=>x.GetComponent<LODGroup>()).Where(l=>l!=null)){foreach(var l in g.lods)foreach(var r in l.r)inBlocks.Add(r);}
int near=0,far=0;
for(int row=0;row<10;row++)for(int col=0;col<10;col++){if(CityMap.DistrictOf(col,row)==CityDistrict.Core)continue;var a=CityMap.Block(col,row);var c=new Vector3(a.center.x,0,a.center.y);float d=MathF.Sqrt((c.x-heart.x)*(c.x-heart.x)+(c.z-heart.z)*(c.z-heart.z));
 var go=GameObject.all.First(x=>x.name.StartsWith($"Block {col},{row} "));var l=go.GetComponent<LODGroup>();if(d<Near){near++;foreach(var r in l.lods[0].r)Take(r,"n:");}else if(d<Far&&c.z>-40){far++;foreach(var r in l.lods[1].r)Take(r,"f:");}}
foreach(var g in GameObject.all){var f=g.GetComponent<MeshFilter>();var r=g.GetComponent<MeshRenderer>();if(f==null||r==null||inBlocks.Contains(r))continue;Take(r,g.name.Contains("Horizon")||(g.transform.parent!=null&&false)?"h:":"w:");}
Console.WriteLine($"near={near} far={far}");
using(var w=new BinaryWriter(File.Create(Path.Combine(out_,"world.bin")))){var keep=parts.ToList();w.Write(keep.Count);
 foreach(var (k,p) in keep){float mx=p.v.Max(v=>MathF.Max(MathF.Abs(v.x),MathF.Max(MathF.Abs(v.y),MathF.Abs(v.z)))),um=p.uv.Count==0?1:p.uv.Max(v=>MathF.Max(MathF.Abs(v.x),MathF.Abs(v.y)));
  // Points that share place, normal side and picture become one, triangles that lie outside the walk are dropped.
  var map=new Dictionary<(short,short,short,short,short),int>();var vs=new List<(short,short,short,short,short)>();var ix=new List<int>();float s=32000f/mx,q=32000f/MathF.Max(um,.001f);
  for(int i=0;i<p.t.Count;i+=3){var A=p.v[p.t[i]];if(k[0]=='w'&&(A.x<-420||A.x>420||A.z<-120||A.z>470))continue;for(int j=0;j<3;j++){int n=p.t[i+j];var v=p.v[n];var u=p.uv[n];var key=((short)(v.x*s),(short)(v.y*s),(short)(v.z*s),(short)(u.x*q),(short)(u.y*q));if(!map.TryGetValue(key,out int at)){at=vs.Count;map[key]=at;vs.Add(key);}ix.Add(at);}}
  w.Write(k);w.Write(s);w.Write(q);w.Write(vs.Count);foreach(var v in vs){w.Write(v.Item1);w.Write(v.Item2);w.Write(v.Item3);}foreach(var v in vs){w.Write(v.Item4);w.Write(v.Item5);}w.Write(ix.Count);foreach(var i in ix)w.Write(i);
  Console.WriteLine($"{k,-26} tris {ix.Count/3,8} verts {vs.Count,8} reach {mx:0} uv {um:0.0}");}}
var F=System.Globalization.CultureInfo.InvariantCulture;string N(float v)=>v.ToString("0.##",F);
var probe=new CityDistricts(new GameObject("x").transform,new List<UnityEngine.Object>(),7,M("a",Color.white,0),M("b",Color.white,0),M("c",Color.white,0),M("d",Color.white,0));var walls=new List<string>();
for(int r=0;r<10;r++)for(int c=0;c<10;c++)if(CityMap.DistrictOf(c,r)!=CityDistrict.Core){foreach(var b in probe.Plan(c,r).Solids){if((b.Center-heart).magnitude>190||b.Center.y+b.Size.y/2<.45f||b.Center.y-b.Size.y/2>2.2f)continue;walls.Add($"[{N(b.Center.x)},{N(b.Center.z)},{N(b.Size.x/2)},{N(b.Size.z/2)},{N(b.Yaw)},{N(b.Center.y+b.Size.y/2)}]");}}
var mats=parts.Values.Select(p=>p.m).Distinct().ToList();string Tx(Material q,string k){var t=q.GetTexture(k);if(t==null)return "null";var sc=q.scales.GetValueOrDefault(k,new Vector2(1,1));return FormattableString.Invariant($"{{\"f\":\"{t.name}\",\"x\":{sc.x},\"y\":{sc.y}}}");}
File.WriteAllText(Path.Combine(out_,"world.json"),"{\"walls\":["+string.Join(",",walls)+"],\n\"lamps\":["+string.Join(",",city.Lamps.Where(l=>(l-heart).magnitude<200).Select(l=>$"[{N(l.x)},{N(l.y)},{N(l.z)}]"))+"],\n\"mats\":["+string.Join(",\n",mats.Select(m=>FormattableString.Invariant($"{{\"n\":\"{m.name}\",\"c\":[{m.color.linear.r:0.####},{m.color.linear.g:0.####},{m.color.linear.b:0.####}],\"g\":{m.glow},\"m\":{m.metal},\"s\":{m.smooth},\"base\":{Tx(m,"_BaseMap")},\"glow\":{Tx(m,"_EmissionMap")},\"bump\":{Tx(m,"_BumpMap")},\"wall\":{Tx(m,"_DetailAlbedoMap")}}}")))+"]}");
foreach(var t in mats.SelectMany(q=>q.maps.Values).OfType<Texture2D>().Where(t=>t.px!=null).Distinct())File.WriteAllBytes(Path.Combine(out_,$"{t.name}.rgba"),t.px.SelectMany(p=>new[]{p.r,p.g,p.b,p.a}).ToArray());
foreach(var st in new[]{0,1}){var x=PalaceMesh.Build(st==1);using var q=new BinaryWriter(File.Create(Path.Combine(out_,$"palace{st}.bin")));float mx=600,s=32000f/mx;var map=new Dictionary<(short,short,short,sbyte,sbyte,sbyte,byte,byte,byte,byte),int>();var vs=new List<(short,short,short,sbyte,sbyte,sbyte,byte,byte,byte,byte)>();var ix=new List<int>();
 foreach(var i in x.tris[0]){var v=x.vertices[i];var n=x.normals[i];var c=x.colors[i];byte B(float f)=>(byte)Math.Clamp(f*255,0,255);var key=((short)(v.x*s),(short)(v.y*s),(short)(v.z*s),(sbyte)(n.x*127),(sbyte)(n.y*127),(sbyte)(n.z*127),B(c.r),B(c.g),B(c.b),B(c.a));if(!map.TryGetValue(key,out int at)){at=vs.Count;map[key]=at;vs.Add(key);}ix.Add(at);}
 q.Write(s);q.Write(vs.Count);foreach(var v in vs){q.Write(v.Item1);q.Write(v.Item2);q.Write(v.Item3);}foreach(var v in vs){q.Write(v.Item4);q.Write(v.Item5);q.Write(v.Item6);q.Write((sbyte)0);}foreach(var v in vs){q.Write(v.Item7);q.Write(v.Item8);q.Write(v.Item9);q.Write(v.Item10);}q.Write(ix.Count);foreach(var t in ix)q.Write(t);Console.WriteLine($"palace {st} verts {vs.Count} tris {ix.Count/3} brightest colour {x.colors.Max(c=>MathF.Max(c.r,MathF.Max(c.g,c.b))):0.00}");}
{var hm=PalaceMesh.Heights(PalaceMesh.Build(false),256,out var hr);using var hq=new BinaryWriter(File.Create(Path.Combine(out_,"palace_h.bin")));foreach(var v in hm)hq.Write((ushort)Math.Clamp((v+20)*100,0,65535));Console.WriteLine($"heights rect={hr.x} {hr.y} {hr.z}");}
