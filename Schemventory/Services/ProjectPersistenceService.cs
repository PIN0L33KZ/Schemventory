using Microsoft.Data.Sqlite;
using Schemventory.Data;
using Serilog;

namespace Schemventory.Services;

internal sealed class ProjectPersistenceService
{
    private const string LogContext = "(ProjectPersistenceService)";

    private const string ProjectCopySuffix = "Copy";

    private readonly DatabaseService _databaseService;
    private readonly ProjectService _projectService;
    private readonly ProjectMaterialService _projectMaterialService;
    private readonly ProjectFilterSettingsService _projectFilterSettingsService;

    public ProjectPersistenceService(DatabaseService databaseService)
    {
        _databaseService = databaseService;
        _projectService = new ProjectService(databaseService);
        _projectMaterialService = new ProjectMaterialService(databaseService);
        _projectFilterSettingsService = new ProjectFilterSettingsService(databaseService);
    }

    public void Create(Project project, IReadOnlyCollection<MaterialEntry> materials)
    {
        Log.Debug("{LogContext} Starting project creation transaction. ProjectId={ProjectId}, MaterialCount={MaterialCount}", LogContext, project.Id, materials.Count);

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        try
        {
            _projectService.Add(project, connection, transaction);
            _projectMaterialService.Replace(project.Id, materials, connection, transaction);

            transaction.Commit();

            Log.Debug("{LogContext} Project creation transaction committed. ProjectId={ProjectId}", LogContext, project.Id);
        }
        catch(Exception exception)
        {
            transaction.Rollback();
            Log.Error(exception, "{LogContext} Project creation transaction failed and was rolled back. ProjectId={ProjectId}", LogContext, project.Id);
            throw;
        }
    }

    public Project Duplicate(Guid sourceProjectId, bool includeProgress)
    {
        Log.Debug("{LogContext} Starting project duplication transaction. SourceProjectId={SourceProjectId}, IncludeProgress={IncludeProgress}", LogContext, sourceProjectId, includeProgress);

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        Project duplicate;

        try
        {
            string sourceName;
            string? schematicPath;

            using(SqliteCommand sourceCommand = connection.CreateCommand())
            {
                sourceCommand.Transaction = transaction;
                sourceCommand.CommandText = @"
                    SELECT Name, SchematicPath
                    FROM Projects
                    WHERE Id = $sourceProjectId COLLATE NOCASE;";
                sourceCommand.Parameters.Add("$sourceProjectId", SqliteType.Text).Value = sourceProjectId.ToString("D");

                using SqliteDataReader reader = sourceCommand.ExecuteReader();

                if(!reader.Read())
                    throw new InvalidOperationException($"Project '{sourceProjectId}' does not exist.");

                sourceName = reader.GetString(0);
                schematicPath = reader.IsDBNull(1) ? null : reader.GetString(1);
            }

            HashSet<string> existingNames = new(StringComparer.OrdinalIgnoreCase);

            using(SqliteCommand namesCommand = connection.CreateCommand())
            {
                namesCommand.Transaction = transaction;
                namesCommand.CommandText = "SELECT Name FROM Projects;";

                using SqliteDataReader reader = namesCommand.ExecuteReader();

                while(reader.Read())
                    _ = existingNames.Add(reader.GetString(0));
            }

            var name = $"{sourceName} ({ProjectCopySuffix})";
            var copyNumber = 2;

            while(existingNames.Contains(name))
                name = $"{sourceName} ({ProjectCopySuffix} {copyNumber++})";

            DateTime now = DateTime.UtcNow;

            duplicate = new Project
            {
                Id = Guid.NewGuid(),
                Name = name,
                SchematicPath = schematicPath,
                CreatedAtUtc = now,
                LastOpenedAtUtc = now,
                IsPinned = false
            };

            _projectService.Add(duplicate, connection, transaction);
            _projectMaterialService.Copy(sourceProjectId, duplicate.Id, includeProgress, connection, transaction);
            _projectFilterSettingsService.Copy(sourceProjectId, duplicate.Id, connection, transaction);

            transaction.Commit();
        }
        catch(Exception exception)
        {
            transaction.Rollback();
            Log.Error(exception, "{LogContext} Project duplication transaction failed and was rolled back. SourceProjectId={SourceProjectId}", LogContext, sourceProjectId);
            throw;
        }

        Log.Debug("{LogContext} Project duplication transaction committed. SourceProjectId={SourceProjectId}, DuplicateProjectId={DuplicateProjectId}", LogContext, sourceProjectId, duplicate.Id);

        return duplicate;
    }

    public void Update(Project project, IReadOnlyCollection<MaterialEntry>? materials = null)
    {
        Log.Debug("{LogContext} Starting project update transaction. ProjectId={ProjectId}, ReplaceMaterials={ReplaceMaterials}", LogContext, project.Id, materials is not null);

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        try
        {
            _projectService.Update(project, connection, transaction);

            if(materials is not null)
                _projectMaterialService.Replace(project.Id, materials, connection, transaction);

            transaction.Commit();

            Log.Debug("{LogContext} Project update transaction committed. ProjectId={ProjectId}", LogContext, project.Id);
        }
        catch(Exception exception)
        {
            transaction.Rollback();
            Log.Error(exception, "{LogContext} Project update transaction failed and was rolled back. ProjectId={ProjectId}", LogContext, project.Id);
            throw;
        }
    }
}
