package com.threetimes.backend.past;

import java.util.List;

import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

import com.threetimes.backend.common.ApiException;
import com.threetimes.backend.common.DeviceIds;
import com.threetimes.backend.past.PastRepository.Offset;
import com.threetimes.backend.past.PastRepository.Text;

/**
 * Trecutul, pentru aplicație:
 * <pre>
 * GET  /api/v1/past/content       textele notițelor și ale ghidului + alinierea comună a clădirilor (din admin)
 * POST /api/v1/past/alignments    {"place", "x", "y", "z", "yaw"}  alinierea făcută pe telefon (propunere pentru admin)
 * POST /api/v1/past/suggestions   {"place", "year", "text"}        o sugestie pentru Trecut
 * </pre>
 * Cele două POST cer antetul X-Device-Id (ca urmele): serverul păstrează doar amprenta telefonului.
 */
@RestController
@RequestMapping("/api/v1/past")
public class PastController {

    static final int MAX_SUGGESTION = 1000;
    static final int SUGGESTIONS_PER_HOUR = 10;

    public record Content(List<Text> texts, List<Offset> offsets) {
    }

    public record AlignmentRequest(String place, Float x, Float y, Float z, Float yaw) {
    }

    public record SuggestionRequest(String place, Integer year, String text) {
    }

    private final PastRepository repository;
    private final DeviceIds devices;

    public PastController(PastRepository repository, DeviceIds devices) {
        this.repository = repository;
        this.devices = devices;
    }

    @GetMapping("/content")
    public Content content() {
        return new Content(repository.texts(), repository.offsets());
    }

    @PostMapping("/alignments")
    @ResponseStatus(HttpStatus.CREATED)
    public void alignment(@RequestHeader(value = DeviceIds.HEADER, required = false) String deviceId,
                          @RequestBody AlignmentRequest body) {
        String owner = devices.require(deviceId);
        if (body == null || body.place() == null || body.place().isBlank() || body.place().length() > 80)
            throw ApiException.badRequest("Lipsește clădirea.");
        float x = clamp(body.x(), 300), y = clamp(body.y(), 20), z = clamp(body.z(), 300), yaw = clamp(body.yaw(), 180);
        repository.addAlignment(body.place().trim(), owner, x, y, z, yaw);
    }

    @PostMapping("/suggestions")
    @ResponseStatus(HttpStatus.CREATED)
    public void suggestion(@RequestHeader(value = DeviceIds.HEADER, required = false) String deviceId,
                           @RequestBody SuggestionRequest body) {
        String owner = devices.require(deviceId);
        String text = body == null || body.text() == null ? "" : body.text().trim();
        if (text.isEmpty()) throw ApiException.badRequest("Scrie sugestia.");
        if (text.length() > MAX_SUGGESTION)
            throw ApiException.badRequest("Sugestia e prea lungă (cel mult " + MAX_SUGGESTION + " de caractere).");
        if (repository.recentSuggestions(owner) >= SUGGESTIONS_PER_HOUR)
            throw ApiException.badRequest("Ai trimis multe sugestii în ultima oră. Mai încearcă puțin mai târziu.");
        String place = body.place() == null ? null : body.place().trim();
        if (place != null && (place.isEmpty() || place.length() > 120)) place = null;
        Integer year = body.year() != null && body.year() > 1000 && body.year() < 3000 ? body.year() : null;
        repository.addSuggestion(place, year, text, owner);
    }

    private static float clamp(Float v, float limit) {
        if (v == null || v.isNaN() || v.isInfinite()) return 0f;
        return Math.max(-limit, Math.min(limit, v));
    }
}
