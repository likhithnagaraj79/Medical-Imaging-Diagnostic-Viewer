# Requirements Traceability Matrix
**Project:** Medical Imaging Diagnostic Viewer
**Version:** 1.0
**Date:** 2025-03-31
**Standard:** IEC 62304:2006+AMD1:2015 §5.2

---

## 1. Rendering Pipeline Requirements

| ID             | Requirement                                                                 | Source      | Implementation                                          | Test(s)                                                                  | Status   |
|----------------|-----------------------------------------------------------------------------|-------------|----------------------------------------------------------|--------------------------------------------------------------------------|----------|
| REQ-RENDER-001 | System shall apply DICOM VOI LUT (PS3.3 C.11.2.1.2) window/level formula   | DICOM PS3.3 | `WindowLevelService.ApplyWindowLevel()`                 | `WindowLevelServiceTests.ApplyWindowLevel_*`                             | Verified |
| REQ-RENDER-002 | System shall build a LUT mapping stored pixel values to 8-bit display values | DICOM PS3.3 | `WindowLevelService.BuildLookupTable()`                 | `BuildLookupTable_DefaultSize_Returns65536Entries`, `_IsMonotonicallyNonDecreasing` | Verified |
| REQ-RENDER-003 | System shall apply rescale transformation (slope + intercept) for CT HU    | DICOM PS3.3 | `WindowLevelService.ApplyRescale()`                     | `ApplyRescale_StandardCT_ConvertsToHounsfieldUnits`                      | Verified |
| REQ-RENDER-004 | System shall render 8-bit and 16-bit images                                 | User Story  | `RenderingPipelineService.RenderFrameAsync()`           | `RenderingPipelineTests.RenderFrameAsync_ViaInterface_*`                 | Verified |
| REQ-RENDER-005 | System shall support Grayscale, HotIron, Rainbow, BlueToRed colour LUTs    | User Story  | `RenderingPipelineService.ApplyColorLut()`              | `ApplyColorLut_AllLuts_DoNotThrow`, `ApplyColorLut_BlueToRed_*`          | Verified |
| REQ-RENDER-006 | Colour LUT output size shall match input size                               | Design Spec | `RenderingPipelineService.ApplyColorLut()`              | `ApplyColorLut_OutputLengthMatchesInput`                                 | Verified |
| REQ-RENDER-007 | LUT transformation shall preserve alpha channel                             | Design Spec | `RenderingPipelineService.ApplyColorLut()`              | `ApplyColorLut_HotIron_PreservesAlpha`                                   | Verified |
| REQ-RENDER-008 | System shall generate thumbnails at configurable sizes                      | User Story  | `RenderingPipelineService.RenderThumbnailAsync()`       | `RenderThumbnailAsync_ViaInterface_ReturnsCorrectByteCount`              | Verified |
| REQ-RENDER-009 | LUT must be monotonically non-decreasing (no brightness inversion artefact) | DICOM PS3.3 | `WindowLevelService.BuildLookupTable()`                 | `BuildLookupTable_IsMonotonicallyNonDecreasing`                          | Verified |

---

## 2. DICOM Parsing Requirements

| ID           | Requirement                                                                  | Source      | Implementation                                | Test(s)                                               | Status   |
|--------------|------------------------------------------------------------------------------|-------------|-----------------------------------------------|-------------------------------------------------------|----------|
| REQ-PARSE-001 | System shall parse Patient module tags (0010,0010), (0010,0020), (0010,0030) | DICOM PS3.3 | `DicomParserService.ExtractPatient()`         | `DicomParserServiceTests.Patient_DisplayName_*`       | Verified |
| REQ-PARSE-002 | System shall parse Study module tags (0020,000D), (0008,0020)                | DICOM PS3.3 | `DicomParserService.ExtractStudy()`           | `Study_DisplayDate_*`                                 | Verified |
| REQ-PARSE-003 | System shall parse Series module tags (0020,000E), (0008,0060)               | DICOM PS3.3 | `DicomParserService.ExtractSeries()`          | `Series_DisplayLabel_*`                               | Verified |
| REQ-PARSE-004 | Missing optional tags shall not cause exceptions                              | Design Spec | All `GetString()` / `TryParse*()` helpers     | `ParseFileAsync_NonExistentFile_ThrowsFileNotFoundException` | Verified |
| REQ-PARSE-005 | ParseFileAsync on a non-existent file shall throw FileNotFoundException       | Design Spec | `DicomParserService.ParseFileAsync()`         | `ParseFileAsync_NonExistentFile_ThrowsFileNotFoundException` | Verified |
| REQ-PARSE-006 | ParseDirectoryAsync on an empty directory shall return an empty list          | Design Spec | `DicomParserService.ParseDirectoryAsync()`    | `ParseDirectoryAsync_EmptyDirectory_ReturnsEmptyList` | Verified |

---

## 3. Annotation Requirements

| ID            | Requirement                                                                | Source      | Implementation                                         | Test(s)                                                       | Status   |
|---------------|----------------------------------------------------------------------------|-------------|--------------------------------------------------------|---------------------------------------------------------------|----------|
| REQ-ANNOT-001 | System shall support Line annotations with persistent storage               | User Story  | `AnnotationService.AddLineAsync()`                     | `AddLineAsync_CallsRepository_AndReturnsAnnotationWithId`     | Verified |
| REQ-ANNOT-002 | System shall support Ruler annotations with mm measurement                  | User Story  | `AnnotationService.AddRulerAsync()`                    | `AddRulerAsync_HorizontalLine_*`, `_DiagonalLine_*`           | Verified |
| REQ-ANNOT-003 | Ruler shall use Pythagorean distance for diagonal measurements              | Design Spec | `AnnotationService.AddRulerAsync()`                    | `AddRulerAsync_DiagonalLine_CalculatesPythagorean`            | Verified |
| REQ-ANNOT-004 | Ruler label shall include unit "mm"                                          | UX Spec     | `AnnotationService.AddRulerAsync()`                    | `AddRulerAsync_LabelContainsMmUnit`                           | Verified |
| REQ-ANNOT-005 | System shall support Ellipse, Rectangle, Text, Freehand annotation types    | User Story  | `AnnotationService.Add*Async()`                        | `AddEllipseAsync_*`, `AddTextAsync_*`, `AddFreehandAsync_*`   | Verified |
| REQ-ANNOT-006 | Text annotation with empty or whitespace text shall be rejected              | Design Spec | `AnnotationService.AddTextAsync()`                     | `AddTextAsync_EmptyText_Throws*`, `_WhitespaceText_Throws*`   | Verified |
| REQ-ANNOT-007 | Freehand annotation with fewer than 2 points shall be rejected               | Design Spec | `AnnotationService.AddFreehandAsync()`                 | `AddFreehandAsync_SinglePoint_ThrowsArgumentException`        | Verified |
| REQ-ANNOT-008 | HitTest shall correctly identify point-on-line within tolerance              | Design Spec | `AnnotationService.HitTest()`                          | `HitTest_Line_PointOnSegment_ReturnsTrue`                     | Verified |
| REQ-ANNOT-009 | HitTest shall correctly reject points outside annotation bounds              | Design Spec | `AnnotationService.HitTest()`                          | `HitTest_Line_PointFarAway_ReturnsFalse`, `HitTest_Rectangle_OutsideBounds_*` | Verified |
| REQ-ANNOT-010 | ClearAllAnnotations shall invoke repository delete-all                       | Design Spec | `AnnotationService.ClearAllAnnotationsAsync()`         | `ClearAllAnnotationsAsync_CallsRepositoryDeleteAll`           | Verified |

---

## 4. Data Layer Requirements

| ID         | Requirement                                                               | Source      | Implementation                              | Test(s)             | Status      |
|------------|---------------------------------------------------------------------------|-------------|---------------------------------------------|---------------------|-------------|
| REQ-DATA-001 | All repositories shall use parameterised queries (no string concatenation) | Security    | All `*Repository` classes (Dapper)          | Code review         | Verified    |
| REQ-DATA-002 | DICOM upsert shall use ON CONFLICT DO UPDATE                              | Design Spec | `PatientRepository.CreateAsync()`           | Integration tests   | Planned     |
| REQ-DATA-003 | Database connection string shall be read from appsettings.json            | Ops Spec    | `Program.cs` / `DatabaseConnection`         | Startup smoke test  | Verified    |

---

## 5. UI Requirements

| ID       | Requirement                                                               | Source    | Implementation                              | Test(s)           | Status   |
|----------|---------------------------------------------------------------------------|-----------|---------------------------------------------|-------------------|----------|
| REQ-UI-001 | Viewer shall support pan (middle-mouse/Alt+drag) and zoom (scroll wheel) | UX Spec   | `DicomViewerControl.OnMouseMove/Down/Wheel` | Manual            | Verified |
| REQ-UI-002 | Window/level shall be adjustable by right-mouse drag                      | UX Spec   | `DicomViewerControl.OnMouseMove`            | Manual            | Verified |
| REQ-UI-003 | Frame navigation shall support keyboard arrow keys and Page Up/Down       | UX Spec   | `MainForm.OnKeyDown`                        | Manual            | Verified |
| REQ-UI-004 | Series thumbnails shall be generated asynchronously                       | Perf Spec | `SeriesThumbnailPanel.LoadSeriesAsync`      | Manual / Perf test | Verified |

---

*Last updated: 2025-03-31 | Author: Development Team*
