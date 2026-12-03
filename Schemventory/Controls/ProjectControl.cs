using Schemventory.Data;
using Schemventory.Data.EventArguments;
using Serilog;

namespace Schemventory;

public partial class ProjectControl : UserControl
{
    private const string LogContext = "(ProjectControl)";

    private readonly Project _project;
    private readonly System.Windows.Forms.Timer _hoverTimer;
    private bool _isHovered;

    public event EventHandler<ProjectControlEventArgs>? ControlClicked;
    public event EventHandler<ProjectControlEventArgs>? EditRequested;
    public event EventHandler<ProjectControlEventArgs>? DeleteRequested;
    public event EventHandler<ProjectControlEventArgs>? PinRequested;
    public event EventHandler<ProjectControlEventArgs>? DuplicateRequested;

    public ProjectControl(Project project)
    {
        InitializeComponent();

        _project = project;

        _hoverTimer = new System.Windows.Forms.Timer
        {
            Interval = 50
        };

        _hoverTimer.Tick += HoverTimer_Tick;
        Disposed += ProjectControl_Disposed;

        RegisterEvents(this);
    }

    private void ProjectControl_Load(object sender, EventArgs e)
    {
        LoadProjectData();
        Log.Debug("{LogContext} Project control initialised. ProjectId={ProjectId}, Name={ProjectName}", LogContext, _project.Id, _project.Name);
    }

    private void ControlClickedHandler(object? sender, EventArgs e)
    {
        Log.Debug("{LogContext} Project control clicked. ProjectId={ProjectId}", LogContext, _project.Id);
        ControlClicked?.Invoke(this, new ProjectControlEventArgs(_project));
    }

    private void HoverStart(object? sender, EventArgs e)
    {
        if(_isHovered)
            return;

        _isHovered = true;

        IBN_EditProject.Show();
        BTN_DuplicateProject.Show();
        IBN_DeleteProject.Show();
        IBN_PinProject.Show();
        PNL_Background.BorderColor = Color.FromArgb(162, 123, 90);
        UpdateProjectNameWidth();

        _hoverTimer.Start();
    }

    private void HoverTimer_Tick(object? sender, EventArgs e)
    {
        if(RectangleToScreen(ClientRectangle).Contains(Cursor.Position))
            return;

        EndHover();
    }

    private void EndHover()
    {
        _hoverTimer.Stop();
        _isHovered = false;

        IBN_EditProject.Hide();
        BTN_DuplicateProject.Hide();
        IBN_DeleteProject.Hide();
        IBN_PinProject.Visible = _project.IsPinned;
        PNL_Background.BorderColor = Color.FromArgb(103, 99, 99);
        UpdateProjectNameWidth();
    }

    private void UpdateProjectNameWidth()
    {
        var rightBoundary = _isHovered ? IBN_DeleteProject.Left : _project.IsPinned ? IBN_PinProject.Left : PNL_Background.ClientSize.Width;

        LBL_ProjectName.Width = Math.Max(0, rightBoundary - LBL_ProjectName.Left - LBL_ProjectName.Margin.Right);
    }

    private void LoadProjectData()
    {
        LBL_ProjectName.Text = _project.Name;
        LBL_SchematicPath.Text = string.IsNullOrWhiteSpace(_project.SchematicPath)
            ? "No schematic file"
            : _project.SchematicPath;

        DateTime createdAtLocal = ToLocalTime(_project.CreatedAtUtc);
        DateTime lastOpenedAtLocal = ToLocalTime(_project.LastOpenedAtUtc);

        LBL_CreatedAt.Text = $"Created: {createdAtLocal:dd.MM.yyyy HH:mm}";
        LBL_LastOpened.Text = $"Last opened: {lastOpenedAtLocal:dd.MM.yyyy HH:mm}";

        IBN_PinProject.Image = _project.IsPinned ? Properties.Resources.star_stage1_25px : Properties.Resources.star_stage0_25px;
        IBN_PinProject.Visible = _project.IsPinned || _isHovered;
        UpdateProjectNameWidth();

        if(string.IsNullOrWhiteSpace(_project.SchematicPath))
        {
            PBX_ProjectIcon.Image = Properties.Resources.create_project_50px;
            return;
        }

        var extension = Path.GetExtension(_project.SchematicPath);

        PBX_ProjectIcon.Image = extension.ToLowerInvariant() switch
        {
            ".litematic" => Properties.Resources.blueprint_50px,
            ".schem" => Properties.Resources.greenprint_50px,
            _ => null
        };
    }

    private static DateTime ToLocalTime(DateTime utcDateTime)
    {
        DateTime normalizedUtc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);

        return normalizedUtc.ToLocalTime();
    }

    private void RegisterEvents(Control control)
    {
        control.MouseEnter += HoverStart;

        if(control != this && control is not Guna.UI2.WinForms.Guna2ImageButton)
            control.Click += ControlClickedHandler;

        foreach(Control child in control.Controls)
            RegisterEvents(child);
    }

    private void IBN_EditProject_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Project edit requested. ProjectId={ProjectId}", LogContext, _project.Id);
        EditRequested?.Invoke(this, new ProjectControlEventArgs(_project));
    }

    private void IBN_DeleteProject_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Project deletion requested. ProjectId={ProjectId}", LogContext, _project.Id);
        DeleteRequested?.Invoke(this, new ProjectControlEventArgs(_project));
    }

    private void IBN_PinProject_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Project pin change requested. ProjectId={ProjectId}", LogContext, _project.Id);
        PinRequested?.Invoke(this, new ProjectControlEventArgs(_project));
    }

    private void BTN_DuplicateProject_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Project duplication requested. ProjectId={ProjectId}", LogContext, _project.Id);
        DuplicateRequested?.Invoke(this, new ProjectControlEventArgs(_project));
    }

    private void ProjectControl_Disposed(object? sender, EventArgs e)
    {
        _hoverTimer.Stop();
        _hoverTimer.Dispose();
    }

    public void RefreshProject()
    {
        LoadProjectData();
        Log.Debug("{LogContext} Project control refreshed. ProjectId={ProjectId}", LogContext, _project.Id);
    }
}
