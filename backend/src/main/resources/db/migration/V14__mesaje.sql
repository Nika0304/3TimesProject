-- 3Times, migrarea 14: „Ia legătura cu noi”. Mesajele trimise din aplicație (o problemă, o idee, altceva), cu email
-- opțional pentru răspuns. Le vede doar echipa, în admin („Mesaje”). Serverul păstrează doar amprenta telefonului.
CREATE TABLE contact_message (
    id          UUID PRIMARY KEY,
    reason      VARCHAR(20) NOT NULL CHECK (reason IN ('problema', 'idee', 'altceva')),
    text        TEXT NOT NULL,
    email       VARCHAR(200),
    owner_hash  CHAR(64) NOT NULL,
    status      VARCHAR(12) NOT NULL DEFAULT 'new' CHECK (status IN ('new', 'done')),
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX contact_message_owner_idx ON contact_message (owner_hash, created_at DESC);
CREATE INDEX contact_message_status_idx ON contact_message (status, created_at DESC);
