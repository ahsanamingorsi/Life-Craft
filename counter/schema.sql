CREATE TABLE IF NOT EXISTS installs (
    device    TEXT PRIMARY KEY,
    platform  TEXT NOT NULL,
    version   TEXT NOT NULL,
    first_day TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS installs_day ON installs (first_day);
