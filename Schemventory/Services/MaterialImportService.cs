using Schemventory.Data;
using Schemventory.Interfaces;
using Serilog;

namespace Schemventory.Services;

public sealed class MaterialImportService
{
    private const string LogContext = "(MaterialImportService)";

    private const string LitematicExtension = ".litematic";
    private const string SpongeSchematicExtension = ".schem";

    private readonly SchematicReaderService _schematicReaderService;
    private readonly MaterialListService _materialListService;

    public MaterialImportService()
    {
        BlockStateParser blockStateParser = new();
        MaterialResolver materialResolver = new();

        ISchematicReader[] readers =
        [
            new LitematicReader(),
            new SpongeSchematicReader(blockStateParser)
        ];

        _schematicReaderService = new SchematicReaderService(readers);
        _materialListService = new MaterialListService(materialResolver);
    }

    internal static bool IsSupportedSchematicFilePath(string filePath)
    {
        if(string.IsNullOrWhiteSpace(filePath) || !Path.IsPathFullyQualified(filePath))
            return false;

        var extension = Path.GetExtension(filePath);

        return extension.Equals(LitematicExtension, StringComparison.OrdinalIgnoreCase) || extension.Equals(SpongeSchematicExtension, StringComparison.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<MaterialEntry> ReadMaterialLists(IReadOnlyCollection<string> filePaths)
    {
        ArgumentNullException.ThrowIfNull(filePaths);

        if(filePaths.Count == 0)
            throw new ArgumentException("No schematic files were selected.", nameof(filePaths));

        if(!filePaths.All(IsSupportedSchematicFilePath))
            throw new NotSupportedException("Only Litematica and Sponge schematic files are supported.");

        var paths = filePaths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        foreach(var filePath in paths)
        {
            if(!File.Exists(filePath))
                throw new FileNotFoundException($"Schematic file does not exist or is inaccessible: {filePath}", filePath);
        }

        Dictionary<string, MaterialEntry> materials = new(StringComparer.Ordinal);

        foreach(var filePath in paths)
        {
            try
            {
                foreach(MaterialEntry material in ReadMaterialList(filePath))
                {
                    ArgumentException.ThrowIfNullOrWhiteSpace(material.Id);

                    if(material.BlocksTotal <= 0)
                        throw new InvalidDataException($"Invalid material amount for '{material.Id}'.");

                    if(materials.TryGetValue(material.Id, out MaterialEntry? existingMaterial))
                        existingMaterial.BlocksTotal = checked(existingMaterial.BlocksTotal + material.BlocksTotal);
                    else
                        materials.Add(material.Id, new MaterialEntry { Id = material.Id, BlocksTotal = material.BlocksTotal, MaxStackSize = material.MaxStackSize });
                }
            }
            catch(Exception exception)
            {
                Log.Error(exception, "{LogContext} Schematic import failed. Path={Path}", LogContext, filePath);
                throw new InvalidDataException($"Could not import '{Path.GetFileName(filePath)}'.\n\n{exception.Message}", exception);
            }
        }

        Log.Information("{LogContext} Combined schematic material list generated. FileCount={FileCount}, MaterialCount={MaterialCount}", LogContext, paths.Length, materials.Count);

        return materials.Values.ToArray();
    }

    public IReadOnlyCollection<MaterialEntry> ReadMaterialList(string filePath)
    {
        Log.Debug("{LogContext} Reading schematic material list. Path={Path}", LogContext, filePath);

        try
        {
            SchematicData schematicData = _schematicReaderService.Read(filePath);
            IReadOnlyCollection<MaterialEntry> materials = _materialListService.CreateMaterialList(schematicData);

            Log.Debug("{LogContext} Material list generated. Format={Format}, MaterialCount={MaterialCount}", LogContext, schematicData.Format, materials.Count);

            return materials;
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to generate material list. Path={Path}", LogContext, filePath);
            throw;
        }
    }
}