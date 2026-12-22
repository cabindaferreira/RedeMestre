using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using log4net;

namespace NETworkManager.Models.Inventory;

/// <summary>
///     Reads and writes the inventory file.
/// </summary>
public static class InventoryFile
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(InventoryFile));

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    ///     Loads the inventory. A damaged file is kept with the ending ".damaged-(time)" and an empty inventory is used.
    /// </summary>
    /// <param name="filePath">Path of the inventory file.</param>
    /// <param name="damagedFilePath">Path of the kept file if it was damaged, otherwise null.</param>
    /// <returns>Inventory, empty if there is no file.</returns>
    public static InventoryData Load(string filePath, out string damagedFilePath)
    {
        damagedFilePath = null;

        if (!File.Exists(filePath))
            return new InventoryData();

        try
        {
            var data = JsonSerializer.Deserialize<InventoryData>(File.ReadAllText(filePath), JsonOptions) ??
                       throw new JsonException("The inventory file is empty.");

            data.Devices ??= [];
            data.PatchPorts ??= [];
            data.DeviceKeys ??= [];

            return data;
        }
        catch (JsonException ex)
        {
            damagedFilePath = $"{filePath}.damaged-{DateTime.Now:yyyyMMddHHmmss}";

            Log.Error($"The inventory file is damaged, it is kept as: {damagedFilePath}", ex);

            File.Move(filePath, damagedFilePath, true);

            return new InventoryData();
        }
    }

    /// <summary>
    ///     Saves the inventory. Written to a temporary file first, so an interrupted write doesn't damage the inventory.
    /// </summary>
    public static void Save(string filePath, InventoryData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        var temporaryFilePath = filePath + ".tmp";

        File.WriteAllText(temporaryFilePath, JsonSerializer.Serialize(data, JsonOptions));
        File.Move(temporaryFilePath, filePath, true);
    }
}
