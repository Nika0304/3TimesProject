package com.threetimes.backend.past;

import java.util.List;
import java.util.UUID;

import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import com.threetimes.backend.common.ApiException;
import com.threetimes.backend.past.PastRepository.Alignment;
import com.threetimes.backend.past.PastRepository.Offset;
import com.threetimes.backend.past.PastRepository.Suggestion;
import com.threetimes.backend.past.PastRepository.Text;

/**
 * Trecutul în admin (protejat de AdminAuth, ca restul /api/v1/admin/*):
 * <pre>
 * GET    /api/v1/admin/trecut                              tot: texte, alinierea comună, alinieri trimise, sugestii
 * POST   /api/v1/admin/trecut/texts  {"key","noteText","guideText"}   schimbă textele unei notițe
 * POST   /api/v1/admin/trecut/offsets {"id","x","y","z","yaw"}         alinierea comună a unei clădiri
 * DELETE /api/v1/admin/trecut/offsets/{id}                             fără aliniere comună
 * POST   /api/v1/admin/trecut/alignments/{id}/apply                    o aliniere trimisă devine cea comună
 * POST   /api/v1/admin/trecut/suggestions/{id}?status=done|dismissed|new
 * </pre>
 */
@RestController
@RequestMapping("/api/v1/admin/trecut")
public class PastAdminController {

    public record Overview(List<Text> texts, List<Offset> offsets, List<Alignment> alignments,
                           List<Suggestion> suggestions) {
    }

    public record TextRequest(String key, String noteText, String guideText) {
    }

    public record OffsetRequest(String id, Float x, Float y, Float z, Float yaw) {
    }

    private final PastRepository repository;

    public PastAdminController(PastRepository repository) {
        this.repository = repository;
    }

    @GetMapping
    public Overview overview() {
        return new Overview(repository.texts(), repository.offsets(), repository.alignments(), repository.suggestions());
    }

    @PostMapping("/texts")
    public ResponseEntity<Void> text(@RequestBody TextRequest body) {
        if (body == null || body.key() == null) throw ApiException.badRequest("Lipsește cheia.");
        if (!repository.updateText(body.key(), blankToNull(body.noteText()), blankToNull(body.guideText())))
            throw ApiException.notFound();
        return ResponseEntity.noContent().build();
    }

    @PostMapping("/offsets")
    public ResponseEntity<Void> offset(@RequestBody OffsetRequest body) {
        if (body == null || body.id() == null || body.id().isBlank() || body.id().length() > 80)
            throw ApiException.badRequest("Lipsește clădirea.");
        repository.setOffset(body.id().trim(), value(body.x()), value(body.y()), value(body.z()), value(body.yaw()));
        return ResponseEntity.noContent().build();
    }

    @DeleteMapping("/offsets/{id}")
    public ResponseEntity<Void> deleteOffset(@PathVariable String id) {
        repository.deleteOffset(id);
        return ResponseEntity.noContent().build();
    }

    @PostMapping("/alignments/{id}/apply")
    public ResponseEntity<Void> apply(@PathVariable UUID id) {
        Alignment a = repository.alignment(id);
        if (a == null) throw ApiException.notFound();
        repository.setOffset(a.place(), a.x(), a.y(), a.z(), a.yaw());
        return ResponseEntity.noContent().build();
    }

    @PostMapping("/suggestions/{id}")
    public ResponseEntity<Void> suggestion(@PathVariable UUID id, @RequestParam String status) {
        if (!List.of("new", "done", "dismissed").contains(status)) throw ApiException.badRequest("Stare necunoscută.");
        if (!repository.setSuggestionStatus(id, status)) throw ApiException.notFound();
        return ResponseEntity.noContent().build();
    }

    private static String blankToNull(String s) {
        return s == null || s.isBlank() ? null : s.trim();
    }

    private static float value(Float v) {
        return v == null || v.isNaN() || v.isInfinite() ? 0f : v;
    }
}
