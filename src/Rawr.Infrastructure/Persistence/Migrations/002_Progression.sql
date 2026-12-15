CREATE TABLE IF NOT EXISTS progression_configurations (
    configuration_version INTEGER PRIMARY KEY,
    canonical_json TEXT NOT NULL,
    candidate_sha256 TEXT NOT NULL CHECK (length(candidate_sha256) = 64 AND candidate_sha256 = lower(candidate_sha256) AND candidate_sha256 NOT GLOB '*[^0-9a-f]*'),
    source_sha256 TEXT NOT NULL CHECK (length(source_sha256) = 64 AND source_sha256 = lower(source_sha256) AND source_sha256 NOT GLOB '*[^0-9a-f]*'),
    source_format TEXT NOT NULL CHECK (source_format IN ('xlsx', 'csv')),
    progression_catalog_version TEXT NOT NULL,
    stage_manifest_version TEXT NOT NULL,
    source_catalog_version TEXT NOT NULL,
    source_stage_manifest_version TEXT NOT NULL,
    confirmed_at_utc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS active_progression_configuration (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    configuration_version INTEGER NOT NULL UNIQUE,
    FOREIGN KEY (configuration_version) REFERENCES progression_configurations(configuration_version)
);

CREATE TRIGGER IF NOT EXISTS progression_configurations_immutable_update
BEFORE UPDATE ON progression_configurations
BEGIN
    SELECT RAISE(ABORT, 'progression configurations are immutable');
END;

CREATE TRIGGER IF NOT EXISTS progression_configurations_immutable_delete
BEFORE DELETE ON progression_configurations
BEGIN
    SELECT RAISE(ABORT, 'progression configurations are immutable');
END;

CREATE INDEX IF NOT EXISTS progression_configurations_candidate_sha256
ON progression_configurations(candidate_sha256);
