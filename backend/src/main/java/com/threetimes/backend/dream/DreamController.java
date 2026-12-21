package com.threetimes.backend.dream;

import java.util.List;
import java.util.Locale;
import java.util.UUID;

import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import com.threetimes.backend.common.ApiException;
import com.threetimes.backend.common.DeviceIds;
import com.threetimes.backend.dream.DreamRepository.Idea;
import com.threetimes.backend.emotion.EmotionService;
import com.threetimes.backend.emotion.Verdict;

/**
 * „Orașul visat” (Viitor): idei pentru loc, văzute în AR ca schițe din lumină, votate de ceilalți.
 * <pre>
 * GET    /api/v1/dreams/nearby?lat&amp;lng&amp;radius   ideile din jur (cele ascunse nu)
 * GET    /api/v1/dreams/top?limit                   cele mai dorite schimbări (pe hartă)
 * POST   /api/v1/dreams                             {id, kind, text, latitude, longitude, altitude, headingDegrees, accuracyMeters}
 * POST   /api/v1/dreams/{id}/vote?on=true|false     votez / îmi retrag votul
 * POST   /api/v1/dreams/{id}/report                 {reason}; la 3 raportări se ascunde
 * DELETE /api/v1/dreams/{id}                        doar cine a pus-o
 * </pre>
 * Cere antetul X-Device-Id la scriere. Textul trece prin moderarea AI, ca urmele (refuzat → 422 cu motivul).
 */
@RestController
@RequestMapping("/api/v1/dreams")
public class DreamController {

    public static final List<String> KINDS =
            List.of("TREE", "BENCH", "FOUNTAIN", "BIKE", "LIGHT", "PLAY", "FLOWERS", "BUILDING", "OTHER");
    static final int MAX_TEXT = 140;
    static final int PER_HOUR = 6;
    static final int REPORTS_TO_HIDE = 3;
    // Timișoara și împrejurimile (ca harta).
    static final double MIN_LAT = 45.6, MAX_LAT = 45.9, MIN_LNG = 21.0, MAX_LNG = 21.45;

    public record CreateRequest(String id, String kind, String variant, String text, Double latitude, Double longitude,
                                Double altitude, Float headingDegrees, Float accuracyMeters) {
    }

    public record ReportRequest(String reason) {
    }

    public record Ideas(List<Idea> ideas) {
    }

    private final DreamRepository repository;
    private final DeviceIds devices;
    private final EmotionService ai;
    private final DreamShaper shaper;

    public DreamController(DreamRepository repository, DeviceIds devices, EmotionService ai, DreamShaper shaper) {
        this.repository = repository;
        this.devices = devices;
        this.ai = ai;
        this.shaper = shaper;
    }

    @GetMapping("/nearby")
    public Ideas nearby(@RequestParam double lat, @RequestParam double lng,
                        @RequestParam(defaultValue = "150") double radius,
                        @RequestParam(defaultValue = "40") int limit,
                        @RequestHeader(value = DeviceIds.HEADER, required = false) String device) {
        double r = Math.max(1, Math.min(radius, 500));
        int n = Math.max(1, Math.min(limit, 80));
        return new Ideas(repository.nearby(lat, lng, r, n, devices.optional(device)));
    }

    @GetMapping("/top")
    public Ideas top(@RequestParam(defaultValue = "30") int limit,
                     @RequestHeader(value = DeviceIds.HEADER, required = false) String device) {
        return new Ideas(repository.top(Math.max(1, Math.min(limit, 100)), devices.optional(device)));
    }

    @PostMapping
    public ResponseEntity<Idea> create(@RequestHeader(value = DeviceIds.HEADER, required = false) String deviceId,
                                       @RequestBody CreateRequest body) {
        String owner = devices.require(deviceId);
        if (body == null || body.latitude() == null || body.longitude() == null)
            throw ApiException.badRequest("Lipsește locul ideii.");
        double lat = body.latitude(), lng = body.longitude();
        if (lat < MIN_LAT || lat > MAX_LAT || lng < MIN_LNG || lng > MAX_LNG)
            throw ApiException.badRequest("Orașul visat e doar în Timișoara.");
        String kind = body.kind() == null ? "OTHER" : body.kind().trim().toUpperCase(Locale.ROOT);
        if (!KINDS.contains(kind)) kind = "OTHER";
        String variant = body.variant() == null ? "" : body.variant().trim().toUpperCase(Locale.ROOT);
        if (!DreamShaper.VARIANTS.contains(variant)) variant = "";
        if (!kind.equals("BUILDING")) variant = "";
        String text = body.text() == null ? "" : body.text().trim();
        if (text.length() > MAX_TEXT)
            throw ApiException.badRequest("Fraza e prea lungă (cel mult " + MAX_TEXT + " de caractere).");
        UUID id;
        try {
            id = body.id() == null ? UUID.randomUUID() : UUID.fromString(body.id());
        } catch (IllegalArgumentException e) {
            throw ApiException.badRequest("Id-ul ideii nu e valid.");
        }
        if (repository.find(id, owner).isPresent()) return ResponseEntity.ok(repository.find(id, owner).get());
        if (repository.recent(owner) >= PER_HOUR)
            throw ApiException.badRequest("Ai pus mai multe idei în ultima oră. Mai încearcă puțin mai târziu.");

        Verdict verdict = text.isEmpty() ? Verdict.ok() : ai.verdict(text);
        if (verdict.blocked()) throw new ApiException(HttpStatus.UNPROCESSABLE_ENTITY, verdict.reason());

        // „Altceva” (sau o clădire fără fel): forma o alegem după frază.
        if (kind.equals("OTHER") || (kind.equals("BUILDING") && variant.isEmpty())) {
            var shape = shaper.shape(text);
            if (kind.equals("OTHER") && shape.isPresent()) {
                kind = shape.get().kind();
                variant = shape.get().variant();
            } else if (kind.equals("BUILDING")) {
                variant = shape.filter(s -> s.kind().equals("BUILDING")).map(DreamShaper.Shape::variant).orElse("PLAIN");
            }
            if (!kind.equals("BUILDING")) variant = "";
            else if (!DreamShaper.VARIANTS.contains(variant)) variant = "PLAIN";
        }

        repository.insert(id, kind, variant, text, lat, lng, body.altitude() == null ? 0 : body.altitude(),
                body.headingDegrees() == null ? 0f : body.headingDegrees(),
                body.accuracyMeters() == null ? 0f : body.accuracyMeters(),
                owner, verdict.verdict(), verdict.reason());
        repository.vote(id, owner, true);   // cine o pune, o și vrea
        return ResponseEntity.status(HttpStatus.CREATED).body(repository.find(id, owner).orElseThrow());
    }

    @PostMapping("/{id}/vote")
    public Idea vote(@PathVariable UUID id, @RequestParam(defaultValue = "true") boolean on,
                     @RequestHeader(value = DeviceIds.HEADER, required = false) String deviceId) {
        String me = devices.require(deviceId);
        if (repository.find(id, me).isEmpty()) throw ApiException.notFound();
        repository.vote(id, me, on);
        return repository.find(id, me).orElseThrow(ApiException::notFound);
    }

    @PostMapping("/{id}/report")
    public ResponseEntity<Void> report(@PathVariable UUID id,
                                       @RequestHeader(value = DeviceIds.HEADER, required = false) String deviceId,
                                       @RequestBody(required = false) ReportRequest body) {
        String me = devices.require(deviceId);
        if (repository.find(id, me).isEmpty()) throw ApiException.notFound();
        String reason = body == null || body.reason() == null ? "" : body.reason().trim();
        if (reason.length() > 200) reason = reason.substring(0, 200);
        repository.report(id, me, reason, REPORTS_TO_HIDE);
        return ResponseEntity.noContent().build();
    }

    @DeleteMapping("/{id}")
    public ResponseEntity<Void> delete(@PathVariable UUID id,
                                       @RequestHeader(value = DeviceIds.HEADER, required = false) String deviceId) {
        String me = devices.require(deviceId);
        String owner = repository.ownerOf(id).orElseThrow(ApiException::notFound);
        if (!owner.equals(me)) throw new ApiException(HttpStatus.FORBIDDEN, "Poți șterge doar ideile tale.");
        repository.delete(id);
        return ResponseEntity.noContent().build();
    }
}
