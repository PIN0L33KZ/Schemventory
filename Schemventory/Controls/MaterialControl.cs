using Schemventory.App;
using Schemventory.Forms;
using Schemventory.Services;
using Serilog;

namespace Schemventory.Controls;

public partial class MaterialControl : UserControl
{
    private const string LogContext = "(MaterialControl)";

    // Material Colours
    internal static readonly Color MissingColor = Color.FromArgb(217, 74, 74);
    internal static readonly Color CollectedColor = Color.FromArgb(71, 213, 166);
    internal static readonly Color IgnoredColor = Color.FromArgb(215, 172, 97);
    internal static readonly Color ReplacedColor = Color.FromArgb(43, 133, 187);
    internal static readonly Color DefaultColor = Color.FromArgb(58, 55, 55);
    internal static readonly Color DefaultBorderColor = Color.FromArgb(103, 99, 99);

    private readonly ItemIconService _itemIconService;
    private readonly ItemDataProvider _itemDataProvider;
    private readonly ProjectMaterialService _projectMaterialService;

    private bool _hoverEnabled = true;
    private bool _isHovered;
    private bool _hasBeenBound;
    private int _bindingVersion;
    private CancellationTokenSource? _bindingCancellationTokenSource;

    public event EventHandler? StateChanged;
    public event Action<ProjectMaterial>? RemoveRequested;

    public ProjectMaterial Material => BoundMaterial ?? throw new InvalidOperationException("No material is currently bound to this control.");

    public ProjectMaterial? BoundMaterial { get; private set; }

    public MaterialControl(ItemIconService itemIconService, ItemDataProvider itemDataProvider, ProjectMaterialService projectMaterialService)
    {
        InitializeComponent();

        _itemIconService = itemIconService;
        _itemDataProvider = itemDataProvider;
        _projectMaterialService = projectMaterialService;

        Disposed += MaterialControl_Disposed;

        RegisterEvents(this);

        PBX_StateIcon.Parent = PBX_MaterialIcon;
        PBX_StateIcon.Location = new Point(PBX_MaterialIcon.ClientSize.Width - PBX_StateIcon.Width, PBX_MaterialIcon.ClientSize.Height - PBX_StateIcon.Height);

        PBX_StateIcon.BringToFront();
    }

    public MaterialControl(ProjectMaterial material, ItemIconService itemIconService, ItemDataProvider itemDataProvider, ProjectMaterialService projectMaterialService) : this(itemIconService, itemDataProvider, projectMaterialService)
    {
        BoundMaterial = material;
    }

    public async Task SetMaterialAsync(ProjectMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);

        CancelCurrentBinding();

        _bindingCancellationTokenSource = new CancellationTokenSource();

        CancellationToken cancellationToken = _bindingCancellationTokenSource.Token;
        var bindingVersion = ++_bindingVersion;

        BoundMaterial = material;
        _hasBeenBound = true;

        EndHover();
        FillMaterialData();

        PBX_MaterialIcon.Image?.Dispose();
        PBX_MaterialIcon.Image = null;

        try
        {
            await Task.WhenAll(LoadItemDataAsync(material, bindingVersion, cancellationToken), LoadMaterialIconAsync(material, bindingVersion, cancellationToken));
        }
        catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
        {
        }
    }

    public void ClearMaterial()
    {
        CancelCurrentBinding();

        _bindingVersion++;
        _hasBeenBound = false;
        BoundMaterial = null;

        EndHover();

        LBL_MaterialName.Text = string.Empty;
        LBL_MaxStackSize.Text = string.Empty;
        LBL_BlocksNeeded.Text = string.Empty;
        LBL_TotalFormatted.Text = string.Empty;

        PBX_StateIcon.Image = null;
        PBX_StateIcon.Hide();

        PBX_MaterialIcon.Image?.Dispose();
        PBX_MaterialIcon.Image = null;
    }

    public void SuspendBinding()
    {
        CancelCurrentBinding();
        _bindingVersion++;
    }

    public void SetToolTipsEnabled(bool enabled)
    {
        if(TTP_Main.Active == enabled)
            return;

        if(!enabled)
            HideToolTips(this);

        TTP_Main.Active = enabled;
    }

    public void SetHoverEnabled(bool enabled)
    {
        if(_hoverEnabled == enabled)
            return;

        _hoverEnabled = enabled;

        if(!enabled)
            EndHover();
    }

    private async void MaterialControl_Load(object sender, EventArgs e)
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null || _hasBeenBound)
            return;

        await SetMaterialAsync(material);
    }

    private void MaterialControl_DoubleClick(object sender, EventArgs e)
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null)
            return;

        try
        {
            ProjectMaterialState previousState = material.State;

            switch(material.State)
            {
                case ProjectMaterialState.Missing:
                case ProjectMaterialState.Replaced:
                    MarkAsCollected(material);
                    break;

                case ProjectMaterialState.Collected:
                    RestorePreviousState(material);
                    break;

                case ProjectMaterialState.Ignored:
                default:
                    return;
            }

            if(ReferenceEquals(BoundMaterial, material))
                ApplyMaterialState();

            StateChanged?.Invoke(this, EventArgs.Empty);

            Log.Information("{LogContext} Material state changed by double click. ProjectId={ProjectId}, ItemId={ItemId}, PreviousState={PreviousState}, NewState={NewState}", LogContext, material.ProjectId, material.ItemId, previousState, material.State);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to change material state. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, material.ProjectId, material.ItemId);

            _ = MessageBox.Show($"The material state could not be changed.\n\n{exception.Message}", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void MarkAsCollected(ProjectMaterial material)
    {
        _projectMaterialService.MarkCompleted(material.ProjectId, material.ItemId);

        material.State = ProjectMaterialState.Collected;
        material.CollectedAmount = material.RequiredAmount;
    }

    private void RestorePreviousState(ProjectMaterial material)
    {
        if(!string.IsNullOrWhiteSpace(material.ReplacementItemId))
        {
            _projectMaterialService.MarkReplaced(material.ProjectId, material.ItemId, material.ReplacementItemId);

            material.State = ProjectMaterialState.Replaced;
            material.CollectedAmount = 0;
            return;
        }

        _projectMaterialService.MarkMissing(material.ProjectId, material.ItemId);

        material.State = ProjectMaterialState.Missing;
        material.CollectedAmount = 0;
    }

    private void HoverStart(object? sender, EventArgs e)
    {
        if(!_hoverEnabled || BoundMaterial is null || _isHovered)
            return;

        _isHovered = true;

        IBN_MoreOptions.Show();

        PNL_Background.BorderColor = GetStateColor();
    }

    private void HoverLeave(object? sender, EventArgs e)
    {
        if(!_isHovered)
            return;

        Rectangle visibleBounds = RectangleToScreen(ClientRectangle);

        if(Parent is Control parent)
            visibleBounds = Rectangle.Intersect(visibleBounds, parent.RectangleToScreen(parent.ClientRectangle));

        if(!visibleBounds.Contains(Cursor.Position))
            EndHover();
    }

    private void MouseRightClick(object? sender, MouseEventArgs e)
    {
        if(BoundMaterial is null || e.Button != MouseButtons.Right)
            return;

        UpdateContextMenuState();

        CMS_MaterialOptions.Show(Cursor.Position);
    }

    private void EndHover()
    {
        if(!_isHovered)
            return;

        _isHovered = false;

        IBN_MoreOptions.Hide();

        ApplyDefaultColors();
    }

    private async Task LoadItemDataAsync(ProjectMaterial material, int bindingVersion, CancellationToken cancellationToken)
    {
        var maxStackSize = await _itemDataProvider.GetMaxStackSizeAsync(material.DisplayItemId, cancellationToken);

        if(IsDisposed || cancellationToken.IsCancellationRequested || bindingVersion != _bindingVersion || !ReferenceEquals(BoundMaterial, material))
            return;

        material.MaxStackSize = maxStackSize;

        LBL_MaxStackSize.Text = $"Stack size: {material.MaxStackSize}";

        ApplyMaterialState();
    }

    private void FillMaterialData()
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null)
            return;

        LBL_MaxStackSize.Text = $"Stack size: {material.MaxStackSize}";
        LBL_BlocksNeeded.Text = $"Total: {material.RequiredAmount}";

        ApplyMaterialState();
    }

    private void ApplyMaterialState()
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null)
            return;

        ApplyDefaultColors();

        LBL_MaterialName.Text = GetMaterialDisplayName(material);

        switch(material.State)
        {
            case ProjectMaterialState.Missing:
                LBL_TotalFormatted.ForeColor = MissingColor;
                LBL_TotalFormatted.Text = GetMissingText(material);
                PBX_StateIcon.Image = null;
                PBX_StateIcon.Hide();
                RegisterToolTips(this, "Double click to mark this material as collected");
                break;

            case ProjectMaterialState.Replaced:
                LBL_TotalFormatted.ForeColor = ReplacedColor;
                LBL_TotalFormatted.Text = GetMissingText(material);
                PBX_StateIcon.Image = Properties.Resources.replaced_35px;
                PBX_StateIcon.Show();
                RegisterToolTips(this, "This material has been replaced");
                break;

            case ProjectMaterialState.Collected:
                LBL_TotalFormatted.ForeColor = CollectedColor;
                LBL_TotalFormatted.Text = "All collected!";
                PBX_StateIcon.Image = Properties.Resources.checked_35px;
                PBX_StateIcon.Show();
                RegisterToolTips(this, "Double click to mark this material as missing");
                break;

            case ProjectMaterialState.Ignored:
                LBL_TotalFormatted.ForeColor = IgnoredColor;
                LBL_TotalFormatted.Text = "Material Ignored";
                PBX_StateIcon.Image = Properties.Resources.ignored_35px;
                PBX_StateIcon.Show();
                RegisterToolTips(this, "This material is ignored");
                break;

            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private void ApplyDefaultColors()
    {
        PNL_Background.BorderColor = DefaultBorderColor;
    }

    private Color GetStateColor()
    {
        ProjectMaterial? material = BoundMaterial;

        return material is null
            ? DefaultColor
            : material.State switch
            {
                ProjectMaterialState.Collected => CollectedColor,
                ProjectMaterialState.Replaced => ReplacedColor,
                ProjectMaterialState.Ignored => IgnoredColor,
                ProjectMaterialState.Missing => MissingColor,
                _ => DefaultColor
            };
    }

    private static string GetMaterialDisplayName(ProjectMaterial material)
    {
        var displayName = ItemIdService.GetDisplayName(material.DisplayItemId);

        return displayName ?? material.DisplayItemId;
    }

    private static string GetMissingText(ProjectMaterial material)
    {
        var missingAmount = material.RemainingAmount;
        var stacks = missingAmount / material.MaxStackSize;
        var blocks = missingAmount % material.MaxStackSize;

        var stackText = stacks == 1 ? "Stack" : "Stacks";
        var blockText = blocks == 1 ? "Block" : "Blocks";

        return stacks > 0 && blocks > 0
            ? $"Missing: {stacks} {stackText} + {blocks} {blockText}"
            : stacks > 0
                ? $"Missing: {stacks} {stackText}"
                : $"Missing: {blocks} {blockText}";
    }

    private async Task LoadMaterialIconAsync(ProjectMaterial material, int bindingVersion, CancellationToken cancellationToken)
    {
        try
        {
            Image image = await _itemIconService.GetItemIconAsync(material.DisplayItemId, 64, cancellationToken);

            if(IsDisposed || cancellationToken.IsCancellationRequested || bindingVersion != _bindingVersion || !ReferenceEquals(BoundMaterial, material))
            {
                image.Dispose();
                return;
            }

            PBX_MaterialIcon.Image?.Dispose();
            PBX_MaterialIcon.Image = image;
            PBX_MaterialIcon.SizeMode = PictureBoxSizeMode.Zoom;
        }
        catch(OperationCanceledException)
        {
            throw;
        }
        catch(Exception exception)
        {
            Log.Debug(exception, "{LogContext} Failed to load material icon. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, material.ProjectId, material.DisplayItemId);

            if(IsDisposed || cancellationToken.IsCancellationRequested || bindingVersion != _bindingVersion || !ReferenceEquals(BoundMaterial, material))
                return;

            PBX_MaterialIcon.Image?.Dispose();
            PBX_MaterialIcon.Image = null;
        }
    }

    private void RegisterEvents(Control control)
    {
        control.MouseEnter += HoverStart;
        control.MouseLeave += HoverLeave;
        control.MouseDown += MouseRightClick;

        if(control != this && control is not Guna.UI2.WinForms.Guna2ImageButton)
            control.DoubleClick += MaterialControl_DoubleClick;

        foreach(Control child in control.Controls)
            RegisterEvents(child);
    }

    private void RegisterToolTips(Control control, string toolTip)
    {
        if(control != this && control is not Guna.UI2.WinForms.Guna2ImageButton)
            TTP_Main.SetToolTip(control, toolTip);

        foreach(Control child in control.Controls)
            RegisterToolTips(child, toolTip);
    }

    private void HideToolTips(Control control)
    {
        TTP_Main.Hide(control);

        foreach(Control child in control.Controls)
            HideToolTips(child);
    }

    private void IBN_MoreOptions_Click(object sender, EventArgs e)
    {
        if(BoundMaterial is null)
            return;

        UpdateContextMenuState();

        CMS_MaterialOptions.Show(IBN_MoreOptions, new Point(0, IBN_MoreOptions.Height));
    }

    private void UpdateContextMenuState()
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null)
            return;

        TMI_SetStateMissing.Visible = material.State != ProjectMaterialState.Missing;
        TMI_SetStateCollected.Visible = material.State != ProjectMaterialState.Collected;
        TMI_SetStateIgnore.Visible = material.State != ProjectMaterialState.Ignored;
        TMI_SetCollectedAmount.Visible = material.State is not ProjectMaterialState.Collected and not ProjectMaterialState.Ignored;
    }

    private void TMI_SetStateCollected_Click(object sender, EventArgs e)
    {
        SetMaterialState(ProjectMaterialState.Collected);
    }

    private void TMI_SetStateMissing_Click(object sender, EventArgs e)
    {
        SetMaterialState(ProjectMaterialState.Missing);
    }

    private void TMI_SetStateIgnored_Click(object sender, EventArgs e)
    {
        SetMaterialState(ProjectMaterialState.Ignored);
    }

    private void SetMaterialState(ProjectMaterialState state)
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null)
            return;

        ProjectMaterialState previousState = material.State;

        try
        {
            switch(state)
            {
                case ProjectMaterialState.Missing:
                    _projectMaterialService.MarkMissing(material.ProjectId, material.ItemId);

                    material.CollectedAmount = 0;
                    material.ReplacementItemId = null;
                    break;

                case ProjectMaterialState.Collected:
                    _projectMaterialService.MarkCompleted(material.ProjectId, material.ItemId);

                    material.CollectedAmount = material.RequiredAmount;
                    break;

                case ProjectMaterialState.Ignored:
                    _projectMaterialService.MarkIgnored(material.ProjectId, material.ItemId);

                    material.CollectedAmount = 0;
                    material.ReplacementItemId = null;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(state), state, null);
            }

            material.State = state;

            if(ReferenceEquals(BoundMaterial, material))
                ApplyMaterialState();

            StateChanged?.Invoke(this, EventArgs.Empty);

            Log.Information("{LogContext} Material state changed. ProjectId={ProjectId}, ItemId={ItemId}, PreviousState={PreviousState}, NewState={NewState}", LogContext, material.ProjectId, material.ItemId, previousState, material.State);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to change material state. ProjectId={ProjectId}, ItemId={ItemId}, RequestedState={RequestedState}", LogContext, material.ProjectId, material.ItemId, state);

            _ = MessageBox.Show($"The material state could not be changed.\n\n{exception.Message}", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void TMI_SetCollectedAmount_Click(object sender, EventArgs e)
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null || material.State == ProjectMaterialState.Ignored)
            return;

        using FRM_AdjustCollectedAmount form = new(material);

        if(form.ShowDialog(this) != DialogResult.OK)
        {
            Log.Debug("{LogContext} Collected amount adjustment cancelled. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, material.ProjectId, material.ItemId);

            return;
        }

        if(form.AmountChange == 0)
            return;

        var newCollectedAmount = Math.Clamp(material.CollectedAmount + form.AmountChange, 0, material.RequiredAmount);

        SetCollectedAmount(material, newCollectedAmount);
    }

    private void SetCollectedAmount(ProjectMaterial material, long collectedAmount)
    {
        try
        {
            var previousAmount = material.CollectedAmount;

            _projectMaterialService.UpdateCollectedAmount(material.ProjectId, material.ItemId, collectedAmount);

            material.CollectedAmount = collectedAmount;
            material.State = material.CollectedAmount >= material.RequiredAmount
                ? ProjectMaterialState.Collected
                : !string.IsNullOrWhiteSpace(material.ReplacementItemId)
                    ? ProjectMaterialState.Replaced
                    : ProjectMaterialState.Missing;

            if(ReferenceEquals(BoundMaterial, material))
                ApplyMaterialState();

            StateChanged?.Invoke(this, EventArgs.Empty);

            Log.Information("{LogContext} Collected amount changed. ProjectId={ProjectId}, ItemId={ItemId}, PreviousAmount={PreviousAmount}, NewAmount={NewAmount}", LogContext, material.ProjectId, material.ItemId, previousAmount, collectedAmount);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to change collected amount. ProjectId={ProjectId}, ItemId={ItemId}, RequestedAmount={RequestedAmount}", LogContext, material.ProjectId, material.ItemId, collectedAmount);

            _ = MessageBox.Show($"The collected amount could not be changed.\n\n{exception.Message}", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void TMI_ReplaceMaterial_Click(object sender, EventArgs e)
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null)
            return;

        try
        {
            using FRM_ReplaceMaterial form = new(material, _itemDataProvider, _itemIconService);

            if(form.ShowDialog(this) != DialogResult.OK)
            {
                Log.Debug("{LogContext} Material replacement cancelled. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, material.ProjectId, material.ItemId);

                return;
            }

            if(form.ResetRequested)
            {
                var previousReplacementItemId = material.ReplacementItemId;

                ResetReplacement(material);

                if(ReferenceEquals(BoundMaterial, material))
                    await SetMaterialAsync(material);

                StateChanged?.Invoke(this, EventArgs.Empty);

                Log.Information("{LogContext} Material replacement reset. ProjectId={ProjectId}, ItemId={ItemId}, PreviousReplacementItemId={PreviousReplacementItemId}", LogContext, material.ProjectId, material.ItemId, previousReplacementItemId);

                return;
            }

            if(string.IsNullOrWhiteSpace(form.ReplacementItemId))
                return;

            var replacementItemId = form.ReplacementItemId;

            _projectMaterialService.MarkReplaced(material.ProjectId, material.ItemId, replacementItemId);

            material.State = ProjectMaterialState.Replaced;
            material.ReplacementItemId = replacementItemId;
            material.CollectedAmount = 0;

            if(ReferenceEquals(BoundMaterial, material))
                await SetMaterialAsync(material);

            StateChanged?.Invoke(this, EventArgs.Empty);

            Log.Information("{LogContext} Material replaced. ProjectId={ProjectId}, ItemId={ItemId}, ReplacementItemId={ReplacementItemId}", LogContext, material.ProjectId, material.ItemId, replacementItemId);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to replace material. ProjectId={ProjectId}, ItemId={ItemId}", LogContext, material.ProjectId, material.ItemId);

            _ = MessageBox.Show($"The material could not be replaced.\n\n{exception.Message}", Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void CancelCurrentBinding()
    {
        if(_bindingCancellationTokenSource is null)
            return;

        _bindingCancellationTokenSource.Cancel();
        _bindingCancellationTokenSource.Dispose();
        _bindingCancellationTokenSource = null;
    }

    private void ResetReplacement(ProjectMaterial material)
    {
        _projectMaterialService.MarkMissing(material.ProjectId, material.ItemId);

        material.State = ProjectMaterialState.Missing;
        material.ReplacementItemId = null;
        material.CollectedAmount = 0;
    }

    private void MaterialControl_Disposed(object? sender, EventArgs e)
    {
        CancelCurrentBinding();

        _bindingVersion++;

        PBX_MaterialIcon.Image?.Dispose();
        PBX_MaterialIcon.Image = null;
    }

    private void TMI_RemoveMaterial_Click(object sender, EventArgs e)
    {
        ProjectMaterial? material = BoundMaterial;

        if(material is null)
            return;

        RemoveRequested?.Invoke(material);
    }
}