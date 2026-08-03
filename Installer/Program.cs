/*
 * PcDynamicMusic installer
 *
 * SPDX-License-Identifier: LGPL-3.0-or-later
 */

using System.Text.Json;
using System.Text.Json.Nodes;

string gameRoot = args.Length > 0 ? Path.GetFullPath(args[0]) : FindGameRoot();
string lawnPath = Path.Combine(gameRoot, "Lawn.dll");
string depsPath = Path.Combine(gameRoot, "Lawn.deps.json");
string runtimeConfigPath = Path.Combine(gameRoot, "Lawn.runtimeconfig.json");
string lawnExePath = Path.Combine(gameRoot, "Lawn.exe");
string modPath = Path.Combine(gameRoot, "PcDynamicMusicMod.dll");
string sourceModPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "bin", "PcDynamicMusicMod.dll"));

if (!File.Exists(sourceModPath))
    throw new FileNotFoundException("Build PcDynamicMusicMod.dll before installing.", sourceModPath);

RestoreBackupIfPresent(lawnPath);
RestoreBackupIfPresent(depsPath);
RestoreBackupIfPresent(runtimeConfigPath);
RestoreBackupIfPresent(lawnExePath);

bool patchBundle = File.Exists(lawnExePath) && BundleEditor.IsBundle(lawnExePath);
if ((!File.Exists(lawnPath) || !File.Exists(depsPath) || !File.Exists(runtimeConfigPath)) && patchBundle)
    BundleEditor.ExtractEntries(lawnExePath, gameRoot, "Lawn.dll", "Lawn.deps.json", "Lawn.runtimeconfig.json");

if (!File.Exists(depsPath))
    throw new FileNotFoundException("Could not find Lawn.deps.json", depsPath);
if (!File.Exists(runtimeConfigPath))
    throw new FileNotFoundException("Could not find Lawn.runtimeconfig.json", runtimeConfigPath);

File.Copy(sourceModPath, modPath, overwrite: true);

string backupPath = lawnPath + ".pcdynamicmusic.bak";
if (File.Exists(lawnPath) && !File.Exists(backupPath))
    File.Copy(lawnPath, backupPath);

string depsBackupPath = depsPath + ".pcdynamicmusic.bak";
if (!File.Exists(depsBackupPath))
    File.Copy(depsPath, depsBackupPath);

string runtimeConfigBackupPath = runtimeConfigPath + ".pcdynamicmusic.bak";
if (!File.Exists(runtimeConfigBackupPath))
    File.Copy(runtimeConfigPath, runtimeConfigBackupPath);

string exeBackupPath = lawnExePath + ".pcdynamicmusic.bak";
if (patchBundle && !File.Exists(exeBackupPath))
    File.Copy(lawnExePath, exeBackupPath);

PatchDepsJson(depsPath);
PatchRuntimeConfigJson(runtimeConfigPath);

if (patchBundle)
{
    BundleEditor.ReplaceEntries(lawnExePath, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Lawn.deps.json"] = depsPath,
        ["Lawn.runtimeconfig.json"] = runtimeConfigPath
    });
}

Console.WriteLine("Installed PcDynamicMusicMod.");
if (File.Exists(backupPath))
    Console.WriteLine("Backup: " + backupPath);
Console.WriteLine("Deps backup: " + depsBackupPath);
Console.WriteLine("Runtime config backup: " + runtimeConfigBackupPath);
if (patchBundle)
    Console.WriteLine("Bundle backup: " + exeBackupPath);
Console.WriteLine("Runtime: " + modPath);

string FindGameRoot()
{
    return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
}

void RestoreBackupIfPresent(string path)
{
    string backup = path + ".pcdynamicmusic.bak";
    if (File.Exists(backup))
        File.Copy(backup, path, overwrite: true);
}

void PatchRuntimeConfigJson(string path)
{
    JsonObject root = JsonNode.Parse(File.ReadAllText(path))?.AsObject() ??
        throw new InvalidOperationException("Could not parse Lawn.runtimeconfig.json.");
    JsonObject runtimeOptions = RequireObject(root, "runtimeOptions", path);
    JsonObject configProperties = runtimeOptions["configProperties"] as JsonObject ?? new JsonObject();
    runtimeOptions["configProperties"] = configProperties;

    configProperties["STARTUP_HOOKS"] = MergeStartupHooks(configProperties["STARTUP_HOOKS"]?.GetValue<string>());
    File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
}

string MergeStartupHooks(string? value)
{
    string[] hooks = string.IsNullOrWhiteSpace(value)
        ? []
        : value.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    return hooks.Contains("PcDynamicMusicMod", StringComparer.Ordinal)
        ? string.Join(Path.PathSeparator, hooks)
        : string.Join(Path.PathSeparator, hooks.Append("PcDynamicMusicMod"));
}

void PatchDepsJson(string path)
{
    JsonObject root = JsonNode.Parse(File.ReadAllText(path))?.AsObject() ??
        throw new InvalidOperationException("Could not parse Lawn.deps.json.");
    JsonObject targets = RequireObject(root, "targets", path);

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

    JsonObject libraries = RequireObject(root, "libraries", path);
    libraries["PcDynamicMusicMod/0.0.0"] = new JsonObject
    {
        ["type"] = "project",
        ["serviceable"] = false,
        ["sha512"] = ""
    };
    File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
}

JsonObject RequireObject(JsonObject parent, string name, string path)
{
    return parent[name] as JsonObject ??
        throw new InvalidOperationException("Missing object '" + name + "' in " + path + ".");
}

internal sealed class BundleEditor
{
    private static readonly byte[] BundleSignature =
    [
        0x8B, 0x12, 0x02, 0xB9, 0x6A, 0x61, 0x20, 0x38,
        0x72, 0x7B, 0x93, 0x02, 0x14, 0xD7, 0xA0, 0x32,
        0x13, 0xF5, 0xB9, 0xE6, 0xEF, 0xAE, 0x33, 0x18,
        0xEE, 0x3B, 0x2D, 0xCE, 0x24, 0xB3, 0x6A, 0xAE
    ];

    public static bool IsBundle(string path)
    {
        return TryGetManifestOffset(path, out _);
    }

    public static void ExtractEntries(string bundlePath, string destination, params string[] relativePaths)
    {
        using FileStream stream = File.OpenRead(bundlePath);
        BundleManifest manifest = ReadManifest(stream, bundlePath);
        HashSet<string> wanted = new(relativePaths, StringComparer.OrdinalIgnoreCase);

        foreach (BundleEntry entry in manifest.Entries.Where(entry => wanted.Contains(entry.RelativePath)))
            ExtractEntry(stream, destination, entry, overwrite: true);
    }

    public static void ReplaceEntries(string bundlePath, IReadOnlyDictionary<string, string> replacements)
    {
        using FileStream stream = new(bundlePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        BundleManifest manifest = ReadManifest(stream, bundlePath);
        using BinaryWriter writer = new(stream, System.Text.Encoding.UTF8, leaveOpen: true);

        foreach ((string relativePath, string replacementPath) in replacements)
        {
            BundleEntry entry = manifest.Entries.Single(e => string.Equals(e.RelativePath, relativePath, StringComparison.OrdinalIgnoreCase));
            if (entry.CompressedSize != 0)
                throw new NotSupportedException("Compressed bundle entries are not supported: " + entry.RelativePath);

            FileInfo replacement = new(replacementPath);
            if (BundleEntryMatches(stream, entry, replacement))
                continue;

            long newOffset = stream.Length;
            stream.Position = stream.Length;
            using (FileStream input = File.OpenRead(replacementPath))
                input.CopyTo(stream);

            PatchInt64(stream, writer, entry.OffsetPosition, newOffset);
            PatchInt64(stream, writer, entry.SizePosition, replacement.Length);
            if (entry.CompressedSizePosition.HasValue)
                PatchInt64(stream, writer, entry.CompressedSizePosition.Value, 0);

            if (string.Equals(entry.RelativePath, "Lawn.deps.json", StringComparison.OrdinalIgnoreCase))
            {
                PatchInt64(stream, writer, manifest.DepsOffsetPosition, newOffset);
                PatchInt64(stream, writer, manifest.DepsSizePosition, replacement.Length);
            }
            else if (string.Equals(entry.RelativePath, "Lawn.runtimeconfig.json", StringComparison.OrdinalIgnoreCase))
            {
                PatchInt64(stream, writer, manifest.RuntimeConfigOffsetPosition, newOffset);
                PatchInt64(stream, writer, manifest.RuntimeConfigSizePosition, replacement.Length);
            }
        }
    }

    private static void ExtractEntry(FileStream stream, string destination, BundleEntry entry, bool overwrite)
    {
        if (entry.CompressedSize != 0)
            throw new NotSupportedException("Compressed bundle entries are not supported: " + entry.RelativePath);

        string target = Path.Combine(destination, entry.RelativePath);
        if (!overwrite && File.Exists(target))
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        long oldPosition = stream.Position;
        stream.Position = entry.Offset;
        using FileStream output = File.Create(target);
        CopyBytes(stream, output, entry.Size);
        stream.Position = oldPosition;
    }

    private static BundleManifest ReadManifest(FileStream stream, string path)
    {
        if (!TryGetManifestOffset(stream, out long manifestOffset))
            throw new InvalidOperationException("Could not find a .NET bundle manifest in " + path);

        using BinaryReader reader = new(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        stream.Position = manifestOffset;

        uint major = reader.ReadUInt32();
        _ = reader.ReadUInt32();
        int count = reader.ReadInt32();
        _ = reader.ReadString();

        long depsOffsetPosition = 0;
        long depsSizePosition = 0;
        long runtimeConfigOffsetPosition = 0;
        long runtimeConfigSizePosition = 0;

        if (major >= 2)
        {
            depsOffsetPosition = stream.Position;
            _ = reader.ReadInt64();
            depsSizePosition = stream.Position;
            _ = reader.ReadInt64();
            runtimeConfigOffsetPosition = stream.Position;
            _ = reader.ReadInt64();
            runtimeConfigSizePosition = stream.Position;
            _ = reader.ReadInt64();
            _ = reader.ReadUInt64();
        }

        List<BundleEntry> entries = [];
        for (int i = 0; i < count; i++)
        {
            long offsetPosition = stream.Position;
            long offset = reader.ReadInt64();
            long sizePosition = stream.Position;
            long size = reader.ReadInt64();
            long? compressedSizePosition = null;
            long compressedSize = 0;
            if (major >= 6)
            {
                compressedSizePosition = stream.Position;
                compressedSize = reader.ReadInt64();
            }

            _ = reader.ReadByte();
            string relativePath = reader.ReadString();
            entries.Add(new BundleEntry(relativePath, offset, size, compressedSize, offsetPosition, sizePosition, compressedSizePosition));
        }

        return new BundleManifest(depsOffsetPosition, depsSizePosition, runtimeConfigOffsetPosition, runtimeConfigSizePosition, entries);
    }

    private static bool TryGetManifestOffset(string path, out long manifestOffset)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return TryGetManifestOffset(stream, out manifestOffset);
    }

    private static bool TryGetManifestOffset(FileStream stream, out long manifestOffset)
    {
        long oldPosition = stream.Position;
        stream.Position = 0;
        byte[] bytes = new byte[stream.Length];
        int totalRead = 0;
        while (totalRead < bytes.Length)
        {
            int read = stream.Read(bytes, totalRead, bytes.Length - totalRead);
            if (read == 0)
                break;
            totalRead += read;
        }
        stream.Position = oldPosition;

        for (int i = 8; i <= bytes.Length - BundleSignature.Length; i++)
        {
            bool matched = true;
            for (int j = 0; j < BundleSignature.Length; j++)
            {
                if (bytes[i + j] != BundleSignature[j])
                {
                    matched = false;
                    break;
                }
            }

            if (!matched)
                continue;

            manifestOffset = BitConverter.ToInt64(bytes, i - 8);
            if (manifestOffset > 0 && manifestOffset < bytes.Length)
                return true;
        }

        manifestOffset = 0;
        return false;
    }

    private static bool BundleEntryMatches(FileStream stream, BundleEntry entry, FileInfo replacement)
    {
        if (entry.Size != replacement.Length)
            return false;

        stream.Position = entry.Offset;
        using FileStream input = File.OpenRead(replacement.FullName);
        byte[] left = new byte[128 * 1024];
        byte[] right = new byte[left.Length];
        long remaining = entry.Size;

        while (remaining > 0)
        {
            int expected = (int)Math.Min(left.Length, remaining);
            int leftRead = stream.Read(left, 0, expected);
            int rightRead = input.Read(right, 0, expected);
            if (leftRead != expected || rightRead != expected)
                return false;

            for (int i = 0; i < expected; i++)
            {
                if (left[i] != right[i])
                    return false;
            }

            remaining -= expected;
        }

        return true;
    }

    private static void PatchInt64(FileStream stream, BinaryWriter writer, long position, long value)
    {
        stream.Position = position;
        writer.Write(value);
        writer.Flush();
    }

    private static void CopyBytes(Stream input, Stream output, long bytes)
    {
        byte[] buffer = new byte[128 * 1024];
        while (bytes > 0)
        {
            int read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, bytes));
            if (read == 0)
                throw new EndOfStreamException();

            output.Write(buffer, 0, read);
            bytes -= read;
        }
    }

    private sealed record BundleManifest(
        long DepsOffsetPosition,
        long DepsSizePosition,
        long RuntimeConfigOffsetPosition,
        long RuntimeConfigSizePosition,
        List<BundleEntry> Entries);

    private sealed record BundleEntry(
        string RelativePath,
        long Offset,
        long Size,
        long CompressedSize,
        long OffsetPosition,
        long SizePosition,
        long? CompressedSizePosition);
}
