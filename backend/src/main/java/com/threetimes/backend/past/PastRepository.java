package com.threetimes.backend.past;

import java.sql.ResultSet;
import java.sql.SQLException;
import java.sql.Types;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.UUID;

import org.springframework.jdbc.core.namedparam.MapSqlParameterSource;
import org.springframework.jdbc.core.namedparam.NamedParameterJdbcTemplate;
import org.springframework.stereotype.Repository;

/**
 * Trecutul corectat din admin (migrarea V12): textele notițelor și ale ghidului, alinierea comună a clădirilor,
 * alinierile trimise de telefoane și sugestiile utilizatorilor.
 */
@Repository
public class PastRepository {

    public record Text(String key, String label, String noteText, String guideText, String updatedAt) {
    }

    public record Offset(String id, float x, float y, float z, float yaw, String updatedAt) {
    }

    public record Alignment(String id, String place, float x, float y, float z, float yaw, String createdAt) {
    }

    public record Suggestion(String id, String place, Integer year, String text, String status, String createdAt) {
    }

    private final NamedParameterJdbcTemplate jdbc;

    public PastRepository(NamedParameterJdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    private static String iso(ResultSet rs, String column) throws SQLException {
        OffsetDateTime t = rs.getObject(column, OffsetDateTime.class);
        return t == null ? null : t.withOffsetSameInstant(ZoneOffset.UTC).format(DateTimeFormatter.ISO_OFFSET_DATE_TIME);
    }

    // ---------------------------------------------------------------- texte

    public List<Text> texts() {
        return jdbc.query("SELECT key, label, note_text, guide_text, updated_at FROM past_text ORDER BY sort_order, key",
                new MapSqlParameterSource(),
                (rs, n) -> new Text(rs.getString("key"), rs.getString("label"), rs.getString("note_text"),
                        rs.getString("guide_text"), iso(rs, "updated_at")));
    }

    /** Doar textele care există deja (cheile vin din aplicație, prin migrare); întoarce false dacă nu există. */
    public boolean updateText(String key, String noteText, String guideText) {
        return jdbc.update("""
                UPDATE past_text SET note_text = :note, guide_text = :guide, updated_at = now() WHERE key = :key
                """, new MapSqlParameterSource("key", key).addValue("note", noteText, Types.VARCHAR)
                        .addValue("guide", guideText, Types.VARCHAR)) > 0;
    }

    // ---------------------------------------------------------------- alinierea comună

    public List<Offset> offsets() {
        return jdbc.query("SELECT id, x, y, z, yaw, updated_at FROM past_offset ORDER BY id",
                new MapSqlParameterSource(),
                (rs, n) -> new Offset(rs.getString("id"), rs.getFloat("x"), rs.getFloat("y"), rs.getFloat("z"),
                        rs.getFloat("yaw"), iso(rs, "updated_at")));
    }

    public void setOffset(String id, float x, float y, float z, float yaw) {
        jdbc.update("""
                INSERT INTO past_offset (id, x, y, z, yaw, updated_at) VALUES (:id, :x, :y, :z, :yaw, now())
                ON CONFLICT (id) DO UPDATE SET x = :x, y = :y, z = :z, yaw = :yaw, updated_at = now()
                """, new MapSqlParameterSource("id", id).addValue("x", x).addValue("y", y).addValue("z", z)
                .addValue("yaw", yaw));
    }

    public boolean deleteOffset(String id) {
        return jdbc.update("DELETE FROM past_offset WHERE id = :id", new MapSqlParameterSource("id", id)) > 0;
    }

    // ---------------------------------------------------------------- alinierile de pe telefoane

    public void addAlignment(String place, String owner, float x, float y, float z, float yaw) {
        jdbc.update("""
                INSERT INTO past_alignment (id, place, owner_hash, x, y, z, yaw)
                VALUES (:id, :place, :owner, :x, :y, :z, :yaw)
                """, new MapSqlParameterSource("id", UUID.randomUUID()).addValue("place", place).addValue("owner", owner)
                .addValue("x", x).addValue("y", y).addValue("z", z).addValue("yaw", yaw));
    }

    public List<Alignment> alignments() {
        return jdbc.query("""
                SELECT id, place, x, y, z, yaw, created_at FROM past_alignment ORDER BY created_at DESC LIMIT 100
                """, new MapSqlParameterSource(), (rs, n) -> alignment(rs));
    }

    public Alignment alignment(UUID id) {
        return jdbc.query("SELECT id, place, x, y, z, yaw, created_at FROM past_alignment WHERE id = :id",
                new MapSqlParameterSource("id", id), (rs, n) -> alignment(rs)).stream().findFirst().orElse(null);
    }

    private static Alignment alignment(ResultSet rs) throws SQLException {
        return new Alignment(rs.getString("id"), rs.getString("place"), rs.getFloat("x"), rs.getFloat("y"),
                rs.getFloat("z"), rs.getFloat("yaw"), iso(rs, "created_at"));
    }

    // ---------------------------------------------------------------- sugestii

    public void addSuggestion(String place, Integer year, String text, String owner) {
        jdbc.update("""
                INSERT INTO past_suggestion (id, place, year, text, owner_hash) VALUES (:id, :place, :year, :text, :owner)
                """, new MapSqlParameterSource("id", UUID.randomUUID()).addValue("place", place, Types.VARCHAR)
                .addValue("year", year, Types.INTEGER).addValue("text", text).addValue("owner", owner));
    }

    /** Câte sugestii a trimis telefonul în ultima oră (ca să nu se umple adminul cu mesaje repetate). */
    public int recentSuggestions(String owner) {
        Integer n = jdbc.queryForObject("""
                SELECT count(*) FROM past_suggestion WHERE owner_hash = :owner AND created_at > now() - INTERVAL '1 hour'
                """, new MapSqlParameterSource("owner", owner), Integer.class);
        return n == null ? 0 : n;
    }

    public List<Suggestion> suggestions() {
        return jdbc.query("""
                SELECT id, place, year, text, status, created_at FROM past_suggestion
                ORDER BY (status = 'new') DESC, created_at DESC LIMIT 200
                """, new MapSqlParameterSource(),
                (rs, n) -> new Suggestion(rs.getString("id"), rs.getString("place"), (Integer) rs.getObject("year"),
                        rs.getString("text"), rs.getString("status"), iso(rs, "created_at")));
    }

    public boolean setSuggestionStatus(UUID id, String status) {
        return jdbc.update("UPDATE past_suggestion SET status = :status WHERE id = :id",
                new MapSqlParameterSource("id", id).addValue("status", status)) > 0;
    }
}
