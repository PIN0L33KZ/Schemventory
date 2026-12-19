using Schemventory.App;
using Schemventory.Data;
using Schemventory.Services;
using Serilog;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Schemventory.Forms;

public partial class FRM_NewProject : Form
{
    private const string LogContext = "(FRM_NewProject)";

    private const string ProjectNameBeautifyPattern = @"[\s_-]+|(?<=[\p{Ll}\p{Nd}])(?=\p{Lu})|(?<=\p{Lu})(?=\p{Lu}\p{Ll})";

    private readonly ProjectPersistenceService _projectPersistenceService;
    private readonly MaterialImportService _materialImportService;
    private readonly Project? _currentProject;

    public Project? CreatedProject { get; private set; }

    private bool IsEditMode => _currentProject is not null;

    private string WindowName => IsEditMode ? $"Update project - {Constants.AppName}" : $"New project - {Constants.AppName}";

    public FRM_NewProject(DatabaseService databaseService, Project? project = null)
    {
        InitializeComponent();

        _projectPersistenceService = new ProjectPersistenceService(databaseService);
        _materialImportService = new MaterialImportService();
        _currentProject = project;
    }

    private void FRM_NewProject_Load(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Project dialog opened. EditMode={EditMode}, ProjectId={ProjectId}", LogContext, IsEditMode, _currentProject?.Id);

        ConfigureForm();

        if(IsEditMode)
            LoadProjectData();
        else
            UpdateControls();
    }

    private void ConfigureForm()
    {
        Text = WindowName;
        BTN_CreateProject.Text = IsEditMode ? "Update project" : "Create project";
    }

    private void LoadProjectData()
    {
        if(_currentProject is null)
            return;

        var hasSchematic = !string.IsNullOrWhiteSpace(_currentProject.SchematicPath);

        TBX_ProjectName.Text = _currentProject.Name;
        TBX_SchematicFilePath.Text = _currentProject.SchematicPath ?? string.Empty;

        RBN_TypeSchematic.Checked = hasSchematic;
        RBN_TypeEmpty.Checked = !hasSchematic;

        UpdateControls();

        Log.Debug("{LogContext} Existing project data loaded. ProjectId={ProjectId}, HasSchematic={HasSchematic}", LogContext, _currentProject.Id, hasSchematic);
    }

    private void BTN_CreateProject_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Project save requested. EditMode={EditMode}", LogContext, IsEditMode);

        if(!ValidateInput())
            return;

        try
        {
            if(IsEditMode)
            {
                if(!UpdateProject())
                    return;
            }
            else
            {
                CreateProject();
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch(Exception exception)
        {
            Log.Error(exception, "{LogContext} Failed to save project. EditMode={EditMode}, ProjectId={ProjectId}", LogContext, IsEditMode, _currentProject?.Id);

            _ = MessageBox.Show($"The project could not be saved.\n\n{exception.Message}", WindowName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void CreateProject()
    {
        var useSchematic = RBN_TypeSchematic.Checked;
        var schematicPath = useSchematic ? TBX_SchematicFilePath.Text.Trim() : null;

        Project project = new()
        {
            Id = Guid.NewGuid(),
            Name = TBX_ProjectName.Text.Trim(),
            SchematicPath = schematicPath,
            CreatedAtUtc = DateTime.UtcNow,
            LastOpenedAtUtc = DateTime.UtcNow
        };

        IReadOnlyCollection<MaterialEntry> materials = [];

        if(schematicPath is not null)
            materials = _materialImportService.ReadMaterialList(schematicPath);

        _projectPersistenceService.Create(project, materials);

        CreatedProject = project;

        Log.Information("{LogContext} Project created. ProjectId={ProjectId}, CreationMode={CreationMode}, MaterialCount={MaterialCount}", LogContext, project.Id, useSchematic ? "Schematic" : "Empty", materials.Count);
    }

    private bool UpdateProject()
    {
        if(_currentProject is null)
            return false;

        var useSchematic = RBN_TypeSchematic.Checked;
        var newName = TBX_ProjectName.Text.Trim();
        var newSchematicPath = useSchematic ? TBX_SchematicFilePath.Text.Trim() : null;
        var schematicChanged = !string.Equals(_currentProject.SchematicPath, newSchematicPath, StringComparison.OrdinalIgnoreCase);

        Log.Debug("{LogContext} Updating project. ProjectId={ProjectId}, SchematicChanged={SchematicChanged}", LogContext, _currentProject.Id, schematicChanged);

        if(schematicChanged && !ConfirmSchematicChange(newSchematicPath))
            return false;

        IReadOnlyCollection<MaterialEntry>? materials = null;

        if(schematicChanged)
        {
            materials = newSchematicPath is null
                ? []
                : _materialImportService.ReadMaterialList(newSchematicPath);
        }

        var previousName = _currentProject.Name;
        var previousSchematicPath = _currentProject.SchematicPath;

        _currentProject.Name = newName;
        _currentProject.SchematicPath = newSchematicPath;

        try
        {
            _projectPersistenceService.Update(_currentProject, materials);
        }
        catch
        {
            _currentProject.Name = previousName;
            _currentProject.SchematicPath = previousSchematicPath;
            throw;
        }

        Log.Information("{LogContext} Project updated. ProjectId={ProjectId}", LogContext, _currentProject.Id);

        return true;
    }

    private bool ConfirmSchematicChange(string? newSchematicPath)
    {
        if(_currentProject is null)
            return false;

        var hadSchematic = !string.IsNullOrWhiteSpace(_currentProject.SchematicPath);
        var willHaveSchematic = !string.IsNullOrWhiteSpace(newSchematicPath);

        var message = hadSchematic && willHaveSchematic
            ? "The schematic file has changed.\n\n" +
                "Changing the schematic will replace the current material list, including manually added materials.\n\n" +
                "Do you want to continue?"
            : hadSchematic
                ? "The schematic file will be removed.\n\n" +
                  "Removing the schematic will clear the current material list, including manually added materials.\n\n" +
                  "Do you want to continue?"
                : "A schematic file will be added to this project.\n\n" +
                  "Adding a schematic will replace the current material list, including manually added materials.\n\n" +
                  "Do you want to continue?";

        DialogResult result = MessageBox.Show(message, $"Change schematic - {Constants.AppName}", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

        if(result == DialogResult.Yes)
            return true;

        Log.Debug("{LogContext} Project update cancelled because schematic change was not confirmed. ProjectId={ProjectId}", LogContext, _currentProject.Id);

        return false;
    }

    private void BTN_SelectSchematicFilePath_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Schematic file selection requested.", LogContext);

        using OpenFileDialog openFileDialog = GetSchematicOpenFileDialog();

        if(openFileDialog.ShowDialog() != DialogResult.OK)
        {
            Log.Debug("{LogContext} Schematic file selection cancelled.", LogContext);
            return;
        }

        TBX_SchematicFilePath.Text = openFileDialog.FileName;
        TBX_SchematicFilePath.SelectionStart = 0;
        TBX_SchematicFilePath.SelectionLength = TBX_SchematicFilePath.TextLength;
        TBX_SchematicFilePath.ScrollToCaret();

        if(string.IsNullOrWhiteSpace(TBX_ProjectName.Text))
        {
            var fileName = Path.GetFileNameWithoutExtension(openFileDialog.FileName);
            var projectName = Regex.Replace(fileName, ProjectNameBeautifyPattern, " ").Trim();
            TBX_ProjectName.Text = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(projectName);
        }

        Log.Debug("{LogContext} Schematic file selected. Path={Path}", LogContext, openFileDialog.FileName);
    }

    private static OpenFileDialog GetSchematicOpenFileDialog()
    {
        return new OpenFileDialog
        {
            Title = "Select schematic file",
            Filter = "Supported schematic files (*.litematic;*.schem)|*.litematic;*.schem|Litematic files (*.litematic)|*.litematic|Sponge schematic files (*.schem)|*.schem",
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false
        };
    }

    private bool ValidateInput()
    {
        var projectName = TBX_ProjectName.Text.Trim();

        if(string.IsNullOrWhiteSpace(projectName))
        {
            Log.Warning("{LogContext} Project validation failed: project name is empty.", LogContext);

            _ = MessageBox.Show("Project name cannot be empty.", WindowName, MessageBoxButtons.OK, MessageBoxIcon.Error);

            return false;
        }

        if(RBN_TypeEmpty.Checked)
            return true;

        var schematicFilePath = TBX_SchematicFilePath.Text.Trim();

        if(string.IsNullOrWhiteSpace(schematicFilePath))
        {
            Log.Warning("{LogContext} Project validation failed: schematic file path is empty.", LogContext);

            _ = MessageBox.Show("Schematic file path cannot be empty.", WindowName, MessageBoxButtons.OK, MessageBoxIcon.Error);

            return false;
        }

        var schematicChanged = !IsEditMode ||
                               _currentProject is null ||
                               !string.Equals(_currentProject.SchematicPath, schematicFilePath, StringComparison.OrdinalIgnoreCase);

        if(!schematicChanged)
            return true;

        if(!File.Exists(schematicFilePath))
        {
            Log.Warning("{LogContext} Project validation failed: schematic file does not exist. Path={Path}", LogContext, schematicFilePath);

            _ = MessageBox.Show("Schematic file does not exist.", WindowName, MessageBoxButtons.OK, MessageBoxIcon.Error);

            return false;
        }

        var extension = Path.GetExtension(schematicFilePath);

        if(!extension.Equals(".litematic", StringComparison.OrdinalIgnoreCase) &&
           !extension.Equals(".schem", StringComparison.OrdinalIgnoreCase))
        {
            Log.Warning("{LogContext} Project validation failed: unsupported schematic format. Extension={Extension}", LogContext, extension);

            _ = MessageBox.Show("The selected file format is not supported.", WindowName, MessageBoxButtons.OK, MessageBoxIcon.Error);

            return false;
        }

        return true;
    }

    private void BTN_Cancel_Click(object sender, EventArgs e)
    {
        Log.Debug("{LogContext} Project dialog cancelled. EditMode={EditMode}, ProjectId={ProjectId}", LogContext, IsEditMode, _currentProject?.Id);

        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void UpdateControls()
    {
        var schematicRequired = RBN_TypeSchematic.Checked;

        TBX_SchematicFilePath.Enabled = schematicRequired;
        BTN_SelectSchematicFilePath.Enabled = schematicRequired;
        TBX_SchematicFilePath.PlaceholderText = schematicRequired
            ? "Select a schematic file..."
            : "No schematic file required";
    }

    private void RBN_TypeSchematic_CheckedChanged(object sender, EventArgs e)
    {
        UpdateControls();
    }

    private void RBN_TypeEmpty_CheckedChanged(object sender, EventArgs e)
    {
        UpdateControls();
    }

    private void FRM_NewProject_KeyDown(object sender, KeyEventArgs e)
    {
        if(e.KeyCode == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}