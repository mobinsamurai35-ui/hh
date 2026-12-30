using System; using System.Collections.Generic; using System.Text.Json;
namespace UnityEngine {
 public class Object { public static T FindAnyObjectByType<T>() where T:class => Reg.Get<T>(); public static void Destroy(Object o){} }
 public static class Reg { public static List<object> All=new(); public static T Get<T>() where T:class { foreach(var o in All) if(o is T t) return t; return null; } }
 public class Component:Object { Transform tr; public Transform transform{ get=>tr??=(this as Transform)??new Transform(); set=>tr=value; } public GameObject gameObject; public T GetComponent<T>()=>default; public T GetComponentInParent<T>()=>default; }
 public class MonoBehaviour:Component {}
 public class Transform:Component { public Vector3 position,forward,localPosition; public Quaternion localRotation; public void SetParent(Transform t,bool b){} }
 public class GameObject:Object { public Transform transform=new(); public GameObject(string n){} public void SetActive(bool b){} public T GetComponent<T>() where T:new()=>new T(); }
 public class Renderer { public Material sharedMaterial; } public class Material {}
 public class Collider:Component {}
 public struct Vector3 { public Vector3(float a,float b,float c){} public static Vector3 up,forward; public static Vector3 operator+(Vector3 a,Vector3 b)=>a; public static Vector3 operator*(Vector3 a,float b)=>a; }
 public struct Quaternion { public static Quaternion Euler(float a,float b,float c)=>default; }
 public struct Color { public Color(float a,float b,float c,float d=1){} public static Color red; }
 public static class Time { public static float time=1, timeScale=1; }
 public static class Physics { public static Collider[] OverlapSphere(Vector3 a,float r,int m)=>Array.Empty<Collider>(); }
 public static class Mathf { public static float Clamp01(float v)=>Math.Clamp(v,0,1); public static int Max(int a,int b)=>Math.Max(a,b); public static float Max(float a,float b)=>Math.Max(a,b); public static int Min(int a,int b)=>Math.Min(a,b); public static float Min(float a,float b)=>Math.Min(a,b); public static int Clamp(int v,int a,int b)=>Math.Clamp(v,a,b); public static float InverseLerp(float a,float b,float v)=>Clamp01((v-a)/(b-a)); }
 public static class JsonUtility { static JsonSerializerOptions o=new(){IncludeFields=true}; public static string ToJson(object x)=>JsonSerializer.Serialize(x,x.GetType(),o); public static T FromJson<T>(string s)=>JsonSerializer.Deserialize<T>(s,o); }
 public class DisallowMultipleComponent:Attribute {}
}
namespace UnityEngine.InputSystem { public class Key1{public bool wasPressedThisFrame;} public class Keyboard { public static Keyboard current; public Key1 zKey=new(); } }
public static class BeingSoul { public const int AwakeRank = 2; }
