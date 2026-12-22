package com.threetimes.backend.notification;

import java.sql.Types;
import java.time.OffsetDateTime;
import java.time.ZoneId;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.UUID;

import org.springframework.jdbc.core.namedparam.MapSqlParameterSource;
import org.springframework.jdbc.core.namedparam.NamedParameterJdbcTemplate;
import org.springframework.stereotype.Repository;

import com.threetimes.backend.common.Viewer;

/** Notificările din aplicație: cine le primește (cont sau telefon), citite sau nu. */
@Repository
public class NotificationRepository {

    static final int MAX_LIST = 50;
    private static final String MINE = Viewer.owned("n.user_id", "n.device_hash", "device", "user");
    private static final String[] MONTHS = {
            "ianuarie", "februarie", "martie", "aprilie", "mai", "iunie",
            "iulie", "august", "septembrie", "octombrie", "noiembrie", "decembrie"};

    public record Notification(String id, String kind, String title, String body, String createdAt, boolean read) {
    }

    private final NamedParameterJdbcTemplate jdbc;

    public NotificationRepository(NamedParameterJdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    /** O urmă (sau o urmă dintr-o capsulă), cu cine a lăsat-o: contul, sau telefonul dacă a lăsat-o fără cont. */
    public record TraceRef(UUID user, String device, boolean inCapsule, String type, String content,
                           OffsetDateTime createdAt) {
    }

    /** Emailul (verificat) și prenumele contului, pentru emailurile cu notificări. */
    public record Recipient(String email, String firstName) {
    }

    /** Urma (table = „trace” sau „capsule_item”), citită înainte de ștergere / ascundere. */
    public java.util.Optional<TraceRef> ref(boolean capsuleItem, UUID id) {
        return jdbc.query("SELECT user_id, owner_hash, type, content, created_at FROM %s WHERE id = :id"
                        .formatted(capsuleItem ? "capsule_item" : "trace"), new MapSqlParameterSource("id", id),
                (rs, n) -> new TraceRef(rs.getObject("user_id", UUID.class), rs.getString("owner_hash"), capsuleItem,
                        rs.getString("type"), rs.getString("content"), rs.getObject("created_at", OffsetDateTime.class)))
                .stream().findFirst();
    }

    public java.util.Optional<Recipient> recipient(UUID user) {
        if (user == null) return java.util.Optional.empty();
        return jdbc.query("SELECT email, first_name FROM app_user WHERE id = :u AND email_verified AND email IS NOT NULL",
                new MapSqlParameterSource("u", user),
                (rs, n) -> new Recipient(rs.getString("email"), rs.getString("first_name"))).stream().findFirst();
    }

    public void insert(UUID user, String device, String kind, String title, String body) {
        if (user == null && device == null) return;
        jdbc.update("""
                INSERT INTO notification (id, user_id, device_hash, kind, title, body)
                VALUES (:id, :user, :device, :kind, :title, :body)
                """, new MapSqlParameterSource()
                .addValue("id", UUID.randomUUID())
                .addValue("user", user, Types.OTHER)
                .addValue("device", device, Types.CHAR)
                .addValue("kind", kind)
                .addValue("title", title)
                .addValue("body", body));
    }

    public List<Notification> of(Viewer me) {
        return jdbc.query("""
                SELECT n.id, n.kind, n.title, n.body, n.created_at, n.read_at IS NOT NULL AS read
                FROM notification n
                WHERE %s
                ORDER BY n.created_at DESC
                LIMIT %d
                """.formatted(MINE, MAX_LIST), who(me), (rs, n) -> new Notification(
                rs.getObject("id", UUID.class).toString(),
                rs.getString("kind"),
                rs.getString("title"),
                rs.getString("body"),
                rs.getObject("created_at", OffsetDateTime.class).withOffsetSameInstant(ZoneOffset.UTC)
                        .format(DateTimeFormatter.ISO_OFFSET_DATE_TIME),
                rs.getBoolean("read")));
    }

    /** Marchează citită o notificare a mea (sau toate, dacă id e null). */
    public void markRead(Viewer me, UUID id) {
        jdbc.update("""
                UPDATE notification n SET read_at = now()
                WHERE n.read_at IS NULL AND %s %s
                """.formatted(MINE, id == null ? "" : "AND n.id = :id"), who(me).addValue("id", id));
    }

    private static MapSqlParameterSource who(Viewer me) {
        return new MapSqlParameterSource()
                .addValue("device", me.device(), Types.CHAR)
                .addValue("user", me.user(), Types.OTHER);
    }

    /** „25 noiembrie 2026”, ora României. */
    static String dateText(OffsetDateTime t) {
        var local = t.atZoneSameInstant(ZoneId.of("Europe/Bucharest"));
        return local.getDayOfMonth() + " " + MONTHS[local.getMonthValue() - 1] + " " + local.getYear();
    }
}
