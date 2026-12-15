CREATE TABLE IF NOT EXISTS schema_info (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    version INTEGER NOT NULL
);

INSERT OR IGNORE INTO schema_info (id, version) VALUES (1, 1);

CREATE TABLE IF NOT EXISTS draw_state (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    revision INTEGER NOT NULL CHECK (revision >= 0)
);

INSERT OR IGNORE INTO draw_state (id, revision) VALUES (1, 0);

CREATE TABLE IF NOT EXISTS runs (
    run_id TEXT PRIMARY KEY,
    lifecycle TEXT NOT NULL,
    build_state TEXT NOT NULL,
    challenge_key TEXT NOT NULL,
    created_at_utc TEXT NOT NULL,
    version INTEGER NOT NULL CHECK (version >= 0),
    snapshot_json TEXT NOT NULL,
    audit_json TEXT NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_runs_single_committed
    ON runs (lifecycle)
    WHERE lifecycle = 'committed';

CREATE INDEX IF NOT EXISTS ix_runs_challenge_key ON runs (challenge_key);

CREATE TABLE IF NOT EXISTS run_events (
    event_id INTEGER PRIMARY KEY AUTOINCREMENT,
    run_id TEXT NOT NULL,
    lifecycle TEXT NOT NULL,
    occurred_at_utc TEXT NOT NULL,
    snapshot_json TEXT NOT NULL,
    FOREIGN KEY (run_id) REFERENCES runs (run_id)
);

CREATE INDEX IF NOT EXISTS ix_run_events_run_id ON run_events (run_id);

CREATE UNIQUE INDEX IF NOT EXISTS ux_run_events_single_terminal
    ON run_events (run_id)
    WHERE lifecycle IN ('completed', 'abandoned');

CREATE TABLE IF NOT EXISTS challenge_ledger (
    ledger_id INTEGER PRIMARY KEY AUTOINCREMENT,
    run_id TEXT NOT NULL UNIQUE,
    challenge_key TEXT NOT NULL,
    lifecycle TEXT NOT NULL,
    occurred_at_utc TEXT NOT NULL,
    FOREIGN KEY (run_id) REFERENCES runs (run_id)
);

CREATE INDEX IF NOT EXISTS ix_challenge_ledger_challenge_key ON challenge_ledger (challenge_key);

CREATE TABLE IF NOT EXISTS abandoned_items (
    challenge_key TEXT PRIMARY KEY
);
