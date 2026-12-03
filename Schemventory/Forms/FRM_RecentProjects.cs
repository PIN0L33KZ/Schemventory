using Schemventory.App;
using Schemventory.Data;
using Schemventory.Data.EventArguments;
using Schemventory.Forms;
using Schemventory.Services;
using Serilog;

namespace Schemventory;

public partial class FRM_RecentProjects : Form
{
    private const string LogContext = "(FRM_RecentProjects)";
    private const string WindowName = $"Recent projects - {Constants.AppName}";

    private readonly DatabaseService _databaseService;
    private readonly ProjectService _projectService;
    private readonly ProjectPersistenceService _projectPersistenceService;
    private readonly ItemIconService _itemIconService;
    private readonly ItemDataProvider _itemDataProvider;
    private readonly DiscordPresenceService _discordPresenceService;

    public FRM_RecentProjects(DatabaseService databaseService, ItemIconService itemIconService, ItemDataProvider itemDataProvider, DiscordPresenceService discordPresenceService)
    {
        InitializeComponent();

        Text = WindowName;
        LBL_AppTitle.Text = Constants.AppName;
        LBL_AppVersion.Text = $"Version: {Application.ProductVersion}";

        _databaseService = databaseService;
        _projectService = new ProjectService(databaseService);
        _projectPersistenceService = new ProjectPersistenceService(databaseService);
        _itemIconService = itemIconService;
        _itemDataProvider = itemDataProvider;
        _discordPresenceService = discordPresenceService;
    }

    private void FRM_RecentProjects_Load(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Recent projects window opened.", LogContext);
        LoadProjects();
    }

    private void BTN_CloseApp_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Application close requested.", LogContext);
        Application.Exit();
    }

    private void BTN_NewProject_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} New project dialog requested.", LogContext);

        using FRM_NewProject newProjectForm = new(_databaseService);

        if(newProjectForm.ShowDialog() == DialogResult.OK && newProjectForm.CreatedProject is Project project)
        {
            Log.Debug("{LogContext} New project dialog completed successfully.", LogContext);
            OpenProject(project);
        }
        else
        {
            Log.Debug("{LogContext} New project dialog cancelled.", LogContext);
        }
    }

    private void LoadProjects()
    {
        Log.Debug("{LogContext} Loading recent projects.", LogContext);

        PNL_RecentProjectControls.SuspendLayout();

        try
        {
            DisposeProjectControls();
            List<ProjectControl> projectControls = GetProjectControls();

            if(projectControls.Count > 0)
            {
                PNL_RecentProjectControls.Show();
                LBL_NoProjectsWarn.Hide();
                PNL_RecentProjectControls.Controls.AddRange([.. projectControls]);
            }
            else
            {
                PNL_RecentProjectControls.Hide();
                LBL_NoProjectsWarn.Show();
            }

            Log.Debug("{LogContext} Recent projects loaded. Count={Count}", LogContext, projectControls.Count);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to load recent projects.", LogContext);
            throw;
        }
        finally
        {
            PNL_RecentProjectControls.ResumeLayout();
        }
    }

    private void DisposeProjectControls()
    {
        while(PNL_RecentProjectControls.Controls.Count > 0)
        {
            Control control = PNL_RecentProjectControls.Controls[0];

            PNL_RecentProjectControls.Controls.RemoveAt(0);
            control.Dispose();
        }
    }

    private List<ProjectControl> GetProjectControls()
    {
        List<ProjectControl> projectControls = [];
        IReadOnlyCollection<Project> projects = _projectService.GetAll();

        foreach(Project project in projects)
        {
            ProjectControl projectControl = new(project)
            {
                Width = PNL_RecentProjectControls.Width - 25
            };

            projectControl.ControlClicked += ProjectControl_ControlClicked;
            projectControl.EditRequested += ProjectControl_EditRequested;
            projectControl.DeleteRequested += ProjectControl_DeleteRequested;
            projectControl.PinRequested += ProjectControl_PinRequested;
            projectControl.DuplicateRequested += ProjectControl_DuplicateRequested;

            projectControls.Add(projectControl);
        }

        return projectControls;
    }

    private void OpenProject(Project project)
    {
        Log.Debug("{LogContext} Project opened. ProjectId={ProjectId}, Name={ProjectName}", LogContext, project.Id, project.Name);

        try
        {
            project.LastOpenedAtUtc = DateTime.UtcNow;
            _projectService.UpdateLastOpened(project.Id);

            Hide();

            using FRM_MaterialList materialListForm = new(_databaseService, project, _itemIconService, _itemDataProvider);

            _discordPresenceService.UpdatePresenceForProject(project.Name);

            try
            {
                _ = materialListForm.ShowDialog();
            }
            finally
            {
                _discordPresenceService.UpdatePresence(Constants.DiscordRecentProjectsDetails);
            }

            Show();

            Log.Debug("{LogContext} Returned from material list. ProjectId={ProjectId}", LogContext, project.Id);

            LoadProjects();
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to open project. ProjectId={ProjectId}, Name={ProjectName}", LogContext, project.Id, project.Name);
            throw;
        }
    }

    private void ProjectControl_ControlClicked(object? sender, ProjectControlEventArgs e)
    {
        OpenProject(e.Project);
    }

    private void ProjectControl_EditRequested(object? sender, ProjectControlEventArgs e)
    {
        Log.Debug("{LogContext} Project edit requested. ProjectId={ProjectId}, Name={ProjectName}", LogContext, e.Project.Id, e.Project.Name);

        using FRM_NewProject editProjectForm = new(_databaseService, e.Project);

        if(editProjectForm.ShowDialog() != DialogResult.OK)
        {
            Log.Debug("{LogContext} Project edit cancelled. ProjectId={ProjectId}", LogContext, e.Project.Id);
            return;
        }

        Log.Information("{LogContext} Project edited. ProjectId={ProjectId}", LogContext, e.Project.Id);
        LoadProjects();
    }

    private void ProjectControl_PinRequested(object? sender, ProjectControlEventArgs e)
    {
        var isPinned = !e.Project.IsPinned;

        try
        {
            _projectService.SetPinned(e.Project.Id, isPinned);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to update project pin state. ProjectId={ProjectId}", LogContext, e.Project.Id);
            _ = MessageBox.Show($"The project pin state could not be updated.\n\n{exception.Message}", WindowName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        e.Project.IsPinned = isPinned;
        LoadProjects();
    }

    private void ProjectControl_DuplicateRequested(object? sender, ProjectControlEventArgs e)
    {
        Log.Debug("{LogContext} Project duplication requested. ProjectId={ProjectId}, Name={ProjectName}", LogContext, e.Project.Id, e.Project.Name);

        DialogResult result = MessageBox.Show(this, $"Do you want to duplicate '{e.Project.Name}'?\n\nInclude the current material collection progress?\n\nYes - Duplicate with current progress.\nNo - Duplicate with reset progress.", $"Duplicate project - {Constants.AppName}", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button3);

        if(result != DialogResult.Yes && result != DialogResult.No)
            return;

        Project duplicate;

        try
        {
            duplicate = _projectPersistenceService.Duplicate(e.Project.Id, result == DialogResult.Yes);
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to duplicate project. ProjectId={ProjectId}", LogContext, e.Project.Id);
            _ = MessageBox.Show(this, $"The project could not be duplicated.\n\n{exception.Message}", WindowName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Log.Information("{LogContext} Project duplicated. SourceProjectId={SourceProjectId}, DuplicateProjectId={DuplicateProjectId}, Name={ProjectName}", LogContext, e.Project.Id, duplicate.Id, duplicate.Name);

        try
        {
            LoadProjects();
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to refresh recent projects after duplication. ProjectId={ProjectId}", LogContext, duplicate.Id);
            _ = MessageBox.Show(this, $"The project was duplicated, but the project list could not be refreshed. Reopen Schemventory to view the copy.\n\n{exception.Message}", WindowName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ProjectControl_DeleteRequested(object? sender, ProjectControlEventArgs e)
    {
        Log.Debug("{LogContext} Project deletion requested. ProjectId={ProjectId}, Name={ProjectName}", LogContext, e.Project.Id, e.Project.Name);

        DialogResult result = MessageBox.Show($"Do you really want to delete project '{e.Project.Name}'?", $"Delete project - {Constants.AppName}", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

        if(result != DialogResult.Yes)
        {
            Log.Debug("{LogContext} Project deletion cancelled. ProjectId={ProjectId}", LogContext, e.Project.Id);
            return;
        }

        try
        {
            _projectService.Delete(e.Project.Id);
            Log.Information("{LogContext} Project deleted. ProjectId={ProjectId}, Name={ProjectName}", LogContext, e.Project.Id, e.Project.Name);
            LoadProjects();
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to delete project. ProjectId={ProjectId}, Name={ProjectName}", LogContext, e.Project.Id, e.Project.Name);
            throw;
        }
    }
}
