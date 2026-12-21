package com.threetimes.backend.dream;

import java.sql.ResultSet;
import java.sql.SQLException;
import java.sql.Types;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.Optional;
import java.util.UUID;

import org.springframework.jdbc.core.namedparam.MapSqlParameterSource;
import org.springframework.jdbc.core.namedparam.NamedParameterJdbcTemplate;
import org.springframework.stereotype.Repository;

/** Ideile din „Orașul visat” (migrarea V16): ideea, voturile și raportările. */
@Repository
public class DreamRepository {

    /** O idee, cum o vede aplicația (fără cine a pus-o). */
    public record Idea(String id, String kind, String variant, String text, double latitude, double longitude, double altitude,
                       float headingDegrees, int votes, boolean myVote, boolean mine, boolean reported,
                       String createdAt, double distanceMeters) {
    }

    /** Pentru admin: și starea moderării, raportările și dacă e ascunsă. */
    public record AdminIdea(String id, String kind, String text, double latitude, double longitude, int votes,
                            int reports, String moderation, String moderationReason, boolean hidden, String createdAt) {
    }

    private static final String COLUMNS = """
            d.id, d.kind, d.variant, d.text, ST_Y(d.location::geometry) AS lat, ST_X(d.location::geometry) AS lng, d.altitude,
            d.heading_degrees, d.created_at, d.owner_hash = :device AS mine,
            (SELECT count(*) FROM dream_vote v WHERE v.idea_id = d.id) AS votes,
            EXISTS (SELECT 1 FROM dream_vote v WHERE v.idea_id = d.id AND v.voter_hash = :device) AS my_vote,
            EXISTS (SELECT 1 FROM dream_report r WHERE r.idea_id = d.id AND r.reporter_hash = :device) AS reported
            """;

    private final NamedParameterJdbcTemplate jdbc;

    public DreamRepository(NamedParameterJdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    private static MapSqlParameterSource device(String device) {
        return new MapSqlParameterSource().addValue("device", device == null ? "" : device, Types.CHAR);
    }

    public void insert(UUID id, String kind, String variant, String text, double lat, double lng, double altitude, float heading,
                       float accuracy, String owner, String moderation, String reason) {
        jdbc.update("""
                INSERT INTO dream_idea (id, kind, variant, text, location, altitude, heading_degrees, accuracy_meters,
                                        owner_hash, moderation, moderation_reason)
                VALUES (:id, :kind, :variant, :text, ST_SetSRID(ST_MakePoint(:lng, :lat), 4326)::geography, :altitude,
                        :heading, :accuracy, :owner, :moderation, :reason)
                ON CONFLICT (id) DO NOTHING
                """, device(owner).addValue("id", id).addValue("kind", kind).addValue("variant", variant == null ? "" : variant).addValue("text", text)
                .addValue("lat", lat).addValue("lng", lng).addValue("altitude", altitude)
                .addValue("heading", heading).addValue("accuracy", accuracy).addValue("owner", owner)
                .addValue("moderation", moderation).addValue("reason", reason == null ? "" : reason));
    }

    /** Câte idei a pus telefonul în ultima oră (să nu se umple orașul dintr-un singur telefon). */
    public int recent(String owner) {
        Integer n = jdbc.queryForObject(
                "SELECT count(*) FROM dream_idea WHERE owner_hash = :owner AND created_at > now() - INTERVAL '1 hour'",
                new MapSqlParameterSource("owner", owner), Integer.class);
        return n == null ? 0 : n;
    }

    public List<Idea> nearby(double lat, double lng, double radius, int limit, String device) {
        return jdbc.query("""
                SELECT %s, ST_Distance(d.location, ST_SetSRID(ST_MakePoint(:lng, :lat), 4326)::geography) AS distance
                FROM dream_idea d
                WHERE NOT d.hidden
                  AND ST_DWithin(d.location, ST_SetSRID(ST_MakePoint(:lng, :lat), 4326)::geography, :radius)
                ORDER BY distance
                LIMIT :limit
                """.formatted(COLUMNS), device(device).addValue("lat", lat).addValue("lng", lng)
                .addValue("radius", radius).addValue("limit", limit), DreamRepository::map);
    }

    /** Cele mai dorite schimbări (pe hartă): după voturi, apoi cele mai noi. */
    public List<Idea> top(int limit, String device) {
        return jdbc.query("""
                SELECT * FROM (SELECT %s, 0.0 AS distance FROM dream_idea d WHERE NOT d.hidden) q
                ORDER BY q.votes DESC, q.created_at DESC
                LIMIT :limit
                """.formatted(COLUMNS), device(device).addValue("limit", limit), DreamRepository::map);
    }

    public Optional<Idea> find(UUID id, String device) {
        return jdbc.query("SELECT " + COLUMNS + ", 0.0 AS distance FROM dream_idea d WHERE d.id = :id",
                device(device).addValue("id", id), DreamRepository::map).stream().findFirst();
    }

    public Optional<String> ownerOf(UUID id) {
        return jdbc.query("SELECT owner_hash FROM dream_idea WHERE id = :id",
                new MapSqlParameterSource("id", id), (rs, n) -> rs.getString(1)).stream().findFirst();
    }

    /** Votez sau îmi retrag votul. */
    public void vote(UUID id, String device, boolean on) {
        var p = device(device).addValue("id", id);
        if (on) jdbc.update("INSERT INTO dream_vote (idea_id, voter_hash) VALUES (:id, :device) ON CONFLICT DO NOTHING", p);
        else jdbc.update("DELETE FROM dream_vote WHERE idea_id = :id AND voter_hash = :device", p);
    }

    /** Raportare; la a treia, ideea se ascunde până o verifică adminul. Întoarce true dacă s-a ascuns acum. */
    public boolean report(UUID id, String device, String reason, int toHide) {
        jdbc.update("""
                INSERT INTO dream_report (idea_id, reporter_hash, reason) VALUES (:id, :device, :reason)
                ON CONFLICT DO NOTHING
                """, device(device).addValue("id", id).addValue("reason", reason == null ? "" : reason));
        return jdbc.update("""
                UPDATE dream_idea SET hidden = TRUE
                WHERE id = :id AND NOT hidden AND (SELECT count(*) FROM dream_report r WHERE r.idea_id = :id) >= :n
                """, new MapSqlParameterSource("id", id).addValue("n", toHide)) > 0;
    }

    public boolean delete(UUID id) {
        return jdbc.update("DELETE FROM dream_idea WHERE id = :id", new MapSqlParameterSource("id", id)) > 0;
    }

    // ---------------------------------------------------------------- admin

    public List<AdminIdea> all() {
        return jdbc.query("""
                SELECT d.id, d.kind, d.text, ST_Y(d.location::geometry) AS lat, ST_X(d.location::geometry) AS lng,
                       d.moderation, d.moderation_reason, d.hidden, d.created_at,
                       (SELECT count(*) FROM dream_vote v WHERE v.idea_id = d.id) AS votes,
                       (SELECT count(*) FROM dream_report r WHERE r.idea_id = d.id) AS reports
                FROM dream_idea d
                ORDER BY (d.hidden OR d.moderation <> 'ok' OR
                          EXISTS (SELECT 1 FROM dream_report r WHERE r.idea_id = d.id)) DESC, d.created_at DESC
                LIMIT 500
                """, new MapSqlParameterSource(), (rs, n) -> new AdminIdea(
                rs.getObject("id", UUID.class).toString(), rs.getString("kind"), rs.getString("text"),
                rs.getDouble("lat"), rs.getDouble("lng"), rs.getInt("votes"), rs.getInt("reports"),
                rs.getString("moderation"), rs.getString("moderation_reason"), rs.getBoolean("hidden"),
                iso(rs.getObject("created_at", OffsetDateTime.class))));
    }

    /** „E în regulă”: se vede din nou, raportările se șterg. */
    public boolean approve(UUID id) {
        jdbc.update("DELETE FROM dream_report WHERE idea_id = :id", new MapSqlParameterSource("id", id));
        return jdbc.update("UPDATE dream_idea SET hidden = FALSE, moderation = 'ok', moderation_reason = '' WHERE id = :id",
                new MapSqlParameterSource("id", id)) > 0;
    }

    public boolean hide(UUID id) {
        return jdbc.update("UPDATE dream_idea SET hidden = TRUE WHERE id = :id", new MapSqlParameterSource("id", id)) > 0;
    }

    // ---------------------------------------------------------------- mapare

    private static Idea map(ResultSet rs, int n) throws SQLException {
        return new Idea(
                rs.getObject("id", UUID.class).toString(),
                rs.getString("kind"),
                rs.getString("variant"),
                rs.getString("text"),
                rs.getDouble("lat"),
                rs.getDouble("lng"),
                rs.getDouble("altitude"),
                rs.getFloat("heading_degrees"),
                rs.getInt("votes"),
                rs.getBoolean("my_vote"),
                rs.getBoolean("mine"),
                rs.getBoolean("reported"),
                iso(rs.getObject("created_at", OffsetDateTime.class)),
                rs.getDouble("distance"));
    }

    private static String iso(OffsetDateTime t) {
        return t.withOffsetSameInstant(ZoneOffset.UTC).format(DateTimeFormatter.ISO_OFFSET_DATE_TIME);
    }
}
