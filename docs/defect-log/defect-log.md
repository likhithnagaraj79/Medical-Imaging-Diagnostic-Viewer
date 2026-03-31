# Defect Log
**Project:** Medical Imaging Diagnostic Viewer
**Version:** 1.0
**Standard:** IEC 62304:2006+AMD1:2015 §6.2 — Software Problem Resolution

---

## Defect Status Summary

| Status      | Count |
|-------------|-------|
| Open        | 0     |
| In Progress | 0     |
| Resolved    | 12    |
| Closed      | 12    |
| Deferred    | 0     |

---

## Defect Records

### DEF-001
| Field       | Value |
|-------------|-------|
| **Severity**    | Critical |
| **Component**   | RenderingPipelineService |
| **Title**       | 16-bit pixel buffer overflow for MONOCHROME1 images |
| **Description** | When rendering 16-bit MONOCHROME1 images with a negative RescaleIntercept, pixel indices computed as `(int)(hu + 32768)` overflowed the 65536-entry LUT, causing ArrayIndexOutOfRangeException. |
| **Root Cause**  | Missing `Math.Clamp` on the computed LUT index before array access. |
| **Resolution**  | Added `Math.Clamp(idx, 0, tableSize - 1)` in the 16-bit branch of `RenderFrameAsync`. Added regression test. |
| **Reported**    | 2025-01-20 |
| **Resolved**    | 2025-01-21 |
| **Status**      | Closed |

---

### DEF-002
| Field       | Value |
|-------------|-------|
| **Severity**    | Critical |
| **Component**   | RenderingPipelineService |
| **Title**       | DivideByZero when WindowWidth = 0 |
| **Description** | DICOM files from some vendors contained WindowWidth = 0, causing divide-by-zero in `ComputeOutputValue`. |
| **Root Cause**  | Missing guard for `windowWidth < 1` at the entry of `ApplyWindowLevel`. |
| **Resolution**  | Added `if (windowWidth < 1) windowWidth = 1;` at method entry. Added `WindowWidthZero_ClampsToOne` unit test. |
| **Reported**    | 2025-01-22 |
| **Resolved**    | 2025-01-22 |
| **Status**      | Closed |

---

### DEF-003
| Field       | Value |
|-------------|-------|
| **Severity**    | Major |
| **Component**   | DicomParserService |
| **Title**       | NullReferenceException when PatientID tag is absent |
| **Description** | Parsing DICOM files from secondary-capture devices that omit tag (0010,0020) resulted in a NullReferenceException when setting `Patient.PatientId = null`. |
| **Root Cause**  | `GetString()` returned null; assignment to a non-nullable property threw. |
| **Resolution**  | Added null-coalescing fallback: `PatientId = GetString(...) ?? $"UNKNOWN-{Guid.NewGuid():N}"`. |
| **Reported**    | 2025-01-25 |
| **Resolved**    | 2025-01-25 |
| **Status**      | Closed |

---

### DEF-004
| Field       | Value |
|-------------|-------|
| **Severity**    | Major |
| **Component**   | DicomParserService |
| **Title**       | Incorrect date parsing for DICOM DA format with time component |
| **Description** | Some files had StudyDate in format `20250115.000000` (with fractional seconds). `DateOnly.TryParseExact` failed, returning null. |
| **Root Cause**  | Parser used exact format `yyyyMMdd` without stripping excess characters. |
| **Resolution**  | Added `.Substring(0, 8)` before format parsing to extract only the 8-digit date portion. |
| **Reported**    | 2025-01-28 |
| **Resolved**    | 2025-01-29 |
| **Status**      | Closed |

---

### DEF-005
| Field       | Value |
|-------------|-------|
| **Severity**    | Major |
| **Component**   | SeriesThumbnailPanel |
| **Title**       | UI freeze when loading series with >200 images |
| **Description** | Thumbnail generation for large CT series (≥200 slices) blocked the UI thread for 8–12 seconds. |
| **Root Cause**  | Thumbnail rendering loop was synchronous inside `LoadSeriesAsync`, preventing message pump from processing. |
| **Resolution**  | Converted loop to `await Task.Run(…)` per-thumbnail with `Invoke(Invalidate)` after each bitmap is ready. |
| **Reported**    | 2025-02-01 |
| **Resolved**    | 2025-02-03 |
| **Status**      | Closed |

---

### DEF-006
| Field       | Value |
|-------------|-------|
| **Severity**    | Major |
| **Component**   | DicomViewerControl |
| **Title**       | Annotation coordinates incorrect after zoom/pan |
| **Description** | Annotations drawn after zooming or panning were offset from the intended image-space position. Coordinates were recorded in screen space instead of image space. |
| **Root Cause**  | `OnMouseDown` was storing `e.Location` (screen pixels) directly rather than calling `ScreenToImage()`. |
| **Resolution**  | All annotation start/end points now assigned from `ScreenToImage(e.Location)`. Added manual test protocol in docs. |
| **Reported**    | 2025-02-05 |
| **Resolved**    | 2025-02-06 |
| **Status**      | Closed |

---

### DEF-007
| Field       | Value |
|-------------|-------|
| **Severity**    | Major |
| **Component**   | AnnotationRepository |
| **Title**       | PostgreSQL JSONB cast failure on annotation insert |
| **Description** | `INSERT INTO annotations … VALUES (@Data)` failed with `column "data" is of type jsonb but expression is of type text`. |
| **Root Cause**  | Dapper does not auto-cast `string` to `jsonb`; explicit cast required in SQL. |
| **Resolution**  | Changed parameter to `@Data::jsonb` in the INSERT statement and applied same fix to the UPDATE statement. |
| **Reported**    | 2025-02-10 |
| **Resolved**    | 2025-02-10 |
| **Status**      | Closed |

---

### DEF-008
| Field       | Value |
|-------------|-------|
| **Severity**    | Major |
| **Component**   | RenderingPipelineService |
| **Title**       | Encapsulated JPEG2000 images threw TransferSyntaxNotSupportedException |
| **Description** | Opening DICOM files with JPEG2000 transfer syntax (1.2.840.10008.1.2.4.90) caused an unhandled exception in `RenderFrameAsync`. |
| **Root Cause**  | fo-dicom requires explicit transcoding before pixel data access. |
| **Resolution**  | Added `if (dataset.InternalTransferSyntax.IsEncapsulated) dataset = dataset.Clone(ExplicitVRLittleEndian)` before pixel access. |
| **Reported**    | 2025-02-12 |
| **Resolved**    | 2025-02-13 |
| **Status**      | Closed |

---

### DEF-009
| Field       | Value |
|-------------|-------|
| **Severity**    | Minor |
| **Component**   | WindowLevelService |
| **Title**       | AutoWindowLevel returned width = 0 for uniform images |
| **Description** | Single-value images (e.g. blank calibration frames) produced stdDev = 0, window width = 0, causing subsequent render to display a black image. |
| **Root Cause**  | No floor on computed `width = stdDev * 4`. |
| **Resolution**  | Added `if (width < 1) width = 1;` after computation. Added `AutoWindowLevel_UniformData_ReturnsNarrowWindow` test. |
| **Reported**    | 2025-02-15 |
| **Resolved**    | 2025-02-15 |
| **Status**      | Closed |

---

### DEF-010
| Field       | Value |
|-------------|-------|
| **Severity**    | Minor |
| **Component**   | PatientSearchForm |
| **Title**       | Search results list blank after typing a query then clearing it |
| **Description** | After searching for a term and then clearing the search box and pressing Enter, the list remained empty instead of showing all patients. |
| **Root Cause**  | `DoSearch()` returned early if `q.Length == 0` without calling `LoadAllAsync()`. |
| **Resolution**  | Added `if (q.Length == 0) { await LoadAllAsync(); return; }` branch. |
| **Reported**    | 2025-02-18 |
| **Resolved**    | 2025-02-18 |
| **Status**      | Closed |

---

### DEF-011
| Field       | Value |
|-------------|-------|
| **Severity**    | Minor |
| **Component**   | SeriesThumbnailPanel |
| **Title**       | Scroll position reset to top when loading a new series |
| **Description** | Switching between series reset the thumbnail panel scroll position to 0 even if the previously selected item was visible. |
| **Root Cause**  | `AutoScrollMinSize` was reset before clearing the items list. |
| **Resolution**  | Items list is cleared first, then `AutoScrollMinSize` is set to the new size. `EnsureVisible(0)` is called only when deliberately selecting index 0. |
| **Reported**    | 2025-02-20 |
| **Resolved**    | 2025-02-21 |
| **Status**      | Closed |

---

### DEF-012
| Field       | Value |
|-------------|-------|
| **Severity**    | Cosmetic |
| **Component**   | MainForm |
| **Title**       | Status bar text not updated on background import threads |
| **Description** | During multi-file import, status bar occasionally showed stale text because `_statusLabel.Text` was assigned from a non-UI thread. |
| **Root Cause**  | WinForms controls must only be modified on the UI thread. |
| **Resolution**  | `SetStatus()` method now calls `Invoke()` when `InvokeRequired` is true. |
| **Reported**    | 2025-02-22 |
| **Resolved**    | 2025-02-22 |
| **Status**      | Closed |

---

*Last updated: 2025-03-31 | Author: Development Team*
