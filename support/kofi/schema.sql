CREATE TABLE IF NOT EXISTS donations (
  message_id TEXT PRIMARY KEY NOT NULL,
  alias TEXT NOT NULL,
  approved INTEGER NOT NULL DEFAULT 0 CHECK (approved IN (0, 1))
);

CREATE INDEX IF NOT EXISTS approved_alias ON donations (approved, alias);

CREATE TABLE IF NOT EXISTS credit_optins (
  message_id TEXT PRIMARY KEY NOT NULL REFERENCES donations(message_id) ON DELETE CASCADE,
  alias TEXT NOT NULL CHECK(length(trim(alias)) BETWEEN 1 AND 80),
  evidence_ref TEXT NOT NULL CHECK(length(trim(evidence_ref)) BETWEEN 1 AND 100),
  granted INTEGER NOT NULL,
  expires INTEGER NOT NULL CHECK(expires > granted AND expires <= granted + 31536000)
);
