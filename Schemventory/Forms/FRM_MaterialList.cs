using Schemventory.App;
using Schemventory.Controls;
using Schemventory.Data;
using Schemventory.Services;
using Serilog;

namespace Schemventory.Forms;

public partial class FRM_MaterialList : Form
{
    private const string LogContext = "(FRM_MaterialList)";

    private readonly Project _project;
    private readonly ProjectMaterialService _projectMaterialService;
    private readonly MaterialHistoryService _materialHistoryService;
    private readonly MaterialImportService _materialImportService;
    private readonly ProjectFilterSettingsService _projectFilterSettingsService;
    private readonly ItemIconService _itemIconService;
    private readonly ItemDataProvider _itemDataProvider;

    private IReadOnlyCollection<ProjectMaterial> _materials = [];
    private List<ProjectMaterial> _viewMaterials = [];
    private bool _loadingFilterSettings;
    private bool _materialViewReady;
    private bool _updatingScrollbar;
    private bool _interactiveResize;
    private bool _importInProgress;
    private bool _historyInProgress;
    private string _searchFilter = string.Empty;
    private int? _pendingScrollOffset;
    private long _lastScrollInputTick;

    public FRM_MaterialList(DatabaseService databaseService, Project project, ItemIconService itemIconService, ItemDataProvider itemDataProvider)
    {
        InitializeComponent();

        _project = project;
        _materialHistoryService = new MaterialHistoryService(project.Id);
        _projectMaterialService = new ProjectMaterialService(databaseService, _materialHistoryService);
        _materialHistoryService.Changed += MaterialHistory_Changed;
        _materialImportService = new MaterialImportService();
        _projectFilterSettingsService = new ProjectFilterSettingsService(databaseService);
        _itemIconService = itemIconService;
        _itemDataProvider = itemDataProvider;

        Text = $"Material list for {_project.Name} - {Constants.AppName}";

        PNL_MaterialList.Initialize(_itemIconService, _itemDataProvider, _projectMaterialService);

        PNL_MaterialList.ScrollMetricsChanged += PNL_MaterialList_ScrollMetricsChanged;
        PNL_MaterialList.ScrollPositionChanged += PNL_MaterialList_ScrollPositionChanged;
        PNL_MaterialList.MouseWheelScrollRequested += PNL_MaterialList_MouseWheelScrollRequested;
        PNL_MaterialList.MaterialStateChanged += MaterialControl_StateChanged;
        PNL_MaterialList.MaterialRemoveRequested += MaterialControl_RemoveRequested;

        FPN_Missing.CheckedChanged += FilterPanel_CheckedChanged;
        FPN_Replaced.CheckedChanged += FilterPanel_CheckedChanged;
        FPN_Collected.CheckedChanged += FilterPanel_CheckedChanged;
        FPN_Ignored.CheckedChanged += FilterPanel_CheckedChanged;
    }

    private async void FRM_MaterialList_Load(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Material list window opened. ProjectId={ProjectId}, ProjectName={ProjectName}", LogContext, _project.Id, _project.Name);

        SuspendLayout();

        try
        {
            LoadMaterialList();
            LoadFilterSettings();
            FillProjectData();
            _searchFilter = TBX_SearchFilter.Text.Trim();
            ApplyMaterialView(resetScrollPosition: true);
            _materialViewReady = true;
            UpdateHistoryButtons();

            await Task.Yield();

            Log.Debug("{LogContext} Material list ready. ProjectId={ProjectId}, MaterialCount={MaterialCount}", LogContext, _project.Id, _materials.Count);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to initialise material list. ProjectId={ProjectId}", LogContext, _project.Id);
            throw;
        }
        finally
        {
            ResumeLayout(true);
            Opacity = 1;
        }
    }

    private void MaterialControl_StateChanged(object? sender, EventArgs e)
    {
        Log.Debug("{LogContext} Material state changed. ProjectId={ProjectId}", LogContext, _project.Id);

        ApplyMaterialView(resetScrollPosition: false);
        UpdateStatistics();
    }

    private void MaterialControl_RemoveRequested(ProjectMaterial material)
    {
        DialogResult result = MessageBox.Show($"Do you really want to remove '{ItemIdService.GetDisplayName(material.ItemId)}' from this project?\n\n" + "This action can be undone while this project remains open.", $"Remove material - {Constants.AppName}", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

        if(result != DialogResult.Yes)
        {
            Log.Debug("{LogContext} Material removal cancelled. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, material.ProjectId, material.ItemId);

            return;
        }

        try
        {
            _projectMaterialService.Remove(material.ProjectId, material.ItemId);

            LoadMaterialList();
            ApplyMaterialView(resetScrollPosition: false);
            UpdateStatistics();

            Log.Information("{LogContext} Material removed. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, material.ProjectId, material.ItemId);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to remove material. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, material.ProjectId, material.ItemId);

            _ = MessageBox.Show($"The material could not be removed.\n\n{exception.Message}", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void PNL_MaterialList_ReorderRequested(int sourceIndex, int targetIndex)
    {
        if(sourceIndex < 0 || sourceIndex >= _viewMaterials.Count ||
           targetIndex < 0 || targetIndex >= _viewMaterials.Count ||
           sourceIndex == targetIndex)
        {
            return;
        }

        ProjectMaterial sourceMaterial = _viewMaterials[sourceIndex];
        ProjectMaterial targetMaterial = _viewMaterials[targetIndex];

        if(!IsOpenMaterial(sourceMaterial) || !IsOpenMaterial(targetMaterial))
            return;

        List<ProjectMaterial> orderedOpenMaterials = _materials
            .Where(IsOpenMaterial)
            .OrderBy(x => x.SortOrder ?? int.MaxValue)
            .ThenByDescending(x => x.RequiredAmount)
            .ThenBy(x => x.ItemId, StringComparer.Ordinal)
            .ToList();

        var sourcePosition = orderedOpenMaterials.IndexOf(sourceMaterial);
        var targetPosition = orderedOpenMaterials.IndexOf(targetMaterial);

        if(sourcePosition < 0 || targetPosition < 0 || sourcePosition == targetPosition)
            return;

        orderedOpenMaterials.RemoveAt(sourcePosition);

        var insertionPosition = orderedOpenMaterials.IndexOf(targetMaterial);

        if(sourcePosition < targetPosition)
            insertionPosition++;

        orderedOpenMaterials.Insert(insertionPosition, sourceMaterial);

        try
        {
            _projectMaterialService.SaveOpenMaterialOrder(_project.Id, orderedOpenMaterials.Select(x => x.ItemId).ToArray());

            for(var index = 0; index < orderedOpenMaterials.Count; index++)
                orderedOpenMaterials[index].SortOrder = index;

            ApplyMaterialView(resetScrollPosition: false);

            Log.Information("{LogContext} Open material reordered. ProjectId={ProjectId}, ItemId={ItemId}, SourceIndex={SourceIndex}, TargetIndex={TargetIndex}", LogContext, _project.Id, sourceMaterial.ItemId, sourceIndex, targetIndex);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to save open material order. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, _project.Id, sourceMaterial.ItemId);

            _ = MessageBox.Show($"The material order could not be saved.\n\n{exception.Message}", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void FillProjectData()
    {
        LBL_ProjectName.Text = _project.Name;
        UpdateStatistics();
    }

    private void UpdateStatistics()
    {
        FPN_Missing.Count = _materials.Count(x => x.State == ProjectMaterialState.Missing);
        FPN_Replaced.Count = _materials.Count(x => x.State == ProjectMaterialState.Replaced);
        FPN_Collected.Count = _materials.Count(x => x.State == ProjectMaterialState.Collected);
        FPN_Ignored.Count = _materials.Count(x => x.State == ProjectMaterialState.Ignored);

        Dictionary<string, (long RequiredAmount, long CollectedAmount)> groupedMaterials = new(StringComparer.Ordinal);

        foreach(ProjectMaterial material in _materials)
        {
            if(material.State == ProjectMaterialState.Ignored)
                continue;

            var itemId = ItemIdService.Normalize(material.DisplayItemId);
            var collectedAmount = Math.Min(material.CollectedAmount, material.RequiredAmount);

            if(groupedMaterials.TryGetValue(itemId, out (long RequiredAmount, long CollectedAmount) current))
                groupedMaterials[itemId] = (current.RequiredAmount + material.RequiredAmount, current.CollectedAmount + collectedAmount);
            else
                groupedMaterials[itemId] = (material.RequiredAmount, collectedAmount);
        }

        long collectedBlocks = 0;
        long totalBlocks = 0;
        var collectedMaterials = 0;

        foreach((var RequiredAmount, var CollectedAmount) in groupedMaterials.Values)
        {
            totalBlocks += RequiredAmount;
            collectedBlocks += Math.Min(CollectedAmount, RequiredAmount);

            if(CollectedAmount >= RequiredAmount)
                collectedMaterials++;
        }

        LBL_TotalBlocks.Text = $"{collectedBlocks}/{totalBlocks} Blocks collected";
        LBL_DifferentMaterialsCount.Text = $"{collectedMaterials}/{groupedMaterials.Count} Materials collected";
    }

    private void LoadMaterialList()
    {
        _materials = _projectMaterialService.GetByProjectId(_project.Id);

        Log.Debug("{LogContext} Project materials loaded. ProjectId={ProjectId}, Count={Count}", LogContext, _project.Id, _materials.Count);
    }

    private void LoadFilterSettings()
    {
        ProjectFilterSettings settings = _projectFilterSettingsService.GetByProjectId(_project.Id);

        _loadingFilterSettings = true;

        try
        {
            FPN_Missing.Checked = settings.ShowMissing;
            FPN_Replaced.Checked = settings.ShowReplaced;
            FPN_Collected.Checked = settings.ShowCollected;
            FPN_Ignored.Checked = settings.ShowIgnored;
        }
        finally
        {
            _loadingFilterSettings = false;
        }
    }

    private void SaveFilterSettings()
    {
        ProjectFilterSettings settings = new()
        {
            ShowMissing = FPN_Missing.Checked,
            ShowReplaced = FPN_Replaced.Checked,
            ShowCollected = FPN_Collected.Checked,
            ShowIgnored = FPN_Ignored.Checked
        };

        _projectFilterSettingsService.Save(_project.Id, settings);
    }

    private void ApplyMaterialView(bool resetScrollPosition)
    {
        CancelPendingScrollUpdate();

        _viewMaterials = _materials
            .Where(ShouldShowMaterial)
            .Where(MatchesSearchFilter)
            .OrderBy(x => GetStateSortOrder(x.State))
            .ThenBy(x => IsOpenMaterial(x) ? x.SortOrder ?? int.MaxValue : 0)
            .ThenByDescending(x => x.RequiredAmount)
            .ThenBy(x => x.ItemId, StringComparer.Ordinal)
            .ToList();

        var hasVisibleMaterials = _viewMaterials.Count > 0;

        PNL_MaterialList.Visible = hasVisibleMaterials;
        LBL_FilterWarn.Visible = !hasVisibleMaterials;

        PNL_MaterialList.SetMaterials(_viewMaterials, _materials.Count, resetScrollPosition);
        UpdateScrollBar();

        Log.Debug("{LogContext} Material view applied. ProjectId={ProjectId}, VisibleCount={VisibleCount}, ResetScroll={ResetScroll}", LogContext, _project.Id, _viewMaterials.Count, resetScrollPosition);
    }

    private bool ShouldShowMaterial(ProjectMaterial material)
    {
        return material.State switch
        {
            ProjectMaterialState.Missing => FPN_Missing.Checked,
            ProjectMaterialState.Replaced => FPN_Replaced.Checked,
            ProjectMaterialState.Collected => FPN_Collected.Checked,
            ProjectMaterialState.Ignored => FPN_Ignored.Checked,
            _ => false
        };
    }

    private bool MatchesSearchFilter(ProjectMaterial material)
    {
        return string.IsNullOrEmpty(_searchFilter) || MatchesItemSearch(material.ItemId) || MatchesItemSearch(material.ReplacementItemId);
    }

    private bool MatchesItemSearch(string? itemId)
    {
        return !string.IsNullOrWhiteSpace(itemId) && (ItemIdService.GetFullId(itemId).Contains(_searchFilter, StringComparison.OrdinalIgnoreCase) || ItemIdService.GetDisplayName(itemId).Contains(_searchFilter, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsOpenMaterial(ProjectMaterial material)
    {
        return material.State is ProjectMaterialState.Missing or ProjectMaterialState.Replaced;
    }

    private static int GetStateSortOrder(ProjectMaterialState state)
    {
        return state switch
        {
            ProjectMaterialState.Missing or ProjectMaterialState.Replaced => 0,
            ProjectMaterialState.Collected => 1,
            ProjectMaterialState.Ignored => 2,
            _ => 3
        };
    }

    private void UpdateScrollBar()
    {
        var contentHeight = PNL_MaterialList.ContentHeight;
        var viewportHeight = Math.Max(1, PNL_MaterialList.ViewportHeight);

        _updatingScrollbar = true;

        try
        {
            VSB_Main.Minimum = 0;
            VSB_Main.Maximum = Math.Max(0, contentHeight - 1);
            VSB_Main.LargeChange = viewportHeight;
            VSB_Main.SmallChange = PNL_MaterialList.ScrollStep;

            var maximumValue = PNL_MaterialList.MaximumScrollOffset;
            var scrollValue = Math.Clamp(PNL_MaterialList.ScrollOffset, 0, maximumValue);

            if(VSB_Main.Value != scrollValue)
                VSB_Main.Value = scrollValue;

            VSB_Main.Visible = PNL_MaterialList.Visible && maximumValue > 0;
        }
        finally
        {
            _updatingScrollbar = false;
        }
    }

    private void QueueScrollUpdate(int scrollOffset)
    {
        var targetOffset = Math.Clamp(scrollOffset, VSB_Main.Minimum, PNL_MaterialList.MaximumScrollOffset);

        _lastScrollInputTick = Environment.TickCount64;
        PNL_MaterialList.SetToolTipsEnabled(false);

        if(!TMR_ScrollUpdate.Enabled)
            TMR_ScrollUpdate.Start();

        if(_pendingScrollOffset == targetOffset)
            return;

        if(_pendingScrollOffset is null && targetOffset == PNL_MaterialList.ScrollOffset)
            return;

        _pendingScrollOffset = targetOffset;
        _updatingScrollbar = true;

        try
        {
            if(VSB_Main.Value != targetOffset)
                VSB_Main.Value = targetOffset;
        }
        finally
        {
            _updatingScrollbar = false;
        }
    }

    private void CancelPendingScrollUpdate()
    {
        TMR_ScrollUpdate.Stop();
        _pendingScrollOffset = null;
        PNL_MaterialList.SetToolTipsEnabled(true);
    }

    private void TMR_ScrollUpdate_Tick(object? sender, EventArgs e)
    {
        if(_pendingScrollOffset is int scrollOffset)
        {
            _pendingScrollOffset = null;
            PNL_MaterialList.SetScrollOffset(scrollOffset);
        }

        if(Environment.TickCount64 - _lastScrollInputTick >= 250)
        {
            TMR_ScrollUpdate.Stop();
            PNL_MaterialList.SetToolTipsEnabled(true);
        }
    }

    private void VSB_Main_Scroll(object? sender, ScrollEventArgs e)
    {
        if(!_updatingScrollbar)
            QueueScrollUpdate(e.NewValue);
    }

    private void PNL_MaterialList_MouseWheelScrollRequested(int pixelDelta)
    {
        var currentOffset = _pendingScrollOffset ?? VSB_Main.Value;
        var newOffset = Math.Clamp(currentOffset + pixelDelta, VSB_Main.Minimum, PNL_MaterialList.MaximumScrollOffset);

        QueueScrollUpdate(newOffset);
    }

    private void PNL_MaterialList_ScrollMetricsChanged(object? sender, EventArgs e)
    {
        CancelPendingScrollUpdate();
        UpdateScrollBar();
    }

    private void PNL_MaterialList_ScrollPositionChanged(object? sender, EventArgs e)
    {
        var scrollValue = Math.Clamp(PNL_MaterialList.ScrollOffset, 0, PNL_MaterialList.MaximumScrollOffset);

        _updatingScrollbar = true;

        try
        {
            if(VSB_Main.Value != scrollValue)
                VSB_Main.Value = scrollValue;
        }
        finally
        {
            _updatingScrollbar = false;
        }
    }

    private void TBX_SearchFilter_TextChanged(object? sender, EventArgs e)
    {
        if(!_materialViewReady)
            return;

        TMR_SearchDebounce.Stop();

        if(string.IsNullOrWhiteSpace(TBX_SearchFilter.Text))
        {
            _searchFilter = string.Empty;
            ApplyMaterialView(resetScrollPosition: true);
            return;
        }

        TMR_SearchDebounce.Start();
    }

    private void TMR_SearchDebounce_Tick(object? sender, EventArgs e)
    {
        TMR_SearchDebounce.Stop();

        if(!_materialViewReady)
            return;

        _searchFilter = TBX_SearchFilter.Text.Trim();
        ApplyMaterialView(resetScrollPosition: true);
    }

    private void FRM_MaterialList_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if((_importInProgress || _historyInProgress) && e.CloseReason == CloseReason.UserClosing)
            e.Cancel = true;
    }

    private void FRM_MaterialList_FormClosed(object? sender, FormClosedEventArgs e)
    {
        _materialViewReady = false;
        _materialHistoryService.Changed -= MaterialHistory_Changed;
        TMR_SearchDebounce.Stop();
    }

    private void FilterPanel_CheckedChanged(object? sender, EventArgs e)
    {
        if(_loadingFilterSettings)
            return;

        if(sender is FilterPanel filterPanel)
            Log.Debug("{LogContext} Material filter changed. Filter={Filter}, Checked={Checked}", LogContext, filterPanel.FilterStyle, filterPanel.Checked);

        try
        {
            SaveFilterSettings();
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to save project filter settings. ProjectId={ProjectId}", LogContext, _project.Id);

            _ = MessageBox.Show($"The filter settings could not be saved.\n\n{exception.Message}", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        ApplyMaterialView(resetScrollPosition: true);
    }

    private void IBN_About_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} About dialog requested.", LogContext);

        using FRM_About aboutForm = new();

        _ = aboutForm.ShowDialog(this);
    }

    protected override void WndProc(ref Message message)
    {
        const int WmSizing = 0x0214;

        if(message.Msg == WmSizing && _materialViewReady && !_interactiveResize && PNL_MaterialList is not null)
        {
            _interactiveResize = true;
            CancelPendingScrollUpdate();
            PNL_MaterialList.SuspendVirtualLayout();
        }

        base.WndProc(ref message);
    }

    private void FRM_MaterialList_ResizeBegin(object sender, EventArgs e)
    {
        if(!_materialViewReady)
            return;

        if(TMR_ScrollUpdate.Enabled || _pendingScrollOffset is not null)
            CancelPendingScrollUpdate();

        PNL_MaterialList.SetHoverEnabled(false);
    }

    private void FRM_MaterialList_ResizeEnd(object sender, EventArgs e)
    {
        if(!_materialViewReady)
            return;

        try
        {
            if(_interactiveResize)
            {
                _interactiveResize = false;
                CancelPendingScrollUpdate();
                PNL_MaterialList.ResumeVirtualLayout();
            }
        }
        finally
        {
            PNL_MaterialList.SetHoverEnabled(true);
        }
    }

    private string[]? GetSchematicDropPaths(DragEventArgs e)
    {
        if(!_materialViewReady || _importInProgress || _historyInProgress || _interactiveResize || (e.AllowedEffect & DragDropEffects.Copy) == 0)
            return null;

        try
        {
            if(e.Data?.GetDataPresent(DataFormats.FileDrop, false) != true || e.Data.GetData(DataFormats.FileDrop, false) is not string[] paths || paths.Length == 0)
                return null;

            if(!paths.All(MaterialImportService.IsSupportedSchematicFilePath))
                return null;

            return paths;
        }
        catch(Exception exception)
        {
            Log.Debug(exception, "{LogContext} Could not inspect dropped files. ProjectId={ProjectId}", LogContext, _project.Id);
            return null;
        }
    }

    private void MaterialList_DragOver(object? sender, DragEventArgs e)
    {
        e.Effect = GetSchematicDropPaths(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private async void MaterialList_DragDrop(object? sender, DragEventArgs e)
    {
        string[]? droppedPaths = GetSchematicDropPaths(e);

        e.Effect = DragDropEffects.None;

        if(droppedPaths is null)
            return;

        e.Effect = DragDropEffects.Copy;
        _importInProgress = true;
        UpdateHistoryButtons();

        var materialListEnabled = PNL_MaterialList.Enabled;
        var scrollBarEnabled = VSB_Main.Enabled;
        var addMaterialEnabled = BTN_AddMaterial.Enabled;
        var previousWaitCursor = UseWaitCursor;
        var importCommitted = false;

        try
        {
            UseWaitCursor = true;
            CancelPendingScrollUpdate();
            PNL_MaterialList.Enabled = false;
            VSB_Main.Enabled = false;
            BTN_AddMaterial.Enabled = false;

            string[] filePaths = droppedPaths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

            Log.Debug("{LogContext} Schematic material import requested. ProjectId={ProjectId}, FileCount={FileCount}", LogContext, _project.Id, filePaths.Length);

            IReadOnlyCollection<MaterialEntry> materials = await Task.Run(() => _materialImportService.ReadMaterialLists(filePaths));

            if(IsDisposed || Disposing || !_materialViewReady)
                return;

            UseWaitCursor = previousWaitCursor;

            if(materials.Count == 0)
            {
                _ = MessageBox.Show(this, "The selected schematic files contain no importable materials.", $"Import materials - {Constants.AppName}", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var totalAmount = materials.Sum(x => x.BlocksTotal);

            DialogResult result = MessageBox.Show(this, $"Do you want to import materials from the selected schematic files?\n\nSchematic files: {filePaths.Length:N0}\nDifferent materials: {materials.Count:N0}\nTotal required items: {totalAmount:N0}\n\nImported materials will be added to the existing material list.", $"Import materials - {Constants.AppName}", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);

            if(result != DialogResult.Yes || IsDisposed || Disposing || !_materialViewReady)
                return;

            UseWaitCursor = true;

            await Task.Run(() => _projectMaterialService.Add(_project.Id, materials));
            importCommitted = true;

            if(IsDisposed || Disposing || !_materialViewReady)
                return;

            LoadMaterialList();
            ApplyMaterialView(resetScrollPosition: false);
            UpdateStatistics();

            Log.Information("{LogContext} Schematic materials imported. ProjectId={ProjectId}, FileCount={FileCount}, MaterialCount={MaterialCount}, RequiredAmount={RequiredAmount}", LogContext, _project.Id, filePaths.Length, materials.Count, totalAmount);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Schematic material import failed. ProjectId={ProjectId}, ImportCommitted={ImportCommitted}", LogContext, _project.Id, importCommitted);

            if(!IsDisposed && !Disposing && _materialViewReady)
            {
                UseWaitCursor = previousWaitCursor;

                var message = importCommitted ? "The materials were imported, but the material list could not be refreshed. Reopen the project before importing again." : "The materials could not be imported. No materials were added.";

                _ = MessageBox.Show(this, $"{message}\n\n{exception.Message}", $"Import materials - {Constants.AppName}", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            _importInProgress = false;

            if(!IsDisposed && !Disposing)
            {
                PNL_MaterialList.Enabled = materialListEnabled;
                VSB_Main.Enabled = scrollBarEnabled;
                BTN_AddMaterial.Enabled = addMaterialEnabled;
                UseWaitCursor = previousWaitCursor;
                UpdateHistoryButtons();
            }
        }
    }

    private void MaterialHistory_Changed(object? sender, EventArgs e)
    {
        if(IsDisposed || Disposing || !IsHandleCreated || InvokeRequired)
            return;

        UpdateHistoryButtons();
    }

    private void UpdateHistoryButtons()
    {
        var enabled = _materialViewReady && !_importInProgress && !_historyInProgress;

        BTN_Undo.Enabled = enabled && _materialHistoryService.CanUndo;
        BTN_Redo.Enabled = enabled && _materialHistoryService.CanRedo;

        BTN_Undo.Image = BTN_Undo.Enabled ? Properties.Resources.undo_stage0_25px : Properties.Resources.undo_stage1_25px;
        BTN_Redo.Image = BTN_Redo.Enabled ? Properties.Resources.redo_stage0_25px : Properties.Resources.redo_stage1_25px;
    }

    private void BTN_Undo_Click(object? sender, EventArgs e)
    {
        RestoreMaterialHistory(undo: true);
    }

    private void BTN_Redo_Click(object? sender, EventArgs e)
    {
        RestoreMaterialHistory(undo: false);
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if(keyData == (Keys.Control | Keys.Z) || keyData == (Keys.Control | Keys.Y))
        {
            if(TBX_SearchFilter.ContainsFocus)
                return base.ProcessCmdKey(ref message, keyData);

            RestoreMaterialHistory(keyData == (Keys.Control | Keys.Z));
            return true;
        }

        return base.ProcessCmdKey(ref message, keyData);
    }

    private void RestoreMaterialHistory(bool undo)
    {
        if(!_materialViewReady || _importInProgress || _historyInProgress || _interactiveResize || (undo ? !_materialHistoryService.CanUndo : !_materialHistoryService.CanRedo))
            return;

        _historyInProgress = true;
        UpdateHistoryButtons();

        var historyRestored = false;
        var actionName = undo ? "Undo" : "Redo";

        try
        {
            CancelPendingScrollUpdate();

            void Restore(MaterialHistoryService.MaterialSnapshot[] expected, MaterialHistoryService.MaterialSnapshot[] target)
            {
                _projectMaterialService.RestoreHistorySnapshot(_project.Id, expected, target);
            }

            historyRestored = undo ? _materialHistoryService.Undo(Restore) : _materialHistoryService.Redo(Restore);

            if(!historyRestored)
                return;

            LoadMaterialList();
            ApplyMaterialView(resetScrollPosition: false);
            UpdateStatistics();

            Log.Information("{LogContext} Material history action completed. ProjectId={ProjectId}, Action={Action}", LogContext, _project.Id, actionName);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Material history action failed. ProjectId={ProjectId}, Action={Action}, HistoryRestored={HistoryRestored}", LogContext, _project.Id, actionName, historyRestored);

            var message = historyRestored ? "The material change was restored, but the material list could not be refreshed. Reopen the project." : "The material change could not be restored.";

            _ = MessageBox.Show(this, $"{message}\n\n{exception.Message}", $"{actionName} - {Constants.AppName}", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _historyInProgress = false;
            UpdateHistoryButtons();
        }
    }

    private void BTN_AddMaterial_Click(object? sender, EventArgs e)
    {
        if(_importInProgress || _historyInProgress)
            return;

        Log.Debug("{LogContext} Add material dialog requested. ProjectId={ProjectId}", LogContext, _project.Id);

        using FRM_AddMaterial addMaterialForm = new(_itemDataProvider, _itemIconService);

        if(addMaterialForm.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(addMaterialForm.SelectedItemId))
        {
            Log.Debug("{LogContext} Add material dialog cancelled. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, _project.Id, addMaterialForm.SelectedItemId);
            return;
        }

        try
        {
            _projectMaterialService.Add(_project.Id, addMaterialForm.SelectedItemId, addMaterialForm.RequiredAmount);

            LoadMaterialList();
            ApplyMaterialView(resetScrollPosition: false);
            UpdateStatistics();

            Log.Information("{LogContext} Material added manually. ProjectId={ProjectId}, ItemId={ItemId}, RequiredAmount={RequiredAmount}", LogContext, _project.Id, addMaterialForm.SelectedItemId, addMaterialForm.RequiredAmount);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to add material manually. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, _project.Id, addMaterialForm.SelectedItemId);

            _ = MessageBox.Show($"The material could not be added.\n\n{exception.Message}", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}