package com.threetimes.backend.trace;

import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.List;

import org.springframework.jdbc.core.namedparam.MapSqlParameterSource;
import org.springframework.jdbc.core.namedparam.NamedParameterJdbcTemplate;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/**
 * Harta emoțiilor orașului: doar emoția, culoarea, locul (rotunjit la ~10 m) și ziua urmelor din ultimele zile, fără
 * conținut și fără cine le-a lăsat. Urmele ascunse după raportări nu intră.
 * <pre>
 * GET /api/v1/traces/mood?lat=&lng=&radius=&days=30   → {"points": [{"emotion","color","lat","lng","createdAt"}]}
 * </pre>
 */
@RestController
@RequestMapping("/api/v1/traces/mood")
public class MoodController {

    public record Point(String emotion, String color, double lat, double lng, String createdAt) {
    }

    public record Mood(List<Point> points) {
    }

    private final NamedParameterJdbcTemplate jdbc;

    public MoodController(NamedParameterJdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    @GetMapping
    public Mood mood(@RequestParam double lat, @RequestParam double lng,
                     @RequestParam(defaultValue = "5000") double radius, @RequestParam(defaultValue = "30") int days) {
        double r = Math.max(100, Math.min(15000, radius));
        int d = Math.max(1, Math.min(60, days));
        var points = jdbc.query("""
                SELECT t.emotion, t.color,
                       round(ST_Y(t.location::geometry)::numeric, 4) AS lat,
                       round(ST_X(t.location::geometry)::numeric, 4) AS lng,
                       t.created_at
                FROM trace t
                WHERE ST_DWithin(t.location, ST_SetSRID(ST_MakePoint(:lng, :lat), 4326)::geography, :radius)
                  AND NOT t.hidden
                  AND t.created_at > now() - make_interval(days => :days)
                ORDER BY t.created_at
                LIMIT 2000
                """, new MapSqlParameterSource("lat", lat).addValue("lng", lng).addValue("radius", r).addValue("days", d),
                (rs, n) -> {
                    OffsetDateTime t = rs.getObject("created_at", OffsetDateTime.class);
                    return new Point(rs.getString("emotion"), rs.getString("color"), rs.getDouble("lat"), rs.getDouble("lng"),
                            t == null ? null : t.withOffsetSameInstant(ZoneOffset.UTC).format(DateTimeFormatter.ISO_OFFSET_DATE_TIME));
                });
        return new Mood(points);
    }
}
