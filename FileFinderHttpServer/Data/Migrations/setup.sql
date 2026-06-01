CREATE TABLE IF NOT EXISTS users (
    id SERIAL PRIMARY KEY,
    fullname TEXT NOT NULL,
    email TEXT,
    plan TEXT NOT NULL DEFAULT 'free',
    sessionid TEXT,
    createdatutc TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_users_email ON users(email) WHERE email IS NOT NULL;

CREATE TABLE IF NOT EXISTS user_google (
    userid INT PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
    googleid TEXT UNIQUE,
    access_token TEXT,
    refresh_token TEXT,
    access_expires_at TIMESTAMPTZ,
    driveindexfileid TEXT,
    driveindexrevision TEXT
);

CREATE TABLE IF NOT EXISTS user_files (
    id BIGSERIAL PRIMARY KEY,
    userid INT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    storedname TEXT NOT NULL,
    originalname TEXT NOT NULL,
    contenttype TEXT NOT NULL,
    sizebytes BIGINT NOT NULL,
    folder TEXT NOT NULL,
    uploadedatutc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    drivefileid TEXT
);

CREATE INDEX IF NOT EXISTS ix_user_files_userid ON user_files(userid);
CREATE INDEX IF NOT EXISTS ix_user_files_folder ON user_files(userid, folder);

CREATE TABLE IF NOT EXISTS search_history (
    id BIGSERIAL PRIMARY KEY,
    userid INT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    query TEXT NOT NULL,
    resultcount INT NOT NULL,
    executedatutc TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS ix_search_history_userid ON search_history(userid, executedatutc DESC);

CREATE TABLE IF NOT EXISTS file_events (
    id BIGSERIAL PRIMARY KEY,
    userid INT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    fileid BIGINT,
    action TEXT NOT NULL,
    filename TEXT NOT NULL,
    folder TEXT NOT NULL,
    sizebytes BIGINT,
    occurredatutc TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS ix_file_events_userid ON file_events(userid, occurredatutc DESC);

SELECT * FROM users;

SELECT * FROM user_files;
