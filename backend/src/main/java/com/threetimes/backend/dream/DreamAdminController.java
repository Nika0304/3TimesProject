package com.threetimes.backend.dream;

import java.util.List;
import java.util.UUID;

import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import com.threetimes.backend.common.ApiException;
import com.threetimes.backend.dream.DreamRepository.AdminIdea;

/**
 * Adminul pentru „Orașul visat” (protejat de AdminAuth, ca restul /api/v1/admin):
 * <pre>
 * GET  /api/v1/admin/visat                               toate ideile (întâi cele de verificat)
 * POST /api/v1/admin/visat/{id}?action=ok|hide|delete    e în regulă / ascunde / șterge
 * </pre>
 */
@RestController
@RequestMapping("/api/v1/admin/visat")
public class DreamAdminController {

    public record Ideas(List<AdminIdea> ideas) {
    }

    private final DreamRepository repository;

    public DreamAdminController(DreamRepository repository) {
        this.repository = repository;
    }

    @GetMapping
    public Ideas all() {
        return new Ideas(repository.all());
    }

    @PostMapping("/{id}")
    public ResponseEntity<Void> act(@PathVariable UUID id, @RequestParam String action) {
        boolean done = switch (action) {
            case "ok" -> repository.approve(id);
            case "hide" -> repository.hide(id);
            case "delete" -> repository.delete(id);
            default -> throw ApiException.badRequest("Acțiune necunoscută.");
        };
        if (!done) throw ApiException.notFound();
        return ResponseEntity.noContent().build();
    }
}
