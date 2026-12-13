CREATE TABLE IF NOT EXISTS credit_optins (
  message_id TEXT PRIMARY KEY NOT NULL REFERENCES donations(message_id) ON DELETE CASCADE,
  alias TEXT NOT NULL CHECK(length(trim(alias)) BETWEEN 1 AND 80),
  evidence_ref TEXT NOT NULL CHECK(length(trim(evidence_ref)) BETWEEN 1 AND 100),
  granted INTEGER NOT NULL,
  expires INTEGER NOT NULL CHECK(expires > granted AND expires <= granted + 31536000)
);
