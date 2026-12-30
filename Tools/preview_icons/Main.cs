// Paints every icon to one raw sheet: dotnet run --project Tools/preview_icons -- OUT.rgba
using System; using System.IO; using System.Linq; using UnityEngine;
namespace UnityEngine {
  public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
  public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } public static Vector2 one => new Vector2(1, 1); public static Vector2 operator *(Vector2 a, float b) => new Vector2(a.x * b, a.y * b); }
  public struct Rect { public Rect(float a, float b, float c, float d) { } }
  public static class Mathf { public const float PI = MathF.PI, Deg2Rad = PI / 180, Rad2Deg = 180 / PI; public static float Sqrt(float v) => MathF.Sqrt(v); public static float Abs(float v) => MathF.Abs(v); public static float Min(float a, float b) => MathF.Min(a, b); public static float Max(float a, float b) => MathF.Max(a, b); public static float Clamp01(float v) => Math.Clamp(v, 0f, 1f); public static float Sin(float v) => MathF.Sin(v); public static float Cos(float v) => MathF.Cos(v); public static float Atan2(float a, float b) => MathF.Atan2(a, b); public static float Pow(float a, float b) => MathF.Pow(a, b); public static float DeltaAngle(float a, float b) { float d = ((b - a) % 360 + 360) % 360; return d > 180 ? d - 360 : d; } }
  public enum TextureFormat { RGBA32 } public enum TextureWrapMode { Clamp } public enum FilterMode { Trilinear } public enum HideFlags { HideAndDontSave } public enum SpriteMeshType { FullRect } public enum RuntimeInitializeLoadType { SubsystemRegistration }
  public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
  public class Texture2D { public Texture2D(int w, int h, TextureFormat f, bool m) { } public TextureWrapMode wrapMode; public FilterMode filterMode; public HideFlags hideFlags; public void SetPixels32(Color32[] p) { } public void Apply(bool m) { } }
  public class Sprite { public HideFlags hideFlags; public static Sprite Create(Texture2D t, Rect r, Vector2 p, float u, uint e, SpriteMeshType m) => new Sprite(); }
}
static class Program { static void Main(string[] a) { using var f = new BinaryWriter(File.Create(a[0])); foreach (string id in UIIcons.All) { foreach (Color32 c in UIIcons.Paint(id, 128)) { f.Write(c.r); f.Write(c.g); f.Write(c.b); f.Write(c.a); } } Console.WriteLine(string.Join(" ", UIIcons.All)); } }
