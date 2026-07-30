/*
 * PcDynamicMusic installer
 *
 * SPDX-License-Identifier: LGPL-3.0-or-later
 */

using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Text.Json;
using System.Text.Json.Nodes;

string gameRoot = args.Length > 0 ? Path.GetFullPath(args[0]) : FindGameRoot();
string lawnPath = Path.Combine(gameRoot, "Lawn.dll");
string depsPath = Path.Combine(gameRoot, "Lawn.deps.json");
string modPath = Path.Combine(gameRoot, "PcDynamicMusicMod.dll");
string sourceModPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "bin", "PcDynamicMusicMod.dll"));

if (!File.Exists(lawnPath))
    throw new FileNotFoundException("Could not find Lawn.dll", lawnPath);
if (!File.Exists(depsPath))
    throw new FileNotFoundException("Could not find Lawn.deps.json", depsPath);
if (!File.Exists(sourceModPath))
    throw new FileNotFoundException("Build PcDynamicMusicMod.dll before installing.", sourceModPath);

File.Copy(sourceModPath, modPath, overwrite: true);

string backupPath = lawnPath + ".pcdynamicmusic.bak";
if (!File.Exists(backupPath))
    File.Copy(lawnPath, backupPath);
string depsBackupPath = depsPath + ".pcdynamicmusic.bak";
if (!File.Exists(depsBackupPath))
    File.Copy(depsPath, depsBackupPath);

var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(gameRoot);
var parameters = new ReaderParameters
{
    ReadWrite = true,
    AssemblyResolver = resolver
};

using AssemblyDefinition lawn = AssemblyDefinition.ReadAssembly(lawnPath, parameters);
AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(sourceModPath);
TypeDefinition entry = mod.MainModule.GetType("PcDynamicMusicMod.Entry")
    ?? throw new InvalidOperationException("PcDynamicMusicMod.Entry not found.");

ModuleDefinition module = lawn.MainModule;

MethodReference musicInit = Import(entry, "MusicInit", 1);
MethodReference playMusic = Import(entry, "PlayMusic", 2);
MethodReference stopAll = Import(entry, "StopAllMusic", 0);
MethodReference fadeOut = Import(entry, "FadeOut", 2);
MethodReference pause = Import(entry, "GameMusicPause", 2);
MethodReference update = Import(entry, "Update", 1);
MethodReference setVolume = Import(entry, "SetMusicVolume", 1);

PatchMusicInit(module, musicInit);
PatchPlayMusic(module, playMusic);
PatchStopAllMusic(module, stopAll);
PatchFadeOut(module, fadeOut);
PatchGameMusicPause(module, pause);
PatchBoardUpdate(module, update);
PatchSetMusicVolume(module, setVolume);

lawn.Write();
PatchDepsJson(depsPath);
Console.WriteLine("Installed PcDynamicMusicMod.");
Console.WriteLine("Backup: " + backupPath);
Console.WriteLine("Deps backup: " + depsBackupPath);
Console.WriteLine("Runtime: " + modPath);

string FindGameRoot()
{
    return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
}

MethodReference Import(TypeDefinition type, string name, int parameterCount)
{
    MethodDefinition method = type.Methods.Single(m => m.Name == name && m.Parameters.Count == parameterCount);
    return module.ImportReference(method);
}

TypeDefinition Type(ModuleDefinition module, string fullName)
{
    return module.GetType(fullName) ?? throw new InvalidOperationException("Missing type " + fullName);
}

MethodDefinition Method(TypeDefinition type, string name, int parameterCount)
{
    return type.Methods.Single(m => m.Name == name && m.Parameters.Count == parameterCount);
}

void PatchMusicInit(ModuleDefinition module, MethodReference callback)
{
    MethodDefinition method = Method(Type(module, "Lawn.Music"), "MusicInit", 0);
    if (AlreadyPatched(method, callback))
        return;

    foreach (Instruction ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray())
    {
        ILProcessor il = method.Body.GetILProcessor();
        il.InsertBefore(ret, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(ret, il.Create(OpCodes.Call, callback));
    }
}

void PatchPlayMusic(ModuleDefinition module, MethodReference callback)
{
    MethodDefinition method = Method(Type(module, "Lawn.Music"), "PlayMusic", 1);
    if (AlreadyPatched(method, callback))
        return;

    ILProcessor il = method.Body.GetILProcessor();
    Instruction first = method.Body.Instructions[0];
    Instruction continueOriginal = il.Create(OpCodes.Nop);
    il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
    il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
    il.InsertBefore(first, il.Create(OpCodes.Call, callback));
    il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, continueOriginal));
    il.InsertBefore(first, il.Create(OpCodes.Ret));
    il.InsertBefore(first, continueOriginal);
}

void PatchStopAllMusic(ModuleDefinition module, MethodReference callback)
{
    MethodDefinition method = Method(Type(module, "Lawn.Music"), "StopAllMusic", 0);
    if (AlreadyPatched(method, callback))
        return;

    ILProcessor il = method.Body.GetILProcessor();
    Instruction first = method.Body.Instructions[0];
    il.InsertBefore(first, il.Create(OpCodes.Call, callback));
}

void PatchFadeOut(ModuleDefinition module, MethodReference callback)
{
    MethodDefinition method = Method(Type(module, "Lawn.Music"), "FadeOut", 1);
    if (AlreadyPatched(method, callback))
        return;

    ILProcessor il = method.Body.GetILProcessor();
    Instruction first = method.Body.Instructions[0];
    il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
    il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
    il.InsertBefore(first, il.Create(OpCodes.Call, callback));
}

void PatchGameMusicPause(ModuleDefinition module, MethodReference callback)
{
    MethodDefinition method = Method(Type(module, "Lawn.Music"), "GameMusicPause", 1);
    if (AlreadyPatched(method, callback))
        return;

    ILProcessor il = method.Body.GetILProcessor();
    Instruction first = method.Body.Instructions[0];
    Instruction continueOriginal = il.Create(OpCodes.Nop);
    il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
    il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
    il.InsertBefore(first, il.Create(OpCodes.Call, callback));
    il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, continueOriginal));
    il.InsertBefore(first, il.Create(OpCodes.Ret));
    il.InsertBefore(first, continueOriginal);
}

void PatchBoardUpdate(ModuleDefinition module, MethodReference callback)
{
    MethodDefinition method = Method(Type(module, "Lawn.Board"), "Update", 0);
    if (AlreadyPatched(method, callback))
        return;

    foreach (Instruction ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray())
    {
        ILProcessor il = method.Body.GetILProcessor();
        il.InsertBefore(ret, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(ret, il.Create(OpCodes.Call, callback));
    }
}

void PatchSetMusicVolume(ModuleDefinition module, MethodReference callback)
{
    MethodDefinition method = Method(Type(module, "Lawn.LawnApp"), "SetMusicVolume", 1);
    if (AlreadyPatched(method, callback))
        return;

    foreach (Instruction ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray())
    {
        ILProcessor il = method.Body.GetILProcessor();
        il.InsertBefore(ret, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(ret, il.Create(OpCodes.Call, callback));
    }
}

bool AlreadyPatched(MethodDefinition method, MethodReference callback)
{
    return method.Body.Instructions.Any(i =>
        i.Operand is MethodReference mr &&
        mr.FullName == callback.FullName);
}

void PatchDepsJson(string path)
{
    JsonObject root = JsonNode.Parse(File.ReadAllText(path))?.AsObject()
        ?? throw new InvalidOperationException("Could not parse Lawn.deps.json.");

    JsonObject targets = RequireObject(root, "targets");
    foreach (KeyValuePair<string, JsonNode?> entry in targets.ToArray())
    {
        if (entry.Value is not JsonObject target)
            continue;

        JsonObject? lawnPackage = target
            .FirstOrDefault(package => package.Key.StartsWith("Lawn/", StringComparison.Ordinal))
            .Value as JsonObject;
        if (lawnPackage == null)
            continue;

        JsonObject dependencies = lawnPackage["dependencies"] as JsonObject ?? new JsonObject();
        lawnPackage["dependencies"] = dependencies;
        dependencies["PcDynamicMusicMod"] = "0.0.0";

        target["PcDynamicMusicMod/0.0.0"] = new JsonObject
        {
            ["runtime"] = new JsonObject
            {
                ["PcDynamicMusicMod.dll"] = new JsonObject()
            }
        };
    }

    JsonObject libraries = RequireObject(root, "libraries");
    libraries["PcDynamicMusicMod/0.0.0"] = new JsonObject
    {
        ["type"] = "project",
        ["serviceable"] = false,
        ["sha512"] = ""
    };

    File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
}

JsonObject RequireObject(JsonObject parent, string name)
{
    return parent[name] as JsonObject
        ?? throw new InvalidOperationException("Missing object '" + name + "' in Lawn.deps.json.");
}
