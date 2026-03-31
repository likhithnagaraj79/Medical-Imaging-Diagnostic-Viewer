# Medical Imaging Diagnostic Viewer

A DICOM-compatible medical image viewer built with C# / .NET 8 / WinForms and PostgreSQL.

## Features

- DICOM file and folder import (all standard transfer syntaxes via fo-dicom)
- Patient record lookup with full-text search
- Multi-series rendering — thumbnails, frame navigation, zoom/pan
- Window/level (VOI LUT) with presets (CT Brain, Lung, Bone, Liver, MR) and right-mouse live adjustment
- Colour LUT support — Grayscale, HotIron, Rainbow, BlueToRed
- Annotation tools — Line, Ruler (with mm measurement), Ellipse, Rectangle, Text, Freehand
- PostgreSQL persistence for patients, studies, series, files, and annotations
- IEC 62304-aligned documentation: Requirements Traceability Matrix, Defect Log, Validation Report
- 60 unit tests covering rendering pipeline, window/level, DICOM parser, and annotation service

---

## Project Structure

```
Medical Imaging Diagnostic Viewer/
├── MedicalViewer.sln
├── src/
│   ├── MedicalViewer.Core/          # Models, interfaces, services
│   ├── MedicalViewer.Data/          # Dapper repositories, DatabaseConnection
│   └── MedicalViewer.UI/            # WinForms application
│       └── appsettings.json
├── tests/
│   └── MedicalViewer.Tests/         # xUnit + Moq unit tests
├── database/
│   └── migrations/
│       └── 001_initial_schema.sql
└── docs/
    ├── requirements/requirements-traceability-matrix.md
    ├── defect-log/defect-log.md
    └── validation/validation-report.md
```

---

## Prerequisites

- Windows 10/11 (WinForms is Windows-only)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- PostgreSQL 14+ with a database named `medical_viewer`

---

## Setup

### 1. Database

```sql
-- Connect as postgres superuser
CREATE DATABASE medical_viewer;
```

Run the migration:
```bash
psql -U postgres -d medical_viewer -f database/migrations/001_initial_schema.sql
```

### 2. Connection String

Edit `src/MedicalViewer.UI/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=medical_viewer;Username=postgres;Password=YOUR_PASSWORD"
  }
}
```

### 3. Build and Run

```bash
dotnet restore
dotnet build
dotnet run --project src/MedicalViewer.UI
```

### 4. Run Tests

```bash
dotnet test tests/MedicalViewer.Tests
```

With coverage:
```bash
dotnet test tests/MedicalViewer.Tests --collect:"XPlat Code Coverage"
```

---

## Usage

| Action | How |
|--------|-----|
| Open DICOM file | File → Open DICOM File (or drag-and-drop) |
| Open folder | File → Open DICOM Folder |
| Search patients | File → Search Patients, or Ctrl+F |
| Window/Level | Right-click drag (X = width, Y = center) |
| Pan | Middle-mouse drag, or Alt+left-drag |
| Zoom | Mouse scroll wheel; Ctrl+0 to fit |
| Annotations | Menu Annotate or keyboard shortcuts (L / R / E / X / T) |
| Next/prev frame | Left/Right arrow keys, Page Up/Down |
| Colour LUT | View → Colour LUT |

---

## NuGet Dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| fo-dicom | 5.1.2 | DICOM parsing and pixel access |
| Npgsql | 8.0.3 | PostgreSQL driver |
| Dapper | 2.1.35 | Lightweight ORM |
| Microsoft.Extensions.DependencyInjection | 8.0.0 | DI container |
| xunit | 2.9.0 | Unit testing |
| Moq | 4.20.72 | Mock objects for unit tests |

---

## IEC 62304 Compliance Notes

- **Requirement traceability** — every requirement is linked to implementation and test in the RTM (`docs/requirements/requirements-traceability-matrix.md`)
- **Defect tracking** — all 12 pre-release defects recorded with root-cause analysis in `docs/defect-log/defect-log.md`
- **Validation** — 60 automated tests + 7 manual test cases documented in `docs/validation/validation-report.md`
- **Safety class B** — software can indirectly affect patient safety (rendering artefacts may affect diagnosis)
