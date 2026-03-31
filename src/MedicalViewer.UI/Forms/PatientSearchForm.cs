using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;

namespace MedicalViewer.UI.Forms;

/// <summary>
/// Modal patient-search dialog. Fires <see cref="PatientSelected"/> when the user
/// picks a patient from the results list.
/// </summary>
public class PatientSearchForm : Form
{
    private readonly IPatientRepository _patientRepo;

    public event EventHandler<Patient>? PatientSelected;

    private TextBox _searchBox    = null!;
    private Button  _searchBtn    = null!;
    private ListView _resultsList = null!;
    private Button  _selectBtn    = null!;
    private Button  _cancelBtn    = null!;
    private Label   _resultCount  = null!;

    public PatientSearchForm(IPatientRepository patientRepo)
    {
        _patientRepo = patientRepo;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text            = "Patient Search";
        Size            = new Size(700, 480);
        MinimumSize     = new Size(600, 400);
        StartPosition   = FormStartPosition.CenterParent;
        BackColor       = Color.FromArgb(37, 37, 38);
        ForeColor       = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;

        // Search row
        var searchPanel = new Panel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(12, 8, 12, 4) };

        _searchBox = new TextBox
        {
            Width       = 420,
            Height      = 26,
            Left        = 0,
            Top         = 10,
            Font        = new Font("Segoe UI", 10f),
            BackColor   = Color.FromArgb(60, 60, 60),
            ForeColor   = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Search by name or patient ID…"
        };
        _searchBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) DoSearch(); };

        _searchBtn = new Button
        {
            Text      = "Search",
            Left      = 432,
            Top       = 8,
            Width     = 80,
            Height    = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0, 122, 204),
            ForeColor = Color.White
        };
        _searchBtn.Click += (_, _) => DoSearch();

        searchPanel.Controls.Add(_searchBox);
        searchPanel.Controls.Add(_searchBtn);

        // Results list
        _resultsList = new ListView
        {
            Dock          = DockStyle.Fill,
            View          = View.Details,
            FullRowSelect = true,
            GridLines     = false,
            BackColor     = Color.FromArgb(30, 30, 30),
            ForeColor     = Color.White,
            BorderStyle   = BorderStyle.None,
            Font          = new Font("Segoe UI", 9f),
            MultiSelect   = false
        };
        _resultsList.Columns.Add("Patient ID",  120);
        _resultsList.Columns.Add("Name",        220);
        _resultsList.Columns.Add("DOB",          90);
        _resultsList.Columns.Add("Gender",       60);
        _resultsList.Columns.Add("Age",          50);
        _resultsList.DoubleClick += (_, _) => SelectPatient();

        // Result count label
        _resultCount = new Label
        {
            Dock      = DockStyle.Bottom,
            Height    = 22,
            Text      = "",
            ForeColor = Color.Gray,
            Font      = new Font("Segoe UI", 8f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding   = new Padding(12, 0, 0, 0)
        };

        // Button row
        var btnPanel = new FlowLayoutPanel
        {
            Dock          = DockStyle.Bottom,
            Height        = 44,
            FlowDirection = FlowDirection.RightToLeft,
            Padding       = new Padding(8)
        };

        _cancelBtn = new Button
        {
            Text      = "Cancel",
            Width     = 80,
            Height    = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(63, 63, 70),
            ForeColor = Color.White
        };
        _cancelBtn.Click += (_, _) => Close();

        _selectBtn = new Button
        {
            Text      = "Open Patient",
            Width     = 110,
            Height    = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0, 122, 204),
            ForeColor = Color.White,
            Enabled   = false
        };
        _selectBtn.Click += (_, _) => SelectPatient();

        _resultsList.SelectedIndexChanged += (_, _) =>
            _selectBtn.Enabled = _resultsList.SelectedItems.Count > 0;

        btnPanel.Controls.Add(_cancelBtn);
        btnPanel.Controls.Add(_selectBtn);

        Controls.Add(_resultsList);
        Controls.Add(_resultCount);
        Controls.Add(btnPanel);
        Controls.Add(searchPanel);

        // Show all patients on open
        _ = LoadAllAsync();
    }

    private async Task LoadAllAsync()
    {
        var patients = await _patientRepo.GetAllAsync(pageSize: 200);
        PopulateList(patients);
    }

    private async void DoSearch()
    {
        string q = _searchBox.Text.Trim();
        if (q.Length == 0)
        {
            await LoadAllAsync();
            return;
        }
        var patients = await _patientRepo.SearchAsync(q);
        PopulateList(patients);
    }

    private void PopulateList(IEnumerable<Patient> patients)
    {
        _resultsList.Items.Clear();
        var list = patients.ToList();
        foreach (var p in list)
        {
            var item = new ListViewItem(p.PatientId) { Tag = p };
            item.SubItems.Add(p.DisplayName);
            item.SubItems.Add(p.DateOfBirth?.ToString("yyyy-MM-dd") ?? "—");
            item.SubItems.Add(p.Gender?.ToString() ?? "—");
            item.SubItems.Add(p.AgeString);
            _resultsList.Items.Add(item);
        }
        _resultCount.Text = $"  {list.Count} patient(s) found.";
    }

    private void SelectPatient()
    {
        if (_resultsList.SelectedItems.Count == 0) return;
        var patient = (Patient)_resultsList.SelectedItems[0].Tag!;
        PatientSelected?.Invoke(this, patient);
    }
}
