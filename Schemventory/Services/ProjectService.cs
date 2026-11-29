using Microsoft.Data.Sqlite;
using Schemventory.Data;
using Serilog;

namespace Schemventory.Services;

internal class ProjectService
{
    private const string LogContext = "(ProjectService)";

    private readonly DatabaseService _databaseService;

    public ProjectService(DatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    internal void Add(Project project, SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = @"
        INSERT INTO Projects
        (
            Id,
            Name,
            SchematicPath,
            CreatedAtUtc,
            LastOpenedAtUtc,
            IsPinned
        )
        VALUES
        (
            $id,
            $name,
            $schematicPath,
            $createdAtUtc,
            $lastOpenedAtUtc,
            $isPinned
        );";

        SqliteParameter idParameter = command.Parameters.Add("$id", SqliteType.Text);
        idParameter.Value = project.Id.ToString("D");

        SqliteParameter schematicPathParameter = command.Parameters.Add("$schematicPath", SqliteType.Text);
        schematicPathParameter.Value = (object?)project.SchematicPath ?? DBNull.Value;

        _ = command.Parameters.AddWithValue("$name", project.Name);
        _ = command.Parameters.AddWithValue("$createdAtUtc", project.CreatedAtUtc.ToString("O"));
        _ = command.Parameters.AddWithValue("$lastOpenedAtUtc", project.LastOpenedAtUtc.ToString("O"));
        _ = command.Parameters.AddWithValue("$isPinned", project.IsPinned ? 1 : 0);

        _ = command.ExecuteNonQuery();

        Log.Debug("{LogContext} Project added. ProjectId={ProjectId}, Name={ProjectName}", LogContext, project.Id, project.Name);
    }

    internal void Update(Project project, SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = @"
        UPDATE Projects
        SET
            Name = $name,
            SchematicPath = $schematicPath,
            LastOpenedAtUtc = $lastOpenedAtUtc
        WHERE Id = $id COLLATE NOCASE;";

        SqliteParameter idParameter = command.Parameters.Add("$id", SqliteType.Text);
        idParameter.Value = project.Id.ToString("D");

        SqliteParameter schematicPathParameter = command.Parameters.Add("$schematicPath", SqliteType.Text);
        schematicPathParameter.Value = (object?)project.SchematicPath ?? DBNull.Value;

        _ = command.Parameters.AddWithValue("$name", project.Name);
        _ = command.Parameters.AddWithValue("$lastOpenedAtUtc", project.LastOpenedAtUtc.ToString("O"));

        var affectedRows = command.ExecuteNonQuery();

        if(affectedRows == 0)
        {
            Log.Warning("{LogContext} Project update failed because the project does not exist. ProjectId={ProjectId}", LogContext, project.Id);
            throw new InvalidOperationException($"Project '{project.Id}' does not exist.");
        }

        Log.Debug("{LogContext} Project updated. ProjectId={ProjectId}, Name={ProjectName}", LogContext, project.Id, project.Name);
    }

    public void UpdateLastOpened(Guid projectId)
    {
        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
        UPDATE Projects
        SET LastOpenedAtUtc = $lastOpenedAtUtc
        WHERE Id = $id COLLATE NOCASE;";

        _ = command.Parameters.AddWithValue("$lastOpenedAtUtc", DateTime.UtcNow.ToString("O"));

        SqliteParameter idParameter = command.Parameters.Add("$id", SqliteType.Text);
        idParameter.Value = projectId.ToString("D");

        var affectedRows = command.ExecuteNonQuery();

        if(affectedRows == 0)
            throw new InvalidOperationException($"Project '{projectId}' does not exist.");
    }

    public void SetPinned(Guid projectId, bool isPinned)
    {
        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
        UPDATE Projects
        SET IsPinned = $isPinned
        WHERE Id = $id COLLATE NOCASE;";

        _ = command.Parameters.AddWithValue("$isPinned", isPinned ? 1 : 0);

        SqliteParameter idParameter = command.Parameters.Add("$id", SqliteType.Text);
        idParameter.Value = projectId.ToString("D");

        var affectedRows = command.ExecuteNonQuery();

        if(affectedRows == 0)
        {
            Log.Warning("{LogContext} Project pin update failed because the project does not exist. ProjectId={ProjectId}", LogContext, projectId);
            throw new InvalidOperationException($"Project '{projectId}' does not exist.");
        }

        Log.Information("{LogContext} Project pin state updated. ProjectId={ProjectId}, IsPinned={IsPinned}", LogContext, projectId, isPinned);
    }

    public void Delete(Guid projectId)
    {
        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
            DELETE FROM Projects
            WHERE Id = $id COLLATE NOCASE;";

        SqliteParameter idParameter = command.Parameters.Add("$id", SqliteType.Text);
        idParameter.Value = projectId.ToString("D");

        var affectedRows = command.ExecuteNonQuery();

        if(affectedRows == 0)
        {
            Log.Warning("{LogContext} Project deletion failed because the project does not exist. ProjectId={ProjectId}", LogContext, projectId);
            throw new InvalidOperationException($"Project '{projectId}' does not exist.");
        }

        Log.Debug("{LogContext} Project deleted. ProjectId={ProjectId}", LogContext, projectId);
    }

    public IReadOnlyCollection<Project> GetAll()
    {
        List<Project> projects = [];

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
            SELECT
                Id,
                Name,
                SchematicPath,
                CreatedAtUtc,
                LastOpenedAtUtc,
                IsPinned
            FROM Projects
            ORDER BY IsPinned DESC, LastOpenedAtUtc DESC;";

        using SqliteDataReader reader = command.ExecuteReader();

        while(reader.Read())
        {
            Project project = new()
            {
                Id = reader.GetGuid(0),
                Name = reader.GetString(1),
                SchematicPath = reader.IsDBNull(2) ? null : reader.GetString(2),
                CreatedAtUtc = reader.GetDateTime(3),
                LastOpenedAtUtc = reader.GetDateTime(4),
                IsPinned = reader.GetInt32(5) != 0
            };

            projects.Add(project);
        }

        Log.Debug("{LogContext} Projects loaded. Count={Count}", LogContext, projects.Count);

        return projects;
    }
}
