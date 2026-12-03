using Microsoft.Data.Sqlite;
using Schemventory.Data;
using Serilog;

namespace Schemventory.Services;

public class ProjectMaterialService
{
    private const string LogContext = "(ProjectMaterialService)";
    private readonly DatabaseService _databaseService;
    private readonly MaterialHistoryService? _materialHistoryService;

    public ProjectMaterialService(DatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    internal ProjectMaterialService(DatabaseService databaseService, MaterialHistoryService materialHistoryService) : this(databaseService)
    {
        _materialHistoryService = materialHistoryService;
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
        using SqliteTransaction? transaction = _materialHistoryService?.ProjectId == projectId ? connection.BeginTransaction() : null;
        MaterialHistoryService.MaterialSnapshot[]? before = transaction is null ? null : ReadHistorySnapshot(projectId, connection, transaction);
        using SqliteCommand command = connection.CreateCommand();

        command.Transaction = transaction;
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

        if(transaction is not null)
            CommitMaterialChange(projectId, connection, transaction, before);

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
        MaterialHistoryService.MaterialSnapshot[]? before = _materialHistoryService?.ProjectId == projectId ? ReadHistorySnapshot(projectId, connection, transaction) : null;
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

        CommitMaterialChange(projectId, connection, transaction, before);

        Log.Information("{LogContext} Imported materials added. ProjectId={ProjectId}, MaterialCount={MaterialCount}, RequiredAmount={RequiredAmount}", LogContext, projectId, materials.Count, importedAmount);
    }

    public void SaveOpenMaterialOrder(Guid projectId, IReadOnlyList<string> itemIds)
    {
        ArgumentNullException.ThrowIfNull(itemIds);

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();
        MaterialHistoryService.MaterialSnapshot[]? before = _materialHistoryService?.ProjectId == projectId ? ReadHistorySnapshot(projectId, connection, transaction) : null;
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

        CommitMaterialChange(projectId, connection, transaction, before);

        Log.Debug("{LogContext} Open material order saved. ProjectId={ProjectId}, Count={Count}", LogContext, projectId, itemIds.Count);
    }

    internal void Copy(Guid sourceProjectId, Guid targetProjectId, bool includeProgress, SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
            INSERT INTO ProjectMaterials
            (
                ProjectId, ItemId, RequiredAmount, CollectedAmount, State, ReplacementItemId, SortOrder
            )
            SELECT
                $targetProjectId,
                ItemId,
                RequiredAmount,
                CASE WHEN $includeProgress = 1 THEN CollectedAmount ELSE 0 END,
                CASE
                    WHEN $includeProgress = 1 THEN State
                    WHEN State = $ignoredState THEN $ignoredState
                    WHEN ReplacementItemId IS NOT NULL AND TRIM(ReplacementItemId) <> '' THEN $replacedState
                    ELSE $missingState
                END,
                ReplacementItemId,
                SortOrder
            FROM ProjectMaterials
            WHERE ProjectId = $sourceProjectId COLLATE NOCASE;";

        command.Parameters.Add("$sourceProjectId", SqliteType.Text).Value = sourceProjectId.ToString("D");
        command.Parameters.Add("$targetProjectId", SqliteType.Text).Value = targetProjectId.ToString("D");
        _ = command.Parameters.AddWithValue("$includeProgress", includeProgress ? 1 : 0);
        _ = command.Parameters.AddWithValue("$ignoredState", (int)ProjectMaterialState.Ignored);
        _ = command.Parameters.AddWithValue("$replacedState", (int)ProjectMaterialState.Replaced);
        _ = command.Parameters.AddWithValue("$missingState", (int)ProjectMaterialState.Missing);

        var materialCount = command.ExecuteNonQuery();

        Log.Debug("{LogContext} Project materials copied. SourceProjectId={SourceProjectId}, TargetProjectId={TargetProjectId}, MaterialCount={MaterialCount}, IncludeProgress={IncludeProgress}", LogContext, sourceProjectId, targetProjectId, materialCount, includeProgress);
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
        using SqliteTransaction? transaction = _materialHistoryService?.ProjectId == projectId ? connection.BeginTransaction() : null;
        MaterialHistoryService.MaterialSnapshot[]? before = transaction is null ? null : ReadHistorySnapshot(projectId, connection, transaction);
        using SqliteCommand command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = @"
        DELETE FROM ProjectMaterials
        WHERE ProjectId = $projectId COLLATE NOCASE
        AND ItemId = $itemId;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
        _ = command.Parameters.AddWithValue("$itemId", itemId);

        EnsureMaterialUpdated(command.ExecuteNonQuery(), projectId, itemId);

        if(transaction is not null)
            CommitMaterialChange(projectId, connection, transaction, before);

        Log.Debug("{LogContext} Material removed. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, projectId, itemId);
    }

    public void UpdateCollectedAmount(Guid projectId, string itemId, long collectedAmount)
    {
        if(collectedAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(collectedAmount));

        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteTransaction? transaction = _materialHistoryService?.ProjectId == projectId ? connection.BeginTransaction() : null;
        MaterialHistoryService.MaterialSnapshot[]? before = transaction is null ? null : ReadHistorySnapshot(projectId, connection, transaction);
        using SqliteCommand command = connection.CreateCommand();

        command.Transaction = transaction;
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

        if(transaction is not null)
            CommitMaterialChange(projectId, connection, transaction, before);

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
        using SqliteTransaction? transaction = _materialHistoryService?.ProjectId == projectId ? connection.BeginTransaction() : null;
        MaterialHistoryService.MaterialSnapshot[]? before = transaction is null ? null : ReadHistorySnapshot(projectId, connection, transaction);
        using SqliteCommand command = connection.CreateCommand();

        command.Transaction = transaction;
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

        if(transaction is not null)
            CommitMaterialChange(projectId, connection, transaction, before);

        Log.Debug("{LogContext} Material state changed. ProjectId={ProjectId}, ItemId={ItemId}, State={State}, ReplacementItemId={ReplacementItemId}", LogContext, projectId, itemId, state, replacementItemId);
    }

    private void CommitMaterialChange(Guid projectId, SqliteConnection connection, SqliteTransaction transaction, MaterialHistoryService.MaterialSnapshot[]? before)
    {
        MaterialHistoryService.MaterialSnapshot[]? after = before is not null ? ReadHistorySnapshot(projectId, connection, transaction) : null;

        transaction.Commit();

        if(before is not null && after is not null)
            _materialHistoryService!.Record(before, after);
    }

    private static MaterialHistoryService.MaterialSnapshot[] ReadHistorySnapshot(Guid projectId, SqliteConnection connection, SqliteTransaction transaction)
    {
        List<MaterialHistoryService.MaterialSnapshot> materials = [];

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
            SELECT ItemId, RequiredAmount, CollectedAmount, State, ReplacementItemId, SortOrder
            FROM ProjectMaterials
            WHERE ProjectId = $projectId COLLATE NOCASE
            ORDER BY ItemId COLLATE BINARY;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");

        using SqliteDataReader reader = command.ExecuteReader();

        while(reader.Read())
            materials.Add(new MaterialHistoryService.MaterialSnapshot(reader.GetString(0), reader.GetInt64(1), reader.GetInt64(2), (ProjectMaterialState)reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetInt32(5)));

        return materials.ToArray();
    }

    internal void RestoreHistorySnapshot(Guid projectId, MaterialHistoryService.MaterialSnapshot[] expected, MaterialHistoryService.MaterialSnapshot[] target)
    {
        using SqliteConnection connection = _databaseService.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        MaterialHistoryService.MaterialSnapshot[] current = ReadHistorySnapshot(projectId, connection, transaction);

        if(!current.SequenceEqual(expected))
            throw new InvalidOperationException("The material list has changed since this action was recorded. Reopen the project before making further history changes.");

        Dictionary<string, MaterialHistoryService.MaterialSnapshot> currentById = current.ToDictionary(x => x.ItemId, StringComparer.Ordinal);
        Dictionary<string, MaterialHistoryService.MaterialSnapshot> targetById = target.ToDictionary(x => x.ItemId, StringComparer.Ordinal);

        using SqliteCommand deleteCommand = connection.CreateCommand();
        deleteCommand.Transaction = transaction;
        deleteCommand.CommandText = @"
            DELETE FROM ProjectMaterials
            WHERE ProjectId = $projectId COLLATE NOCASE AND ItemId = $itemId;";
        deleteCommand.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
        SqliteParameter deleteItemId = deleteCommand.Parameters.Add("$itemId", SqliteType.Text);

        foreach(MaterialHistoryService.MaterialSnapshot material in current)
        {
            if(targetById.ContainsKey(material.ItemId))
                continue;

            deleteItemId.Value = material.ItemId;
            EnsureMaterialUpdated(deleteCommand.ExecuteNonQuery(), projectId, material.ItemId);
        }

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
            INSERT INTO ProjectMaterials
            (
                ProjectId, ItemId, RequiredAmount, CollectedAmount, State, ReplacementItemId, SortOrder
            )
            VALUES
            (
                $projectId, $itemId, $requiredAmount, $collectedAmount, $state, $replacementItemId, $sortOrder
            )
            ON CONFLICT(ProjectId, ItemId)
            DO UPDATE SET
                RequiredAmount = excluded.RequiredAmount,
                CollectedAmount = excluded.CollectedAmount,
                State = excluded.State,
                ReplacementItemId = excluded.ReplacementItemId,
                SortOrder = excluded.SortOrder;";

        command.Parameters.Add("$projectId", SqliteType.Text).Value = projectId.ToString("D");
        SqliteParameter itemId = command.Parameters.Add("$itemId", SqliteType.Text);
        SqliteParameter requiredAmount = command.Parameters.Add("$requiredAmount", SqliteType.Integer);
        SqliteParameter collectedAmount = command.Parameters.Add("$collectedAmount", SqliteType.Integer);
        SqliteParameter state = command.Parameters.Add("$state", SqliteType.Integer);
        SqliteParameter replacementItemId = command.Parameters.Add("$replacementItemId", SqliteType.Text);
        SqliteParameter sortOrder = command.Parameters.Add("$sortOrder", SqliteType.Integer);

        foreach(MaterialHistoryService.MaterialSnapshot material in target)
        {
            if(currentById.TryGetValue(material.ItemId, out MaterialHistoryService.MaterialSnapshot existing) && existing == material)
                continue;

            itemId.Value = material.ItemId;
            requiredAmount.Value = material.RequiredAmount;
            collectedAmount.Value = material.CollectedAmount;
            state.Value = (int)material.State;
            replacementItemId.Value = (object?)material.ReplacementItemId ?? DBNull.Value;
            sortOrder.Value = (object?)material.SortOrder ?? DBNull.Value;

            _ = command.ExecuteNonQuery();
        }

        transaction.Commit();

        Log.Information("{LogContext} Material history state restored. ProjectId={ProjectId}, MaterialCount={MaterialCount}", LogContext, projectId, target.Length);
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
