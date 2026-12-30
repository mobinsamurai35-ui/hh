using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.CSharp;
// Type-checks the game's scripts against Unity's published C# reference source. Errors inside the reference are ignored.
var mine=args[0]; var defs=(args.Length>1?args[1]:"").Split(',',StringSplitOptions.RemoveEmptyEntries);
var opt=new CSharpParseOptions(LanguageVersion.Preview).WithPreprocessorSymbols(new[]{"UNITY_EDITOR","ENABLE_INPUT_SYSTEM","ENABLE_VR","UNITY_INPUT_SYSTEM_ENABLE_UI","PACKAGE_UITOOLKIT","UNITY_2019_1_OR_NEWER","UNITY_2021_1_OR_NEWER","UNITY_2022_1_OR_NEWER","UNITY_2023_1_OR_NEWER","UNITY_6000_0_OR_NEWER","UNITY_6000_3_OR_NEWER","UNITY_6000_4_OR_NEWER","UNITY_7000_0_OR_NEWER"}.Concat(defs));
string R=(Environment.GetEnvironmentVariable("UNITY_REF")??"/home/claude/ref").TrimEnd((char)47)+"/";
var dirs=new[]{R+"cs/Runtime",R+"cs/Modules",R+"cs/Editor/Mono",R+"cs/Editor/Modules",R+"cs/artifacts/generated",R+"ugui/com.unity.ugui/Runtime",R+"gfx/Packages/com.unity.render-pipelines.universal/Runtime",R+"gfx/Packages/com.unity.render-pipelines.core/Runtime",R+"is/Packages/com.unity.inputsystem/InputSystem"};
var files=dirs.SelectMany(d=>Directory.EnumerateFiles(d,"*.cs",SearchOption.AllDirectories)).Where(f=>!f.Contains("/Tests/")&&!f.Contains("~/")).ToList();
var ours=Directory.EnumerateFiles(mine,"*.cs",SearchOption.AllDirectories).ToList();
var trees=files.Concat(ours).AsParallel().Select(f=>CSharpSyntaxTree.ParseText(File.ReadAllText(f),opt,f)).ToList();
var refs=Directory.EnumerateFiles(Directory.GetDirectories("/usr/lib/dotnet/packs/Microsoft.NETCore.App.Ref")[0]+"/ref/net10.0","*.dll").Select(f=>MetadataReference.CreateFromFile(f));
var c=CSharpCompilation.Create("x",trees,refs,new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,allowUnsafe:true));
int e=0,w=0; var set=ours.ToHashSet();
foreach(var t in trees.Where(t=>set.Contains(t.FilePath))){ foreach(var d in c.GetSemanticModel(t).GetDiagnostics().Concat(t.GetDiagnostics()).Distinct()){ if(d.Severity<DiagnosticSeverity.Warning)continue; if(d.Id is "CS0436" or "CS0649" or "CS0414" or "CS8632")continue; if(d.Severity==DiagnosticSeverity.Error)e++;else w++; Console.WriteLine(d);} }
Console.WriteLine($"files={ours.Count} errors={e} warnings={w}  reference files={files.Count}");
