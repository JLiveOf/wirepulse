CREATE TABLE IF NOT EXISTS donations (
  message_id TEXT PRIMARY KEY NOT NULL,
  alias TEXT NOT NULL,
  approved INTEGER NOT NULL DEFAULT 0 CHECK (approved IN (0, 1))
);

CREATE INDEX IF NOT EXISTS approved_alias ON donations (approved, alias);
