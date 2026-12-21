-- Viitor: „Orașul visat” (17 dec). Pui în AR o idee pentru loc (un copac, o bancă, o fântână...), cu o frază;
-- ceilalți o văd ca o schiță din lumină și o votează. La „Altceva” (și la o clădire fără fel), forma o alege serverul
-- după frază (cuvinte cheie, apoi AI). Textul trece prin moderare (AI), ca urmele; după 3 raportări
-- ideea se ascunde până o verifică adminul.
CREATE TABLE dream_idea (
    id                    UUID         PRIMARY KEY,
    kind                  VARCHAR(16)  NOT NULL,
    variant               VARCHAR(16)  NOT NULL DEFAULT '',   -- la clădiri: CAFE, LIBRARY, SPORT, HOMES, PLAIN
    text                  VARCHAR(160) NOT NULL DEFAULT '',
    location              GEOGRAPHY(POINT, 4326) NOT NULL,
    altitude              DOUBLE PRECISION NOT NULL DEFAULT 0,
    heading_degrees       REAL         NOT NULL DEFAULT 0,
    accuracy_meters       REAL         NOT NULL DEFAULT 0,
    owner_hash            CHAR(64)     NOT NULL,
    moderation            VARCHAR(16)  NOT NULL DEFAULT 'ok',
    moderation_reason     VARCHAR(200) NOT NULL DEFAULT '',
    hidden                BOOLEAN      NOT NULL DEFAULT FALSE,
    created_at            TIMESTAMPTZ  NOT NULL DEFAULT now()
);
CREATE INDEX dream_idea_location_idx ON dream_idea USING GIST (location);
CREATE INDEX dream_idea_owner_idx ON dream_idea (owner_hash);

CREATE TABLE dream_vote (
    idea_id     UUID      NOT NULL REFERENCES dream_idea (id) ON DELETE CASCADE,
    voter_hash  CHAR(64)  NOT NULL,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    PRIMARY KEY (idea_id, voter_hash)
);

CREATE TABLE dream_report (
    idea_id        UUID      NOT NULL REFERENCES dream_idea (id) ON DELETE CASCADE,
    reporter_hash  CHAR(64)  NOT NULL,
    reason         VARCHAR(200) NOT NULL DEFAULT '',
    created_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
    PRIMARY KEY (idea_id, reporter_hash)
);
