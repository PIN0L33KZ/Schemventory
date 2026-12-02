using Microsoft.Data.Sqlite;
using Schemventory.Data;
using Serilog;

namespace Schemventory.Services;

public class ProjectMaterialService
{
    private const string LogContext = "(ProjectMaterialService)";
    private readonly DatabaseService _databaseService;

    public ProjectMaterialService(DatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    public IReadOnlyCollection<ProjectMaterial> GetByProjectId(Guid projectId)
    {
        List<ProjectMaterial> materials = [];
        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
            SELECT ProjectId, ItemId, RequiredAmount, CollectedAmount, State, ReplacementItemId, SortOrder
            FROM ProjectMaterials
            WHERE ProjectId = $projectId COLLATE NOCASE
            ORDER BY RequiredAmount DESC, ItemId;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");

        using SqliteDataReader reader = command.ExecuteReader();

        while(reader.Read())
        {
            materials.Add(new ProjectMaterial
            {
                ProjectId = reader.GetGuid(0),
                ItemId = reader.GetString(1),
                RequiredAmount = reader.GetInt64(2),
                CollectedAmount = reader.GetInt64(3),
                State = (ProjectMaterialState)reader.GetInt32(4),
                ReplacementItemId = reader.IsDBNull(5) ? null : reader.GetString(5),
                SortOrder = reader.IsDBNull(6) ? null : reader.GetInt32(6)
            });
        }

        Log.Debug("{LogContext} Project materials loaded. ProjectId={ProjectId}, Count={Count}", LogContext, projectId, materials.Count);
        return materials;
    }

    public void Add(Guid projectId, string itemId, long requiredAmount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);

        if(requiredAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(requiredAmount));

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
            INSERT INTO ProjectMaterials
            (
                ProjectId, ItemId, RequiredAmount, CollectedAmount, State, ReplacementItemId
            )
            VALUES
            (
                $projectId, $itemId, $requiredAmount, 0, $missingState, NULL
            )
            ON CONFLICT(ProjectId, ItemId)
            DO UPDATE SET
                RequiredAmount = ProjectMaterials.RequiredAmount + excluded.RequiredAmount,
                State = CASE
                    WHEN ProjectMaterials.CollectedAmount >= ProjectMaterials.RequiredAmount + excluded.RequiredAmount THEN $collectedState
                    WHEN ProjectMaterials.ReplacementItemId IS NOT NULL THEN $replacedState
                    ELSE $missingState
                END;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
        _ = command.Parameters.AddWithValue("$itemId", itemId);
        _ = command.Parameters.AddWithValue("$requiredAmount", requiredAmount);
        _ = command.Parameters.AddWithValue("$missingState", (int)ProjectMaterialState.Missing);
        _ = command.Parameters.AddWithValue("$replacedState", (int)ProjectMaterialState.Replaced);
        _ = command.Parameters.AddWithValue("$collectedState", (int)ProjectMaterialState.Collected);

        _ = command.ExecuteNonQuery();

        Log.Debug("{LogContext} Material added manually. ProjectId={ProjectId}, ItemId={ItemId}, RequiredAmount={RequiredAmount}", LogContext, projectId, itemId, requiredAmount);
    }

    public void Add(Guid projectId, IReadOnlyCollection<MaterialEntry> materials)
    {
        ArgumentNullException.ThrowIfNull(materials);

        if(materials.Count == 0)
            return;

        foreach(MaterialEntry material in materials)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(material.Id);

            if(material.BlocksTotal <= 0)
                throw new ArgumentOutOfRangeException(nameof(materials), "Imported material amounts must be positive.");
        }

        var importedAmount = materials.Sum(x => x.BlocksTotal);

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = @"
            SELECT COALESCE(SUM(RequiredAmount), 0)
            FROM ProjectMaterials
            WHERE ProjectId = $projectId COLLATE NOCASE;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");

        var existingAmount = Convert.ToInt64(command.ExecuteScalar());
        _ = checked(existingAmount + importedAmount);

        command.CommandText = @"
            INSERT INTO ProjectMaterials
            (
                ProjectId, ItemId, RequiredAmount, CollectedAmount, State, ReplacementItemId
            )
            VALUES
            (
                $projectId, $itemId, $requiredAmount, 0, $missingState, NULL
            )
            ON CONFLICT(ProjectId, ItemId)
            DO UPDATE SET
                RequiredAmount = ProjectMaterials.RequiredAmount + excluded.RequiredAmount,
                State = CASE
                    WHEN ProjectMaterials.State = $ignoredState THEN $ignoredState
                    WHEN ProjectMaterials.CollectedAmount >= ProjectMaterials.RequiredAmount + excluded.RequiredAmount THEN $collectedState
                    WHEN ProjectMaterials.ReplacementItemId IS NOT NULL THEN $replacedState
                    ELSE $missingState
                END
            WHERE ProjectMaterials.RequiredAmount <= $maximumAmount - excluded.RequiredAmount;";

        _ = command.Parameters.AddWithValue("$missingState", (int)ProjectMaterialState.Missing);
        _ = command.Parameters.AddWithValue("$replacedState", (int)ProjectMaterialState.Replaced);
        _ = command.Parameters.AddWithValue("$collectedState", (int)ProjectMaterialState.Collected);
        _ = command.Parameters.AddWithValue("$ignoredState", (int)ProjectMaterialState.Ignored);
        _ = command.Parameters.AddWithValue("$maximumAmount", long.MaxValue);

        SqliteParameter itemIdParameter = command.Parameters.Add("$itemId", SqliteType.Text);
        SqliteParameter requiredAmountParameter = command.Parameters.Add("$requiredAmount", SqliteType.Integer);

        foreach(MaterialEntry material in materials)
        {
            itemIdParameter.Value = material.Id;
            requiredAmountParameter.Value = material.BlocksTotal;

            if(command.ExecuteNonQuery() != 1)
                throw new OverflowException($"The required amount for '{material.Id}' exceeds the supported range.");
        }

        transaction.Commit();

        Log.Information("{LogContext} Imported materials added. ProjectId={ProjectId}, MaterialCount={MaterialCount}, RequiredAmount={RequiredAmount}", LogContext, projectId, materials.Count, importedAmount);
    }

    public void SaveOpenMaterialOrder(Guid projectId, IReadOnlyList<string> itemIds)
    {
        ArgumentNullException.ThrowIfNull(itemIds);

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = @"
            UPDATE ProjectMaterials
            SET SortOrder = $sortOrder
            WHERE ProjectId = $projectId COLLATE NOCASE
            AND ItemId = $itemId
            AND State IN ($missingState, $replacedState);";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
        _ = command.Parameters.AddWithValue("$missingState", (int)ProjectMaterialState.Missing);
        _ = command.Parameters.AddWithValue("$replacedState", (int)ProjectMaterialState.Replaced);

        SqliteParameter itemIdParameter = command.Parameters.Add("$itemId", SqliteType.Text);
        SqliteParameter sortOrderParameter = command.Parameters.Add("$sortOrder", SqliteType.Integer);

        for(var index = 0; index < itemIds.Count; index++)
        {
            itemIdParameter.Value = itemIds[index];
            sortOrderParameter.Value = index;

            EnsureMaterialUpdated(command.ExecuteNonQuery(), projectId, itemIds[index]);
        }

        transaction.Commit();

        Log.Debug("{LogContext} Open material order saved. ProjectId={ProjectId}, Count={Count}", LogContext, projectId, itemIds.Count);
    }

    internal void Replace(Guid projectId, IReadOnlyCollection<MaterialEntry> materials, SqliteConnection connection, SqliteTransaction transaction)
    {
        Log.Debug("{LogContext} Replacing project material set. ProjectId={ProjectId}, MaterialCount={MaterialCount}", LogContext, projectId, materials.Count);

        Dictionary<string, ExistingMaterialState> existingStates = GetExistingStates(connection, transaction, projectId);

        using(SqliteCommand deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = "DELETE FROM ProjectMaterials WHERE ProjectId = $projectId COLLATE NOCASE;";
            deleteCommand.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
            _ = deleteCommand.ExecuteNonQuery();
        }

        using SqliteCommand insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;

        insertCommand.CommandText = @"
            INSERT INTO ProjectMaterials
            (
                ProjectId, ItemId, RequiredAmount, CollectedAmount, State, ReplacementItemId, SortOrder
            )
            VALUES
            (
                $projectId, $itemId, $requiredAmount, $collectedAmount, $state, $replacementItemId, $sortOrder
            );";

        SqliteParameter projectIdParameter = insertCommand.Parameters.Add("$projectId", SqliteType.Text);
        SqliteParameter itemIdParameter = insertCommand.Parameters.Add("$itemId", SqliteType.Text);
        SqliteParameter requiredAmountParameter = insertCommand.Parameters.Add("$requiredAmount", SqliteType.Integer);
        SqliteParameter collectedAmountParameter = insertCommand.Parameters.Add("$collectedAmount", SqliteType.Integer);
        SqliteParameter stateParameter = insertCommand.Parameters.Add("$state", SqliteType.Integer);
        SqliteParameter replacementItemIdParameter = insertCommand.Parameters.Add("$replacementItemId", SqliteType.Text);
        SqliteParameter sortOrderParameter = insertCommand.Parameters.Add("$sortOrder", SqliteType.Integer);

        projectIdParameter.Value = projectId.ToString("D");

        foreach(MaterialEntry material in materials)
        {
            ExistingMaterialState? existingState = existingStates.TryGetValue(material.Id, out ExistingMaterialState? value)
                ? value
                : null;

            var collectedAmount = Math.Min(existingState?.CollectedAmount ?? 0, material.BlocksTotal);
            var replacementItemId = existingState?.ReplacementItemId;

            ProjectMaterialState state;

            if(existingState?.State == ProjectMaterialState.Ignored)
            {
                state = ProjectMaterialState.Ignored;
                collectedAmount = 0;
                replacementItemId = null;
            }
            else
            {
                state = collectedAmount >= material.BlocksTotal
                    ? ProjectMaterialState.Collected
                    : !string.IsNullOrWhiteSpace(replacementItemId) ? ProjectMaterialState.Replaced : ProjectMaterialState.Missing;
            }

            itemIdParameter.Value = material.Id;
            requiredAmountParameter.Value = material.BlocksTotal;
            collectedAmountParameter.Value = collectedAmount;
            stateParameter.Value = (int)state;
            replacementItemIdParameter.Value = (object?)replacementItemId ?? DBNull.Value;
            sortOrderParameter.Value = (object?)existingState?.SortOrder ?? DBNull.Value;

            _ = insertCommand.ExecuteNonQuery();
        }

        Log.Debug("{LogContext} Project material set replaced. ProjectId={ProjectId}, MaterialCount={MaterialCount}", LogContext, projectId, materials.Count);
    }

    public void Remove(Guid projectId, string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
        DELETE FROM ProjectMaterials
        WHERE ProjectId = $projectId COLLATE NOCASE
        AND ItemId = $itemId;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
        _ = command.Parameters.AddWithValue("$itemId", itemId);

        EnsureMaterialUpdated(command.ExecuteNonQuery(), projectId, itemId);

        Log.Debug("{LogContext} Material removed. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, projectId, itemId);
    }

    public void UpdateCollectedAmount(Guid projectId, string itemId, long collectedAmount)
    {
        if(collectedAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(collectedAmount));

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
            UPDATE ProjectMaterials
            SET CollectedAmount = MIN($collectedAmount, RequiredAmount),
                State = CASE
                    WHEN $collectedAmount >= RequiredAmount THEN $collectedState
                    WHEN ReplacementItemId IS NOT NULL THEN $replacedState
                    ELSE $missingState
                END
            WHERE ProjectId = $projectId COLLATE NOCASE
            AND ItemId = $itemId;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
        _ = command.Parameters.AddWithValue("$itemId", itemId);
        _ = command.Parameters.AddWithValue("$collectedAmount", collectedAmount);
        _ = command.Parameters.AddWithValue("$collectedState", (int)ProjectMaterialState.Collected);
        _ = command.Parameters.AddWithValue("$replacedState", (int)ProjectMaterialState.Replaced);
        _ = command.Parameters.AddWithValue("$missingState", (int)ProjectMaterialState.Missing);

        EnsureMaterialUpdated(command.ExecuteNonQuery(), projectId, itemId);

        Log.Debug("{LogContext} Collected amount updated. ProjectId={ProjectId}, ItemId={ItemId}, CollectedAmount={CollectedAmount}", LogContext, projectId, itemId, collectedAmount);
    }

    public void MarkCompleted(Guid projectId, string itemId)
    {
        SetState(projectId, itemId, ProjectMaterialState.Collected);
    }

    public void MarkMissing(Guid projectId, string itemId)
    {
        SetState(projectId, itemId, ProjectMaterialState.Missing);
    }

    public void MarkIgnored(Guid projectId, string itemId)
    {
        SetState(projectId, itemId, ProjectMaterialState.Ignored);
    }

    public void MarkReplaced(Guid projectId, string itemId, string replacementItemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(replacementItemId);

        if(string.Equals(itemId, replacementItemId, StringComparison.Ordinal))
            throw new ArgumentException("The replacement material must be different from the original material.", nameof(replacementItemId));

        SetState(projectId, itemId, ProjectMaterialState.Replaced, replacementItemId);
    }

    private void SetState(Guid projectId, string itemId, ProjectMaterialState state, string? replacementItemId = null)
    {
        if(state == ProjectMaterialState.Replaced && string.IsNullOrWhiteSpace(replacementItemId))
            throw new ArgumentException("A replacement material is required for the replaced state.", nameof(replacementItemId));

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = @"
            UPDATE ProjectMaterials
            SET State = $state,
                ReplacementItemId = CASE
                    WHEN $state = $collectedState THEN ReplacementItemId
                    ELSE $replacementItemId
                END,
                CollectedAmount = CASE
                    WHEN $state = $collectedState THEN RequiredAmount
                    ELSE 0
                END
            WHERE ProjectId = $projectId COLLATE NOCASE
            AND ItemId = $itemId;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
        _ = command.Parameters.AddWithValue("$itemId", itemId);
        _ = command.Parameters.AddWithValue("$state", (int)state);
        _ = command.Parameters.AddWithValue("$collectedState", (int)ProjectMaterialState.Collected);
        _ = command.Parameters.AddWithValue("$replacementItemId", state == ProjectMaterialState.Replaced ? replacementItemId! : DBNull.Value);

        EnsureMaterialUpdated(command.ExecuteNonQuery(), projectId, itemId);

        Log.Debug("{LogContext} Material state changed. ProjectId={ProjectId}, ItemId={ItemId}, State={State}, ReplacementItemId={ReplacementItemId}", LogContext, projectId, itemId, state, replacementItemId);
    }

    private static Dictionary<string, ExistingMaterialState> GetExistingStates(SqliteConnection connection, SqliteTransaction transaction, Guid projectId)
    {
        Dictionary<string, ExistingMaterialState> states = new(StringComparer.Ordinal);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;

        command.CommandText = @"
            SELECT ItemId, CollectedAmount, State, ReplacementItemId, SortOrder
            FROM ProjectMaterials
            WHERE ProjectId = $projectId COLLATE NOCASE;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");

        using SqliteDataReader reader = command.ExecuteReader();

        while(reader.Read())
        {
            states[reader.GetString(0)] = new ExistingMaterialState
            {
                CollectedAmount = reader.GetInt64(1),
                State = (ProjectMaterialState)reader.GetInt32(2),
                ReplacementItemId = reader.IsDBNull(3) ? null : reader.GetString(3),
                SortOrder = reader.IsDBNull(4) ? null : reader.GetInt32(4)
            };
        }

        return states;
    }

    private static void EnsureMaterialUpdated(int affectedRows, Guid projectId, string itemId)
    {
        if(affectedRows != 0)
            return;

        Log.Warning("{LogContext} Material update failed because the material does not exist. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, projectId, itemId);
        throw new InvalidOperationException($"Material '{itemId}' does not exist in project '{projectId}'.");
    }

    private sealed class ExistingMaterialState
    {
        public long CollectedAmount { get; init; }
        public ProjectMaterialState State { get; init; }
        public string? ReplacementItemId { get; init; }
        public int? SortOrder { get; init; }
    }
}