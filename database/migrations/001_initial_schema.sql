-- =============================================================================
-- Migration 001: Initial Schema
-- Medical Imaging Diagnostic Viewer
-- =============================================================================

-- Enable UUID extension
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

-- -----------------------------------------------------------------------------
-- patients
-- Stores patient demographic data imported from DICOM metadata or entered manually.
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS patients (
    id              SERIAL PRIMARY KEY,
    patient_id      VARCHAR(64)  NOT NULL UNIQUE,   -- DICOM tag (0010,0020)
    name            VARCHAR(256) NOT NULL,            -- DICOM tag (0010,0010)
    date_of_birth   DATE,                             -- DICOM tag (0010,0030)
    gender          CHAR(1) CHECK (gender IN ('M','F','O','U')),
    issuer_of_pid   VARCHAR(64),                      -- DICOM tag (0010,0021)
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_patients_name ON patients USING gin(to_tsvector('english', name));
CREATE INDEX IF NOT EXISTS idx_patients_pid  ON patients (patient_id);

-- -----------------------------------------------------------------------------
-- studies
-- One patient may have many studies.
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS studies (
    id                  SERIAL PRIMARY KEY,
    study_instance_uid  VARCHAR(128) NOT NULL UNIQUE,  -- DICOM tag (0020,000D)
    patient_id          INTEGER NOT NULL REFERENCES patients(id) ON DELETE CASCADE,
    study_date          DATE,                           -- DICOM tag (0008,0020)
    study_time          TIME,                           -- DICOM tag (0008,0030)
    study_description   VARCHAR(256),                  -- DICOM tag (0008,1030)
    accession_number    VARCHAR(64),                   -- DICOM tag (0008,0050)
    referring_physician VARCHAR(256),                  -- DICOM tag (0008,0090)
    institution_name    VARCHAR(256),                  -- DICOM tag (0008,0080)
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_studies_patient   ON studies (patient_id);
CREATE INDEX IF NOT EXISTS idx_studies_date      ON studies (study_date DESC);
CREATE INDEX IF NOT EXISTS idx_studies_accession ON studies (accession_number);

-- -----------------------------------------------------------------------------
-- series
-- Each study contains one or more series (e.g., T1, T2, CT axial, sagittal).
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS series (
    id                  SERIAL PRIMARY KEY,
    series_instance_uid VARCHAR(128) NOT NULL UNIQUE,  -- DICOM tag (0020,000E)
    study_id            INTEGER NOT NULL REFERENCES studies(id) ON DELETE CASCADE,
    series_number       INTEGER,                        -- DICOM tag (0020,0011)
    series_description  VARCHAR(256),                  -- DICOM tag (0008,103E)
    modality            VARCHAR(16),                   -- DICOM tag (0008,0060) e.g. CT, MR, CR, US
    body_part_examined  VARCHAR(64),                   -- DICOM tag (0018,0015)
    image_count         INTEGER NOT NULL DEFAULT 0,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_series_study    ON series (study_id);
CREATE INDEX IF NOT EXISTS idx_series_modality ON series (modality);

-- -----------------------------------------------------------------------------
-- dicom_files
-- Individual SOP instances (DICOM files) belonging to a series.
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS dicom_files (
    id                  SERIAL PRIMARY KEY,
    sop_instance_uid    VARCHAR(128) NOT NULL UNIQUE,  -- DICOM tag (0008,0018)
    sop_class_uid       VARCHAR(128),                  -- DICOM tag (0008,0016)
    series_id           INTEGER NOT NULL REFERENCES series(id) ON DELETE CASCADE,
    file_path           VARCHAR(1024) NOT NULL,
    instance_number     INTEGER,                        -- DICOM tag (0020,0013)
    rows                INTEGER,                        -- DICOM tag (0028,0010)
    columns             INTEGER,                        -- DICOM tag (0028,0011)
    bits_allocated      SMALLINT,                      -- DICOM tag (0028,0100)
    bits_stored         SMALLINT,                      -- DICOM tag (0028,0101)
    pixel_spacing_row   DOUBLE PRECISION,              -- DICOM tag (0028,0030)[0]
    pixel_spacing_col   DOUBLE PRECISION,              -- DICOM tag (0028,0030)[1]
    slice_location      DOUBLE PRECISION,              -- DICOM tag (0020,1041)
    window_center       DOUBLE PRECISION,              -- DICOM tag (0028,1050)
    window_width        DOUBLE PRECISION,              -- DICOM tag (0028,1051)
    rescale_intercept   DOUBLE PRECISION DEFAULT 0,    -- DICOM tag (0028,1052)
    rescale_slope       DOUBLE PRECISION DEFAULT 1,    -- DICOM tag (0028,1053)
    photometric_interp  VARCHAR(32),                   -- DICOM tag (0028,0004)
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_dicom_series    ON dicom_files (series_id);
CREATE INDEX IF NOT EXISTS idx_dicom_instance  ON dicom_files (instance_number);

-- -----------------------------------------------------------------------------
-- annotations
-- User-drawn annotations on individual DICOM frames.
-- type: LINE | RULER | ELLIPSE | RECTANGLE | FREEHAND | TEXT | ARROW
-- data: JSON payload specific to each annotation type.
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS annotations (
    id              SERIAL PRIMARY KEY,
    dicom_file_id   INTEGER NOT NULL REFERENCES dicom_files(id) ON DELETE CASCADE,
    frame_index     INTEGER NOT NULL DEFAULT 0,        -- 0-based frame for multi-frame
    annotation_type VARCHAR(32) NOT NULL,
    data            JSONB NOT NULL,
    color           VARCHAR(16) NOT NULL DEFAULT '#FFFF00',
    label           VARCHAR(256),
    created_by      VARCHAR(128),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_annotations_file  ON annotations (dicom_file_id);
CREATE INDEX IF NOT EXISTS idx_annotations_frame ON annotations (dicom_file_id, frame_index);

-- -----------------------------------------------------------------------------
-- defect_log  (IEC 62304 §6.2 — defect tracking)
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS defect_log (
    id              SERIAL PRIMARY KEY,
    defect_id       VARCHAR(16)  NOT NULL UNIQUE,      -- e.g. DEF-001
    title           VARCHAR(256) NOT NULL,
    description     TEXT,
    severity        VARCHAR(16)  NOT NULL CHECK (severity IN ('Critical','Major','Minor','Cosmetic')),
    status          VARCHAR(16)  NOT NULL DEFAULT 'Open' CHECK (status IN ('Open','In Progress','Resolved','Closed','Deferred')),
    component       VARCHAR(128),
    root_cause      TEXT,
    resolution      TEXT,
    reported_by     VARCHAR(128),
    assigned_to     VARCHAR(128),
    reported_at     DATE NOT NULL DEFAULT CURRENT_DATE,
    resolved_at     DATE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- -----------------------------------------------------------------------------
-- Seed data — 3 sample patients with studies/series for development
-- -----------------------------------------------------------------------------
INSERT INTO patients (patient_id, name, date_of_birth, gender) VALUES
    ('PAT-00001', 'SMITH^JOHN^WILLIAM',    '1958-04-12', 'M'),
    ('PAT-00002', 'DOE^JANE^MARIE',        '1972-09-27', 'F'),
    ('PAT-00003', 'JOHNSON^ROBERT^PAUL',   '1945-01-03', 'M')
ON CONFLICT (patient_id) DO NOTHING;

INSERT INTO studies (study_instance_uid, patient_id, study_date, study_description, accession_number, modality) VALUES
    ('1.2.840.10008.5.1.4.1.1.2.0001', 1, '2025-01-15', 'CT Chest with Contrast', 'ACC-2025-001', 'CT'),
    ('1.2.840.10008.5.1.4.1.1.4.0001',  2, '2025-02-20', 'MRI Brain wo Contrast',  'ACC-2025-002', 'MR'),
    ('1.2.840.10008.5.1.4.1.1.2.0002',  3, '2025-03-05', 'CT Abdomen/Pelvis',       'ACC-2025-003', 'CT')
ON CONFLICT (study_instance_uid) DO NOTHING;

INSERT INTO series (series_instance_uid, study_id, series_number, series_description, modality, image_count) VALUES
    ('1.2.840.10008.5.1.4.1.1.2.0001.1', 1, 1, 'Axial Chest',       'CT', 120),
    ('1.2.840.10008.5.1.4.1.1.2.0001.2', 1, 2, 'Coronal Reformat',  'CT',  60),
    ('1.2.840.10008.5.1.4.1.1.4.0001.1', 2, 1, 'T1 Axial Brain',    'MR',  24),
    ('1.2.840.10008.5.1.4.1.1.4.0001.2', 2, 2, 'T2 FLAIR Brain',    'MR',  24),
    ('1.2.840.10008.5.1.4.1.1.2.0002.1', 3, 1, 'Axial Abdomen',     'CT',  80)
ON CONFLICT (series_instance_uid) DO NOTHING;
