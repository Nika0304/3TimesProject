package com.threetimes.backend.contact;

import java.sql.Types;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.UUID;

import org.springframework.jdbc.core.namedparam.MapSqlParameterSource;
import org.springframework.jdbc.core.namedparam.NamedParameterJdbcTemplate;
import org.springframework.stereotype.Repository;

/** Mesajele „Ia legătura cu noi” (migrarea V14). */
@Repository
public class ContactRepository {

    public record Message(String id, String reason, String text, String email, String status, String createdAt) {
    }

    private final NamedParameterJdbcTemplate jdbc;

    public ContactRepository(NamedParameterJdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    public void add(String reason, String text, String email, String owner) {
        jdbc.update("""
                INSERT INTO contact_message (id, reason, text, email, owner_hash) VALUES (:id, :reason, :text, :email, :owner)
                """, new MapSqlParameterSource("id", UUID.randomUUID()).addValue("reason", reason).addValue("text", text)
                .addValue("email", email, Types.VARCHAR).addValue("owner", owner));
    }

    /** Câte mesaje a trimis telefonul în ultima oră. */
    public int recent(String owner) {
        Integer n = jdbc.queryForObject("""
                SELECT count(*) FROM contact_message WHERE owner_hash = :owner AND created_at > now() - INTERVAL '1 hour'
                """, new MapSqlParameterSource("owner", owner), Integer.class);
        return n == null ? 0 : n;
    }

    public List<Message> all() {
        return jdbc.query("""
                SELECT id, reason, text, email, status, created_at FROM contact_message
                ORDER BY (status = 'new') DESC, created_at DESC LIMIT 300
                """, new MapSqlParameterSource(), (rs, n) -> {
                    OffsetDateTime t = rs.getObject("created_at", OffsetDateTime.class);
                    return new Message(rs.getString("id"), rs.getString("reason"), rs.getString("text"), rs.getString("email"),
                            rs.getString("status"),
                            t == null ? null : t.withOffsetSameInstant(ZoneOffset.UTC).format(DateTimeFormatter.ISO_OFFSET_DATE_TIME));
                });
    }

    public boolean setStatus(UUID id, String status) {
        return jdbc.update("UPDATE contact_message SET status = :status WHERE id = :id",
                new MapSqlParameterSource("id", id).addValue("status", status)) > 0;
    }
}
