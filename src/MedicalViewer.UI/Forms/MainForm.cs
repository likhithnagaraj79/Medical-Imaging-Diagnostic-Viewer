using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;
using MedicalViewer.Core.Services;
using MedicalViewer.UI.Controls;

namespace MedicalViewer.UI.Forms;

/// <summary>
/// Application shell. Layout:
///   ┌─────────────────────────────────────────────────┐
///   │  MenuStrip + ToolStrip                          │
///   ├──────────┬──────────────────────────┬───────────┤
///   │ Series   │   DicomViewerControl     │ Patient / │
///   │ Thumb    │   (main image canvas)    │ Study info│
///   │ Panel    │                          │           │
///   ├──────────┴──────────────────────────┴───────────┤
///   │  StatusStrip                                    │
///   └─────────────────────────────────────────────────┘
/// </summary>
public class MainForm : Form
{
    // DI-injected services
    private readonly IServiceProvider _services;
    private readonly DicomParserService _parser;
    private readonly IRenderingPipeline _renderer;
    private readonly IPatientRepository _patientRepo;
    private readonly IStudyRepository _studyRepo;
    private readonly ISeriesRepository _seriesRepo;
    private readonly IDicomFileRepository _fileRepo;
    private readonly AnnotationService _annotationService;
    private readonly WindowLevelService _wlService;
    private readonly ILogger<MainForm> _logger;

    // UI controls (manually constructed — no Designer dependency)
    private MenuStrip _menuStrip = null!;
    private ToolStrip _toolStrip = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _statusLabel = null!;
    private ToolStripStatusLabel _coordinateLabel = null!;
    private SplitContainer _mainSplit = null!;
    private SplitContainer _rightSplit = null!;
    private SeriesThumbnailPanel _thumbnailPanel = null!;
    private DicomViewerControl _viewer = null!;
    private Panel _infoPanel = null!;
    private TreeView _studyTree = null!;
    private Label _patientInfoLabel = null!;

    // State
    private Series? _currentSeries;
    private List<DicomFile> _currentFrames = new();
    private int _currentFrameIndex = 0;

    public MainForm(
        IServiceProvider services,
        DicomParserService parser,
        IRenderingPipeline renderer,
        IPatientRepository patientRepo,
        IStudyRepository studyRepo,
        ISeriesRepository seriesRepo,
        IDicomFileRepository fileRepo,
        AnnotationService annotationService,
        WindowLevelService wlService,
        ILogger<MainForm> logger)
    {
        _services          = services;
        _parser            = parser;
        _renderer          = renderer;
        _patientRepo       = patientRepo;
        _studyRepo         = studyRepo;
        _seriesRepo        = seriesRepo;
        _fileRepo          = fileRepo;
        _annotationService = annotationService;
        _wlService         = wlService;
        _logger            = logger;

        InitializeComponent();
    }

    // ------------------------------------------------------------------
    // Component initialisation
    // ------------------------------------------------------------------
    private void InitializeComponent()
    {
        Text            = "Medical Imaging Diagnostic Viewer";
        MinimumSize     = new Size(1280, 720);
        Size            = new Size(1600, 900);
        StartPosition   = FormStartPosition.CenterScreen;
        BackColor       = Color.FromArgb(30, 30, 30);

        BuildMenu();
        BuildToolStrip();
        BuildStatusStrip();
        BuildMainLayout();

        // Keyboard shortcuts
        KeyPreview = true;
        KeyDown   += OnKeyDown;
    }

    private void BuildMenu()
    {
        _menuStrip = new MenuStrip { BackColor = Color.FromArgb(45, 45, 48), ForeColor = Color.White };

        // File
        var fileMenu = new ToolStripMenuItem("File");
        fileMenu.DropDownItems.Add("Open DICOM File…",    null, OnOpenFile);
        fileMenu.DropDownItems.Add("Open DICOM Folder…",  null, OnOpenFolder);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add("Search Patients…",    null, OnSearchPatients);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add("Exit", null, (_, _) => Close());

        // View
        var viewMenu = new ToolStripMenuItem("View");
        viewMenu.DropDownItems.Add("Fit to Window\tCtrl+0",   null, (_, _) => _viewer.FitToWindow());
        viewMenu.DropDownItems.Add("Zoom In\tCtrl++",         null, (_, _) => _viewer.ZoomIn());
        viewMenu.DropDownItems.Add("Zoom Out\tCtrl+-",        null, (_, _) => _viewer.ZoomOut());
        viewMenu.DropDownItems.Add(new ToolStripSeparator());
        var lutMenu = new ToolStripMenuItem("Colour LUT");
        foreach (ColorLut lut in Enum.GetValues<ColorLut>())
        {
            var lutItem = new ToolStripMenuItem(lut.ToString());
            var capturedLut = lut;
            lutItem.Click += (_, _) => _viewer.SetColorLut(capturedLut);
            lutMenu.DropDownItems.Add(lutItem);
        }
        viewMenu.DropDownItems.Add(lutMenu);

        // Annotations
        var annMenu = new ToolStripMenuItem("Annotate");
        annMenu.DropDownItems.Add("Select/Move\tEsc",      null, (_, _) => _viewer.SetTool(ViewerTool.Select));
        annMenu.DropDownItems.Add("Draw Line\tL",          null, (_, _) => _viewer.SetTool(ViewerTool.Line));
        annMenu.DropDownItems.Add("Draw Ruler\tR",         null, (_, _) => _viewer.SetTool(ViewerTool.Ruler));
        annMenu.DropDownItems.Add("Draw Ellipse\tE",       null, (_, _) => _viewer.SetTool(ViewerTool.Ellipse));
        annMenu.DropDownItems.Add("Draw Rectangle\tX",     null, (_, _) => _viewer.SetTool(ViewerTool.Rectangle));
        annMenu.DropDownItems.Add("Add Text\tT",           null, (_, _) => _viewer.SetTool(ViewerTool.Text));
        annMenu.DropDownItems.Add(new ToolStripSeparator());
        annMenu.DropDownItems.Add("Clear All Annotations", null, OnClearAnnotations);

        // Window presets
        var presetMenu = new ToolStripMenuItem("Window Presets");
        AddPreset(presetMenu, "CT Brain",   40,   80);
        AddPreset(presetMenu, "CT Lung",  -500, 1500);
        AddPreset(presetMenu, "CT Bone",   400, 1800);
        AddPreset(presetMenu, "CT Liver",   60,  150);
        AddPreset(presetMenu, "CT Soft Tissue", 50, 350);
        AddPreset(presetMenu, "MR Default", 500, 1000);

        // Help
        var helpMenu = new ToolStripMenuItem("Help");
        helpMenu.DropDownItems.Add("About", null, (_, _) =>
            MessageBox.Show(
                "Medical Imaging Diagnostic Viewer\nVersion 1.0\n\n" +
                "DICOM-compatible viewer with annotation tools.\n" +
                "IEC 62304-aligned development.\n\n© 2025",
                "About", MessageBoxButtons.OK, MessageBoxIcon.Information));

        _menuStrip.Items.AddRange(new ToolStripItem[]
            { fileMenu, viewMenu, annMenu, presetMenu, helpMenu });

        Controls.Add(_menuStrip);
        MainMenuStrip = _menuStrip;
    }

    private void AddPreset(ToolStripMenuItem menu, string label, double wc, double ww)
    {
        menu.DropDownItems.Add(label, null, (_, _) => _viewer.SetWindowLevel(wc, ww));
    }

    private void BuildToolStrip()
    {
        _toolStrip = new ToolStrip
        {
            BackColor = Color.FromArgb(45, 45, 48),
            GripStyle = ToolStripGripStyle.Hidden,
            Dock      = DockStyle.Top
        };

        ToolStripButton Btn(string text, string tip, Action onClick)
        {
            var b = new ToolStripButton(text) { ToolTipText = tip, ForeColor = Color.White };
            b.Click += (_, _) => onClick();
            return b;
        }

        _toolStrip.Items.AddRange(new ToolStripItem[]
        {
            Btn("Open",         "Open DICOM file",          () => OnOpenFile(null!, null!)),
            Btn("Folder",       "Open DICOM folder",        () => OnOpenFolder(null!, null!)),
            Btn("Search",       "Search patients",          () => OnSearchPatients(null!, null!)),
            new ToolStripSeparator(),
            Btn("Fit",          "Fit to window (Ctrl+0)",   () => _viewer.FitToWindow()),
            Btn("Zoom+",        "Zoom in (Ctrl++)",         () => _viewer.ZoomIn()),
            Btn("Zoom-",        "Zoom out (Ctrl+-)",        () => _viewer.ZoomOut()),
            new ToolStripSeparator(),
            Btn("Select",       "Select tool (Esc)",        () => _viewer.SetTool(ViewerTool.Select)),
            Btn("Line",         "Draw line (L)",            () => _viewer.SetTool(ViewerTool.Line)),
            Btn("Ruler",        "Draw ruler (R)",           () => _viewer.SetTool(ViewerTool.Ruler)),
            Btn("Ellipse",      "Draw ellipse (E)",         () => _viewer.SetTool(ViewerTool.Ellipse)),
            Btn("Rect",         "Draw rectangle (X)",       () => _viewer.SetTool(ViewerTool.Rectangle)),
            Btn("Text",         "Add text label (T)",       () => _viewer.SetTool(ViewerTool.Text)),
            new ToolStripSeparator(),
            Btn("Prev",         "Previous frame (Left)",    () => NavigateFrame(-1)),
            Btn("Next",         "Next frame (Right)",       () => NavigateFrame(+1)),
        });

        Controls.Add(_toolStrip);
    }

    private void BuildStatusStrip()
    {
        _statusStrip = new StatusStrip { BackColor = Color.FromArgb(0, 122, 204) };
        _statusLabel     = new ToolStripStatusLabel("Ready") { ForeColor = Color.White };
        _coordinateLabel = new ToolStripStatusLabel("") { ForeColor = Color.White, Spring = true, TextAlign = ContentAlignment.MiddleRight };

        _statusStrip.Items.Add(_statusLabel);
        _statusStrip.Items.Add(_coordinateLabel);
        Controls.Add(_statusStrip);
    }

    private void BuildMainLayout()
    {
        // Outer split: thumbnail panel | right area
        _mainSplit = new SplitContainer
        {
            Dock             = DockStyle.Fill,
            Orientation      = Orientation.Vertical,
            SplitterDistance = 160,
            Panel1MinSize    = 130,
            Panel2MinSize    = 400,
            BackColor        = Color.FromArgb(30, 30, 30)
        };

        // Right split: viewer | info panel
        _rightSplit = new SplitContainer
        {
            Dock             = DockStyle.Fill,
            Orientation      = Orientation.Vertical,
            SplitterDistance = 900,
            Panel1MinSize    = 300,
            Panel2MinSize    = 200,
            BackColor        = Color.FromArgb(30, 30, 30)
        };

        // Thumbnail panel (left)
        _thumbnailPanel = new SeriesThumbnailPanel { Dock = DockStyle.Fill };
        _thumbnailPanel.ThumbnailClicked += OnThumbnailClicked;
        _mainSplit.Panel1.Controls.Add(_thumbnailPanel);

        // Viewer control (centre)
        _viewer = new DicomViewerControl
        {
            Dock = DockStyle.Fill,
            _annotationService = _annotationService,
            _renderer          = _renderer,
            _wlService         = _wlService
        };
        _viewer.CoordinatesChanged += (_, e) => _coordinateLabel.Text = e;
        _viewer.AnnotationCreated  += OnAnnotationCreated;
        _rightSplit.Panel1.Controls.Add(_viewer);

        // Info panel (right)
        BuildInfoPanel();
        _rightSplit.Panel2.Controls.Add(_infoPanel);

        _mainSplit.Panel2.Controls.Add(_rightSplit);

        Controls.Add(_mainSplit);
        _mainSplit.BringToFront();
    }

    private void BuildInfoPanel()
    {
        _infoPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(37, 37, 38) };

        var header = new Label
        {
            Text      = "Patient / Study",
            ForeColor = Color.White,
            Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
            Dock      = DockStyle.Top,
            Height    = 28,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding   = new Padding(6, 0, 0, 0)
        };

        _patientInfoLabel = new Label
        {
            Text      = "No study loaded.",
            ForeColor = Color.FromArgb(180, 180, 180),
            Font      = new Font("Segoe UI", 8.5f),
            Dock      = DockStyle.Top,
            AutoSize  = false,
            Height    = 140,
            Padding   = new Padding(8, 6, 4, 0)
        };

        _studyTree = new TreeView
        {
            Dock            = DockStyle.Fill,
            BackColor       = Color.FromArgb(37, 37, 38),
            ForeColor       = Color.White,
            BorderStyle     = BorderStyle.None,
            Font            = new Font("Segoe UI", 8.5f),
            ShowRootLines   = true,
            HideSelection   = false
        };
        _studyTree.AfterSelect += OnStudyTreeSelect;

        _infoPanel.Controls.Add(_studyTree);
        _infoPanel.Controls.Add(_patientInfoLabel);
        _infoPanel.Controls.Add(header);
    }

    // ------------------------------------------------------------------
    // Event handlers
    // ------------------------------------------------------------------
    private async void OnOpenFile(object sender, EventArgs e)
    {
        using var dlg = new OpenFileDialog
        {
            Title  = "Open DICOM File",
            Filter = "DICOM Files (*.dcm;*.dicom)|*.dcm;*.dicom|All Files (*.*)|*.*",
            Multiselect = true
        };
        if (dlg.ShowDialog() != DialogResult.OK) return;

        await ImportFilesAsync(dlg.FileNames);
    }

    private async void OnOpenFolder(object sender, EventArgs e)
    {
        using var dlg = new FolderBrowserDialog { Description = "Select DICOM folder" };
        if (dlg.ShowDialog() != DialogResult.OK) return;

        SetStatus("Scanning folder…");
        var files = Directory.GetFiles(dlg.SelectedPath, "*.dcm", SearchOption.AllDirectories);
        if (files.Length == 0)
        {
            MessageBox.Show("No .dcm files found in the selected folder.", "No Files",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            SetStatus("Ready");
            return;
        }
        await ImportFilesAsync(files);
    }

    private async Task ImportFilesAsync(string[] paths)
    {
        SetStatus($"Importing {paths.Length} file(s)…");
        int imported = 0;

        var progress = new Progress<int>(pct => SetStatus($"Importing… {pct}%"));

        await Task.Run(async () =>
        {
            foreach (var path in paths)
            {
                try
                {
                    var result = await _parser.ParseFileAsync(path);

                    // Upsert patient
                    int patientDbId = await _patientRepo.CreateAsync(result.Patient);
                    result.Study.PatientId = patientDbId;

                    // Upsert study
                    int studyDbId = await _studyRepo.CreateAsync(result.Study);
                    result.Series.StudyId = studyDbId;

                    // Upsert series
                    int seriesDbId = await _seriesRepo.CreateAsync(result.Series);
                    result.DicomFile.SeriesId = seriesDbId;

                    // Upsert file
                    bool isNew = !await _fileRepo.ExistsBySopUidAsync(result.DicomFile.SopInstanceUid);
                    await _fileRepo.CreateAsync(result.DicomFile);
                    if (isNew) await _seriesRepo.IncrementImageCountAsync(seriesDbId);

                    imported++;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Skipping {File}", path);
                }
            }
        });

        SetStatus($"Imported {imported}/{paths.Length} files.");
        await LoadPatientTreeAsync();
    }

    private async void OnSearchPatients(object sender, EventArgs e)
    {
        using var form = _services.GetRequiredService<PatientSearchForm>();
        form.PatientSelected += async (_, p) =>
        {
            form.Close();
            await LoadPatientStudiesAsync(p);
        };
        form.ShowDialog(this);
    }

    private async Task LoadPatientTreeAsync()
    {
        var patients = await _patientRepo.GetAllAsync(pageSize: 200);
        _studyTree.Nodes.Clear();

        foreach (var p in patients)
        {
            var pNode = new TreeNode($"{p.DisplayName}  [{p.PatientId}]")
            {
                Tag = p, ForeColor = Color.LightSkyBlue
            };
            var studies = await _studyRepo.GetByPatientIdAsync(p.Id);
            foreach (var s in studies)
            {
                var sNode = new TreeNode($"{s.DisplayDate}  {s.StudyDescription ?? "Study"}")
                    { Tag = s, ForeColor = Color.LightGreen };
                var seriesList = await _seriesRepo.GetByStudyIdAsync(s.Id);
                foreach (var sr in seriesList)
                {
                    sNode.Nodes.Add(new TreeNode(sr.DisplayLabel) { Tag = sr });
                }
                pNode.Nodes.Add(sNode);
            }
            _studyTree.Nodes.Add(pNode);
        }
    }

    private async Task LoadPatientStudiesAsync(Patient patient)
    {
        _patientInfoLabel.Text =
            $"Patient: {patient.DisplayName}\n" +
            $"ID: {patient.PatientId}\n" +
            $"DOB: {patient.DateOfBirth?.ToString("MMM dd, yyyy") ?? "Unknown"}\n" +
            $"Gender: {patient.Gender ?? 'U'}\n" +
            $"Age: {patient.AgeString}";

        _studyTree.Nodes.Clear();
        var studies = await _studyRepo.GetByPatientIdAsync(patient.Id);
        foreach (var study in studies)
        {
            var sNode = new TreeNode($"{study.DisplayDate} — {study.StudyDescription ?? "Study"}")
                { Tag = study, ForeColor = Color.LightGreen };
            var seriesList = await _seriesRepo.GetByStudyIdAsync(study.Id);
            foreach (var series in seriesList)
                sNode.Nodes.Add(new TreeNode(series.DisplayLabel) { Tag = series });
            _studyTree.Nodes.Add(sNode);
        }
        _studyTree.ExpandAll();
    }

    private async void OnStudyTreeSelect(object sender, TreeViewEventArgs e)
    {
        if (e.Node?.Tag is Series series)
            await LoadSeriesAsync(series);
    }

    private async Task LoadSeriesAsync(Series series)
    {
        SetStatus($"Loading series: {series.DisplayLabel}");
        _currentSeries     = series;
        _currentFrames     = (await _fileRepo.GetBySeriesIdAsync(series.Id)).ToList();
        _currentFrameIndex = 0;

        // Build thumbnails asynchronously
        _ = _thumbnailPanel.LoadSeriesAsync(_currentFrames, _renderer);

        if (_currentFrames.Count > 0)
            await _viewer.LoadFrameAsync(_currentFrames[0]);

        SetStatus($"Series loaded — {_currentFrames.Count} image(s)");
    }

    private async void OnThumbnailClicked(object? sender, int index)
    {
        if (index < 0 || index >= _currentFrames.Count) return;
        _currentFrameIndex = index;
        await _viewer.LoadFrameAsync(_currentFrames[_currentFrameIndex]);
    }

    private async void OnAnnotationCreated(object? sender, Annotation ann)
    {
        // Annotation already persisted by DicomViewerControl; just log
        _logger.LogDebug("Annotation created: {Type} on file {Id}", ann.AnnotationType, ann.DicomFileId);
        SetStatus($"Annotation added: {ann.AnnotationType}");
        await Task.CompletedTask;
    }

    private async void OnClearAnnotations(object sender, EventArgs e)
    {
        if (_viewer.CurrentDicomFile is null) return;
        var r = MessageBox.Show("Clear all annotations on this image?", "Confirm",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (r != DialogResult.Yes) return;
        await _annotationService.ClearAllAnnotationsAsync(_viewer.CurrentDicomFile.Id);
        _viewer.ClearAnnotations();
        SetStatus("Annotations cleared.");
    }

    private async void NavigateFrame(int delta)
    {
        if (_currentFrames.Count == 0) return;
        _currentFrameIndex = Math.Clamp(_currentFrameIndex + delta, 0, _currentFrames.Count - 1);
        await _viewer.LoadFrameAsync(_currentFrames[_currentFrameIndex]);
        _thumbnailPanel.SelectThumbnail(_currentFrameIndex);
        SetStatus($"Frame {_currentFrameIndex + 1} / {_currentFrames.Count}");
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Left:  NavigateFrame(-1); break;
            case Keys.Right: NavigateFrame(+1); break;
            case Keys.PageUp:   NavigateFrame(-10); break;
            case Keys.PageDown: NavigateFrame(+10); break;
            case Keys.Escape: _viewer.SetTool(ViewerTool.Select); break;
            case Keys.L: _viewer.SetTool(ViewerTool.Line);      break;
            case Keys.R: _viewer.SetTool(ViewerTool.Ruler);     break;
            case Keys.E: _viewer.SetTool(ViewerTool.Ellipse);   break;
            case Keys.X: _viewer.SetTool(ViewerTool.Rectangle); break;
            case Keys.T: _viewer.SetTool(ViewerTool.Text);      break;
            case Keys.D0 when e.Control: _viewer.FitToWindow(); break;
            case Keys.Oemplus  when e.Control: _viewer.ZoomIn();  break;
            case Keys.OemMinus when e.Control: _viewer.ZoomOut(); break;
        }
    }

    private void SetStatus(string msg)
    {
        if (InvokeRequired) Invoke(() => _statusLabel.Text = msg);
        else _statusLabel.Text = msg;
    }
}
