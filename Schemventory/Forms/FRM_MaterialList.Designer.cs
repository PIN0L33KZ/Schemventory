namespace Schemventory.Forms;

partial class FRM_MaterialList
{
    /// <summary>
    /// Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    /// Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
        if(disposing && (components != null))
        {
            components.Dispose();
        }

        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    /// Required method for Designer support - do not modify
    /// the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        Guna.UI2.WinForms.Suite.CustomizableEdges customizableEdges3 = new Guna.UI2.WinForms.Suite.CustomizableEdges();
        Guna.UI2.WinForms.Suite.CustomizableEdges customizableEdges4 = new Guna.UI2.WinForms.Suite.CustomizableEdges();
        Guna.UI2.WinForms.Suite.CustomizableEdges customizableEdges1 = new Guna.UI2.WinForms.Suite.CustomizableEdges();
        Guna.UI2.WinForms.Suite.CustomizableEdges customizableEdges2 = new Guna.UI2.WinForms.Suite.CustomizableEdges();
        Guna.UI2.WinForms.Suite.CustomizableEdges customizableEdges5 = new Guna.UI2.WinForms.Suite.CustomizableEdges();
        Guna.UI2.WinForms.Suite.CustomizableEdges customizableEdges6 = new Guna.UI2.WinForms.Suite.CustomizableEdges();
        Guna.UI2.WinForms.Suite.CustomizableEdges customizableEdges7 = new Guna.UI2.WinForms.Suite.CustomizableEdges();
        Guna.UI2.WinForms.Suite.CustomizableEdges customizableEdges8 = new Guna.UI2.WinForms.Suite.CustomizableEdges();
        System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FRM_MaterialList));
        PNL_ProjectInfo = new Guna.UI2.WinForms.Guna2Panel();
        TLP_LayoutTop = new TableLayoutPanel();
        TBX_SearchFilter = new Guna.UI2.WinForms.Guna2TextBox();
        LBL_ProjectName = new Label();
        LBL_TotalBlocks = new Label();
        LBL_DifferentMaterialsCount = new Label();
        PNL_MaterialList = new Schemventory.Controls.VirtualMaterialPanel();
        VSB_Main = new Guna.UI2.WinForms.Guna2VScrollBar();
        TMR_ScrollUpdate = new System.Windows.Forms.Timer(components);
        TMR_SearchDebounce = new System.Windows.Forms.Timer(components);
        IBN_About = new Guna.UI2.WinForms.Guna2ImageButton();
        TTP_Main = new ToolTip(components);
        BTN_AddMaterial = new Guna.UI2.WinForms.Guna2ImageButton();
        BTN_Undo = new Guna.UI2.WinForms.Guna2ImageButton();
        BTN_Redo = new Guna.UI2.WinForms.Guna2ImageButton();
        LBL_FilterWarn = new Label();
        FPN_Ignored = new Schemventory.Controls.FilterPanel();
        FPN_Collected = new Schemventory.Controls.FilterPanel();
        FPN_Replaced = new Schemventory.Controls.FilterPanel();
        FPN_Missing = new Schemventory.Controls.FilterPanel();
        PNL_ProjectInfo.SuspendLayout();
        TLP_LayoutTop.SuspendLayout();
        SuspendLayout();
        // 
        // PNL_ProjectInfo
        // 
        PNL_ProjectInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        PNL_ProjectInfo.BackColor = Color.Transparent;
        PNL_ProjectInfo.BorderColor = Color.FromArgb(103, 99, 99);
        PNL_ProjectInfo.BorderRadius = 5;
        PNL_ProjectInfo.BorderThickness = 2;
        PNL_ProjectInfo.Controls.Add(TLP_LayoutTop);
        PNL_ProjectInfo.CustomizableEdges = customizableEdges3;
        PNL_ProjectInfo.FillColor = Color.FromArgb(58, 55, 55);
        PNL_ProjectInfo.Location = new Point(12, 12);
        PNL_ProjectInfo.Name = "PNL_ProjectInfo";
        PNL_ProjectInfo.ShadowDecoration.CustomizableEdges = customizableEdges4;
        PNL_ProjectInfo.Size = new Size(975, 55);
        PNL_ProjectInfo.TabIndex = 0;
        PNL_ProjectInfo.UseTransparentBackground = true;
        // 
        // TLP_LayoutTop
        // 
        TLP_LayoutTop.ColumnCount = 3;
        TLP_LayoutTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        TLP_LayoutTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
        TLP_LayoutTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        TLP_LayoutTop.Controls.Add(TBX_SearchFilter, 1, 0);
        TLP_LayoutTop.Controls.Add(LBL_ProjectName, 2, 0);
        TLP_LayoutTop.Controls.Add(LBL_TotalBlocks, 0, 0);
        TLP_LayoutTop.Controls.Add(LBL_DifferentMaterialsCount, 0, 1);
        TLP_LayoutTop.Dock = DockStyle.Fill;
        TLP_LayoutTop.GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
        TLP_LayoutTop.Location = new Point(0, 0);
        TLP_LayoutTop.Margin = new Padding(0);
        TLP_LayoutTop.Name = "TLP_LayoutTop";
        TLP_LayoutTop.Padding = new Padding(10, 4, 10, 4);
        TLP_LayoutTop.RowCount = 2;
        TLP_LayoutTop.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        TLP_LayoutTop.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        TLP_LayoutTop.Size = new Size(975, 55);
        TLP_LayoutTop.TabIndex = 0;
        // 
        // TBX_SearchFilter
        // 
        TBX_SearchFilter.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        TBX_SearchFilter.Animated = true;
        TBX_SearchFilter.BackColor = Color.Transparent;
        TBX_SearchFilter.BorderColor = Color.FromArgb(103, 99, 99);
        TBX_SearchFilter.BorderRadius = 5;
        TBX_SearchFilter.BorderThickness = 2;
        TBX_SearchFilter.CustomizableEdges = customizableEdges1;
        TBX_SearchFilter.DefaultText = "";
        TBX_SearchFilter.DisabledState.BorderColor = Color.FromArgb(80, 76, 76);
        TBX_SearchFilter.DisabledState.FillColor = Color.FromArgb(80, 76, 76);
        TBX_SearchFilter.DisabledState.ForeColor = Color.FromArgb(151, 148, 148);
        TBX_SearchFilter.DisabledState.PlaceholderForeColor = Color.FromArgb(80, 76, 76);
        TBX_SearchFilter.FillColor = Color.FromArgb(80, 76, 76);
        TBX_SearchFilter.FocusedState.BorderColor = Color.FromArgb(162, 123, 90);
        TBX_SearchFilter.Font = new Font("Leelawadee UI", 11.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
        TBX_SearchFilter.ForeColor = Color.FromArgb(235, 234, 234);
        TBX_SearchFilter.HoverState.BorderColor = Color.FromArgb(194, 165, 142);
        TBX_SearchFilter.IconLeft = Properties.Resources.search_25px;
        TBX_SearchFilter.IconLeftSize = new Size(25, 25);
        TBX_SearchFilter.Location = new Point(331, 11);
        TBX_SearchFilter.Margin = new Padding(3, 4, 3, 4);
        TBX_SearchFilter.Name = "TBX_SearchFilter";
        TBX_SearchFilter.PlaceholderForeColor = Color.FromArgb(151, 148, 148);
        TBX_SearchFilter.PlaceholderText = "Search materials";
        TLP_LayoutTop.SetRowSpan(TBX_SearchFilter, 2);
        TBX_SearchFilter.SelectedText = "";
        TBX_SearchFilter.ShadowDecoration.CustomizableEdges = customizableEdges2;
        TBX_SearchFilter.Size = new Size(312, 33);
        TBX_SearchFilter.TabIndex = 0;
        TBX_SearchFilter.TextChanged += TBX_SearchFilter_TextChanged;
        // 
        // LBL_ProjectName
        // 
        LBL_ProjectName.AutoEllipsis = true;
        LBL_ProjectName.Dock = DockStyle.Fill;
        LBL_ProjectName.Font = new Font("Leelawadee UI", 20.25F, FontStyle.Bold, GraphicsUnit.Point, 0);
        LBL_ProjectName.ForeColor = Color.FromArgb(162, 123, 90);
        LBL_ProjectName.Location = new Point(646, 4);
        LBL_ProjectName.Margin = new Padding(0);
        LBL_ProjectName.Name = "LBL_ProjectName";
        TLP_LayoutTop.SetRowSpan(LBL_ProjectName, 2);
        LBL_ProjectName.Size = new Size(319, 47);
        LBL_ProjectName.TabIndex = 0;
        LBL_ProjectName.Text = "Project name";
        LBL_ProjectName.TextAlign = ContentAlignment.MiddleRight;
        // 
        // LBL_TotalBlocks
        // 
        LBL_TotalBlocks.AutoEllipsis = true;
        LBL_TotalBlocks.Dock = DockStyle.Fill;
        LBL_TotalBlocks.Font = new Font("Leelawadee UI", 11.25F, FontStyle.Bold);
        LBL_TotalBlocks.ForeColor = Color.FromArgb(235, 234, 234);
        LBL_TotalBlocks.Location = new Point(10, 4);
        LBL_TotalBlocks.Margin = new Padding(0);
        LBL_TotalBlocks.Name = "LBL_TotalBlocks";
        LBL_TotalBlocks.Size = new Size(318, 23);
        LBL_TotalBlocks.TabIndex = 0;
        LBL_TotalBlocks.Text = "Total block count: BlockCount";
        LBL_TotalBlocks.TextAlign = ContentAlignment.MiddleLeft;
        TTP_Main.SetToolTip(LBL_TotalBlocks, "Amount of total blocks used in this project");
        // 
        // LBL_DifferentMaterialsCount
        // 
        LBL_DifferentMaterialsCount.AutoEllipsis = true;
        LBL_DifferentMaterialsCount.Dock = DockStyle.Fill;
        LBL_DifferentMaterialsCount.Font = new Font("Leelawadee UI", 11.25F, FontStyle.Bold);
        LBL_DifferentMaterialsCount.ForeColor = Color.FromArgb(235, 234, 234);
        LBL_DifferentMaterialsCount.Location = new Point(10, 27);
        LBL_DifferentMaterialsCount.Margin = new Padding(0);
        LBL_DifferentMaterialsCount.Name = "LBL_DifferentMaterialsCount";
        LBL_DifferentMaterialsCount.Size = new Size(318, 24);
        LBL_DifferentMaterialsCount.TabIndex = 0;
        LBL_DifferentMaterialsCount.Text = "Different material count: DifferentMaterial";
        LBL_DifferentMaterialsCount.TextAlign = ContentAlignment.MiddleLeft;
        TTP_Main.SetToolTip(LBL_DifferentMaterialsCount, "Amount of different materials used in this project");
        // 
        // PNL_MaterialList
        // 
        PNL_MaterialList.AllowDrop = true;
        PNL_MaterialList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        PNL_MaterialList.BackColor = Color.FromArgb(38, 34, 34);
        PNL_MaterialList.Location = new Point(12, 128);
        PNL_MaterialList.Name = "PNL_MaterialList";
        PNL_MaterialList.Size = new Size(967, 415);
        PNL_MaterialList.TabIndex = 0;
        PNL_MaterialList.TabStop = true;
        PNL_MaterialList.ReorderRequested += PNL_MaterialList_ReorderRequested;
        PNL_MaterialList.DragDrop += MaterialList_DragDrop;
        PNL_MaterialList.DragEnter += MaterialList_DragOver;
        PNL_MaterialList.DragOver += MaterialList_DragOver;
        // 
        // VSB_Main
        // 
        VSB_Main.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
        VSB_Main.BackColor = Color.Transparent;
        VSB_Main.BorderRadius = 5;
        VSB_Main.FillColor = Color.FromArgb(80, 76, 76);
        VSB_Main.InUpdate = false;
        VSB_Main.LargeChange = 10;
        VSB_Main.Location = new Point(981, 128);
        VSB_Main.Name = "VSB_Main";
        VSB_Main.ScrollbarSize = 18;
        VSB_Main.Size = new Size(18, 415);
        VSB_Main.TabIndex = 0;
        VSB_Main.TabStop = false;
        VSB_Main.ThumbColor = Color.FromArgb(103, 99, 99);
        VSB_Main.ThumbSize = 5F;
        VSB_Main.ThumbStyle = Guna.UI2.WinForms.Enums.ThumbStyle.Inset;
        VSB_Main.Visible = false;
        VSB_Main.Scroll += VSB_Main_Scroll;
        // 
        // TMR_ScrollUpdate
        // 
        TMR_ScrollUpdate.Interval = 30;
        TMR_ScrollUpdate.Tick += TMR_ScrollUpdate_Tick;
        // 
        // TMR_SearchDebounce
        // 
        TMR_SearchDebounce.Interval = 250;
        TMR_SearchDebounce.Tick += TMR_SearchDebounce_Tick;
        // 
        // IBN_About
        // 
        IBN_About.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        IBN_About.CheckedState.ImageSize = new Size(64, 64);
        IBN_About.Cursor = Cursors.Hand;
        IBN_About.HoverState.ImageSize = new Size(25, 25);
        IBN_About.Image = Properties.Resources.about_25px;
        IBN_About.ImageOffset = new Point(0, 0);
        IBN_About.ImageRotate = 0F;
        IBN_About.ImageSize = new Size(25, 25);
        IBN_About.Location = new Point(969, 549);
        IBN_About.Name = "IBN_About";
        IBN_About.PressedState.ImageSize = new Size(30, 30);
        IBN_About.ShadowDecoration.CustomizableEdges = customizableEdges5;
        IBN_About.Size = new Size(30, 30);
        IBN_About.TabIndex = 5;
        TTP_Main.SetToolTip(IBN_About, "About this software");
        IBN_About.Click += IBN_About_Click;
        // 
        // TTP_Main
        // 
        TTP_Main.AutomaticDelay = 200;
        TTP_Main.AutoPopDelay = 99999;
        TTP_Main.BackColor = Color.FromArgb(38, 34, 34);
        TTP_Main.ForeColor = Color.FromArgb(235, 234, 234);
        TTP_Main.InitialDelay = 200;
        TTP_Main.ReshowDelay = 0;
        TTP_Main.ToolTipIcon = ToolTipIcon.Info;
        TTP_Main.ToolTipTitle = "Information";
        // 
        // BTN_AddMaterial
        // 
        BTN_AddMaterial.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        BTN_AddMaterial.BackColor = Color.Transparent;
        BTN_AddMaterial.CheckedState.ImageSize = new Size(64, 64);
        BTN_AddMaterial.Cursor = Cursors.Hand;
        BTN_AddMaterial.HoverState.ImageSize = new Size(25, 25);
        BTN_AddMaterial.Image = Properties.Resources.add_material_25px;
        BTN_AddMaterial.ImageOffset = new Point(0, 0);
        BTN_AddMaterial.ImageRotate = 0F;
        BTN_AddMaterial.ImageSize = new Size(25, 25);
        BTN_AddMaterial.Location = new Point(3, 549);
        BTN_AddMaterial.Name = "BTN_AddMaterial";
        BTN_AddMaterial.PressedState.ImageSize = new Size(30, 30);
        BTN_AddMaterial.ShadowDecoration.CustomizableEdges = customizableEdges6;
        BTN_AddMaterial.Size = new Size(25, 25);
        BTN_AddMaterial.TabIndex = 4;
        TTP_Main.SetToolTip(BTN_AddMaterial, "Add custom materials");
        BTN_AddMaterial.UseTransparentBackground = true;
        BTN_AddMaterial.Click += BTN_AddMaterial_Click;
        // 
        // BTN_Undo
        // 
        BTN_Undo.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        BTN_Undo.BackColor = Color.Transparent;
        BTN_Undo.CheckedState.ImageSize = new Size(64, 64);
        BTN_Undo.Cursor = Cursors.Hand;
        BTN_Undo.Enabled = false;
        BTN_Undo.HoverState.ImageSize = new Size(25, 25);
        BTN_Undo.Image = Properties.Resources.undo_stage1_25px;
        BTN_Undo.ImageOffset = new Point(0, 0);
        BTN_Undo.ImageRotate = 0F;
        BTN_Undo.ImageSize = new Size(25, 25);
        BTN_Undo.Location = new Point(34, 549);
        BTN_Undo.Name = "BTN_Undo";
        BTN_Undo.PressedState.ImageSize = new Size(30, 30);
        BTN_Undo.ShadowDecoration.CustomizableEdges = customizableEdges7;
        BTN_Undo.Size = new Size(25, 25);
        BTN_Undo.TabIndex = 7;
        TTP_Main.SetToolTip(BTN_Undo, "Undo (Ctrl + Z)");
        BTN_Undo.UseTransparentBackground = true;
        BTN_Undo.Click += BTN_Undo_Click;
        // 
        // BTN_Redo
        // 
        BTN_Redo.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        BTN_Redo.BackColor = Color.Transparent;
        BTN_Redo.CheckedState.ImageSize = new Size(64, 64);
        BTN_Redo.Cursor = Cursors.Hand;
        BTN_Redo.Enabled = false;
        BTN_Redo.HoverState.ImageSize = new Size(25, 25);
        BTN_Redo.Image = Properties.Resources.redo_stage1_25px;
        BTN_Redo.ImageOffset = new Point(0, 0);
        BTN_Redo.ImageRotate = 0F;
        BTN_Redo.ImageSize = new Size(25, 25);
        BTN_Redo.Location = new Point(65, 549);
        BTN_Redo.Name = "BTN_Redo";
        BTN_Redo.PressedState.ImageSize = new Size(30, 30);
        BTN_Redo.ShadowDecoration.CustomizableEdges = customizableEdges8;
        BTN_Redo.Size = new Size(25, 25);
        BTN_Redo.TabIndex = 8;
        TTP_Main.SetToolTip(BTN_Redo, "Redo (Ctrl + Y)");
        BTN_Redo.UseTransparentBackground = true;
        BTN_Redo.Click += BTN_Redo_Click;
        // 
        // LBL_FilterWarn
        // 
        LBL_FilterWarn.AllowDrop = true;
        LBL_FilterWarn.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        LBL_FilterWarn.AutoEllipsis = true;
        LBL_FilterWarn.Font = new Font("Leelawadee UI", 11.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
        LBL_FilterWarn.ForeColor = Color.FromArgb(235, 234, 234);
        LBL_FilterWarn.Location = new Point(12, 125);
        LBL_FilterWarn.Name = "LBL_FilterWarn";
        LBL_FilterWarn.Size = new Size(975, 421);
        LBL_FilterWarn.TabIndex = 6;
        LBL_FilterWarn.Text = "No materials to display based on the current filters.\r\nTry a different filter!";
        LBL_FilterWarn.TextAlign = ContentAlignment.MiddleCenter;
        LBL_FilterWarn.Visible = false;
        LBL_FilterWarn.DragDrop += MaterialList_DragDrop;
        LBL_FilterWarn.DragEnter += MaterialList_DragOver;
        LBL_FilterWarn.DragOver += MaterialList_DragOver;
        // 
        // FPN_Ignored
        // 
        FPN_Ignored.BackColor = Color.Transparent;
        FPN_Ignored.FilterStyle = Schemventory.Controls.FilterStyle.Ignored;
        FPN_Ignored.Font = new Font("Leelawadee UI", 11.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
        FPN_Ignored.ForeColor = Color.FromArgb(235, 234, 234);
        FPN_Ignored.Location = new Point(483, 74);
        FPN_Ignored.Margin = new Padding(3, 4, 3, 4);
        FPN_Ignored.Name = "FPN_Ignored";
        FPN_Ignored.Size = new Size(146, 47);
        FPN_Ignored.TabIndex = 3;
        // 
        // FPN_Collected
        // 
        FPN_Collected.BackColor = Color.Transparent;
        FPN_Collected.FilterStyle = Schemventory.Controls.FilterStyle.Collected;
        FPN_Collected.Font = new Font("Leelawadee UI", 11.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
        FPN_Collected.ForeColor = Color.FromArgb(235, 234, 234);
        FPN_Collected.Location = new Point(322, 74);
        FPN_Collected.Margin = new Padding(3, 4, 3, 4);
        FPN_Collected.Name = "FPN_Collected";
        FPN_Collected.Size = new Size(155, 47);
        FPN_Collected.TabIndex = 2;
        // 
        // FPN_Replaced
        // 
        FPN_Replaced.BackColor = Color.Transparent;
        FPN_Replaced.FilterStyle = Schemventory.Controls.FilterStyle.Replaced;
        FPN_Replaced.Font = new Font("Leelawadee UI", 11.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
        FPN_Replaced.ForeColor = Color.FromArgb(235, 234, 234);
        FPN_Replaced.Location = new Point(163, 74);
        FPN_Replaced.Margin = new Padding(3, 4, 3, 4);
        FPN_Replaced.Name = "FPN_Replaced";
        FPN_Replaced.Size = new Size(153, 47);
        FPN_Replaced.TabIndex = 1;
        // 
        // FPN_Missing
        // 
        FPN_Missing.BackColor = Color.Transparent;
        FPN_Missing.Font = new Font("Leelawadee UI", 11.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
        FPN_Missing.ForeColor = Color.FromArgb(235, 234, 234);
        FPN_Missing.Location = new Point(12, 74);
        FPN_Missing.Margin = new Padding(3, 4, 3, 4);
        FPN_Missing.Name = "FPN_Missing";
        FPN_Missing.Size = new Size(145, 47);
        FPN_Missing.TabIndex = 0;
        // 
        // FRM_MaterialList
        // 
        AutoScaleDimensions = new SizeF(7F, 17F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.FromArgb(38, 34, 34);
        ClientSize = new Size(999, 581);
        Controls.Add(BTN_Redo);
        Controls.Add(BTN_Undo);
        Controls.Add(BTN_AddMaterial);
        Controls.Add(FPN_Ignored);
        Controls.Add(VSB_Main);
        Controls.Add(FPN_Collected);
        Controls.Add(IBN_About);
        Controls.Add(FPN_Replaced);
        Controls.Add(FPN_Missing);
        Controls.Add(PNL_ProjectInfo);
        Controls.Add(PNL_MaterialList);
        Controls.Add(LBL_FilterWarn);
        DoubleBuffered = true;
        Font = new Font("Leelawadee UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point, 0);
        ForeColor = Color.FromArgb(235, 234, 234);
        Icon = (Icon)resources.GetObject("$this.Icon");
        Margin = new Padding(4);
        MinimumSize = new Size(1015, 615);
        Name = "FRM_MaterialList";
        Opacity = 0D;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "FRM_MaterialList";
        FormClosing += FRM_MaterialList_FormClosing;
        FormClosed += FRM_MaterialList_FormClosed;
        Load += FRM_MaterialList_Load;
        ResizeBegin += FRM_MaterialList_ResizeBegin;
        ResizeEnd += FRM_MaterialList_ResizeEnd;
        PNL_ProjectInfo.ResumeLayout(false);
        TLP_LayoutTop.ResumeLayout(false);
        ResumeLayout(false);
    }

    #endregion

    private Guna.UI2.WinForms.Guna2Panel PNL_ProjectInfo;
    private Label LBL_ProjectName;
    private Label LBL_TotalBlocks;
    private Label LBL_DifferentMaterialsCount;
    private Schemventory.Controls.VirtualMaterialPanel PNL_MaterialList;
    private Guna.UI2.WinForms.Guna2VScrollBar VSB_Main;
    private System.Windows.Forms.Timer TMR_ScrollUpdate;
    private System.Windows.Forms.Timer TMR_SearchDebounce;
    private Guna.UI2.WinForms.Guna2ImageButton IBN_About;
    private ToolTip TTP_Main;
    private Label LBL_FilterWarn;
    private Controls.FilterPanel FPN_Missing;
    private Controls.FilterPanel FPN_Replaced;
    private Controls.FilterPanel FPN_Ignored;
    private Controls.FilterPanel FPN_Collected;
    private Guna.UI2.WinForms.Guna2ImageButton BTN_AddMaterial;
    private Guna.UI2.WinForms.Guna2ImageButton BTN_Undo;
    private Guna.UI2.WinForms.Guna2ImageButton BTN_Redo;
    private TableLayoutPanel TLP_LayoutTop;
    private Guna.UI2.WinForms.Guna2TextBox TBX_SearchFilter;
}