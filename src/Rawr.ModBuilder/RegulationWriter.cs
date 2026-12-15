using System.Globalization;
using System.Runtime.InteropServices;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Runs;
using SoulsFormats;

namespace Rawr.ModBuilder;

public sealed class RegulationWriter : IRegulationWriter
{
    static RegulationWriter()
    {
        if (!OperatingSystem.IsWindows()) return;
        NativeLibrary.SetDllImportResolver(typeof(ZstdNet.Compressor).Assembly, (name, _, _) =>
        {
            if (!string.Equals(name, "libzstd", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(name, "libzstd.dll", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;

            // Single-file apps extract native libraries separately from AppContext.BaseDirectory.
            var nativeDirectories = AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") as string ?? "";
            var architecture = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
            foreach (var directory in nativeDirectories.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                         .Append(AppContext.BaseDirectory))
            {
                var path = Path.Combine(directory, architecture, "libzstd.dll");
                if (File.Exists(path)) return NativeLibrary.Load(path);
            }
            return IntPtr.Zero; // Use normal runtime probing for a root-level DLL.
        });
    }

    public void Write(string baseline, string output, RunSnapshot run)
    {
        var grant = StartingItemPreparation.From(run);
        string sourceTable = run.Item.Kind switch
        {
            ChallengeItemKind.Weapon => "EquipParamWeapon",
            ChallengeItemKind.AshOfWar => "EquipParamGem",
            _ => "EquipParamGoods",
        };
        if (!run.Item.Key.Value.StartsWith(sourceTable + ":", StringComparison.Ordinal))
            throw new InvalidOperationException("Development fixture selections cannot be prepared. Use a production catalog selection.");
        if (Path.GetFullPath(baseline).Equals(Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Preparation cannot overwrite the baseline.");
        BND4 binder = SFUtil.DecryptERRegulation(baseline);
        var lotFile = Find(binder, "ItemLotParam_map");
        var lots = Read(lotFile, "ItemLotParam");
        var lot = lots[grant.ItemLotRowId] ?? throw new InvalidOperationException("The baseline is missing ItemLotParam_map row 8000.");
        int category = grant.AwardParam switch { "EquipParamGoods" => 1, "EquipParamWeapon" => 2, "EquipParamGem" => 5, "EquipParamCustomWeapon" => 6, _ => throw new InvalidOperationException() };
        var changes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (int slot = 1; slot <= 8; slot++)
        {
            string suffix = slot.ToString("00", CultureInfo.InvariantCulture);
            lot["lotItemId" + suffix].Value = slot == 1 ? grant.AwardItemId : 0;
            lot["lotItemCategory" + suffix].Value = slot == 1 ? category : 0;
            lot["lotItemBasePoint" + suffix].Value = slot == 1 ? 1000 : 0;
            lot["lotItemNum" + suffix].Value = slot == 1 ? 1 : 0;
            lot["enableLuck" + suffix].Value = 0;
            lot["cumulateLotPoint" + suffix].Value = 0;
        }
        changes[lotFile.Name] = lots.Write();
        if (grant.BaseWeaponId is { } weaponId)
        {
            var file = Find(binder, "EquipParamCustomWeapon");
            var custom = Read(file, "EquipParamCustomWeapon");
            var row = custom[StartingItemPreparation.CustomWeaponRowId]
                ?? throw new InvalidOperationException("The baseline is missing EquipParamCustomWeapon row 3008000.");
            row["baseWepId"].Value = weaponId;
            row["gemId"].Value = grant.GemId!.Value;
            changes[file.Name] = custom.Write();
        }
        foreach (var file in binder.Files) if (changes.TryGetValue(file.Name, out var bytes)) file.Bytes = bytes;
        SFUtil.EncryptERRegulation(output, binder);
        var reopened = SFUtil.DecryptERRegulation(output);
        if (reopened.Files.Count != binder.Files.Count || binder.Files.Any(file =>
            !reopened.Files.Single(x => x.Name == file.Name).Bytes.Span.SequenceEqual(file.Bytes.Span)))
            throw new InvalidOperationException("Prepared regulation did not pass read-back verification.");
    }

    internal static PARAM Read(BinderFile file, string definition)
    {
        var param = PARAM.Read(file.Bytes);
        var def = PARAMDEF.XmlDeserialize(Path.Combine(AppContext.BaseDirectory, "Resources", "ParamDefs", definition + ".xml"));
        if (!param.ApplyParamdefCarefully(def)) throw new InvalidOperationException($"The baseline does not match the {definition} definition.");
        return param;
    }

    internal static BinderFile Find(BND4 binder, string name) => binder.Files.Single(file => Path.GetFileNameWithoutExtension(file.Name.Replace('\\', '/')) == name);
}
