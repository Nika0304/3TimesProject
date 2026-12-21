-- Viitor: „capsula care crește” (17 dec). Cine trece pe lângă o capsulă sigilată (sub 20 m) o face să crească:
-- o vizită pe zi de telefon (ora României). Doar numărul ajunge în aplicație.
CREATE TABLE capsule_visit (
    capsule_id    UUID      NOT NULL REFERENCES capsule (id) ON DELETE CASCADE,
    visitor_hash  CHAR(64)  NOT NULL,
    day           DATE      NOT NULL,
    PRIMARY KEY (capsule_id, visitor_hash, day)
);
