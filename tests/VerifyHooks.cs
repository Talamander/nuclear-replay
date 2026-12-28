// Offline structural checks against installed metadata. This does not run Harmony or Unity.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mono.Cecil;

string project = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
string game = args.Length > 1 ? args[1] : "/mnt/games/SteamLibrary/steamapps/common/Nuclear Option";
using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(game, "NuclearOption_Data/Managed/Assembly-CSharp.dll"));
using var plugin = AssemblyDefinition.ReadAssembly(Path.Combine(project, "dist/NuclearReplay.dll"));
var hooks = plugin.MainModule.GetType("NuclearReplay.Hooks");
int checkedBindings = 0;
foreach (string line in File.ReadLines(Path.Combine(project, "src/Hooks.cs")))
{
    var match = Regex.Match(line, "Patch\\(\"([^\"]+)\", typeof\\(([^)]+)\\), \"([^\"]+)\"(.*)");
    if (!match.Success) continue;
    string label = match.Groups[1].Value;
    string type = match.Groups[2].Value;
    string name = match.Groups[3].Value;
    TypeDefinition ResolveType(string qualified)
    {
        var names = qualified.Split('.');
        var resolved = assembly.MainModule.Types.Single(t => t.Name == names[0]);
        foreach (string nested in names.Skip(1)) resolved = resolved.NestedTypes.Single(t => t.Name == nested);
        return resolved;
    }
    var candidates = ResolveType(type).Methods.Where(m => m.Name == name || name.StartsWith("UserCode_") && m.Name.StartsWith(name + "_"));
    if (name == "SpawnMissile")
        candidates = candidates.Where(m => m.Parameters[0].ParameterType.Name == (label == "launch_definition" ? "MissileDefinition" : "GameObject"));
    if (name == "ReportKilled") candidates = candidates.Where(m => m.Parameters.Count == 1);
    var original = candidates.Single();
    if (!original.HasBody || original.RVA == 0) throw new Exception("Missing IL body: " + original.FullName);
    foreach (Match callback in Regex.Matches(match.Groups[4].Value, "\"([A-Za-z]+(?:Prefix|Postfix|Finalizer))\""))
    {
        var hook = hooks.Methods.Single(m => m.Name == callback.Groups[1].Value);
        if (hook.ReturnType.FullName != "System.Void") throw new Exception("Observation hook could suppress game behavior: " + hook.Name);
        foreach (var parameter in hook.Parameters)
        {
            string expected;
            if (parameter.Name == "__state") continue;
            if (parameter.Name == "__instance") expected = original.DeclaringType.FullName;
            else if (parameter.Name == "__result") expected = original.ReturnType.FullName;
            else expected = original.Parameters.Single(p => p.Name == parameter.Name).ParameterType.FullName;
            if (parameter.ParameterType.IsByReference || parameter.ParameterType.FullName != expected)
                throw new Exception($"Hook parameter mismatch or mutable game parameter: {hook.Name}.{parameter.Name}: {expected}");
        }
    }
    checkedBindings++;
}
if (checkedBindings < 19) throw new Exception("Expected at least 19 parsed bindings; got " + checkedBindings);
Console.WriteLine($"PASS: {checkedBindings} installed-assembly bindings have IL bodies and matching observer callback parameters. Harmony execution remains untested.");
