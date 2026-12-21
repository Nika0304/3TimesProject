package com.threetimes.backend.contact;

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
import com.threetimes.backend.contact.ContactRepository.Message;

/**
 * Adminul (protejat de AdminAuth, ca restul /api/v1/admin):
 * <pre>
 * GET  /api/v1/admin/mesaje                         toate mesajele (întâi cele nerezolvate)
 * POST /api/v1/admin/mesaje/{id}?status=done|new    rezolvat / redeschis
 * </pre>
 */
@RestController
@RequestMapping("/api/v1/admin/mesaje")
public class ContactAdminController {

    public record Messages(List<Message> messages) {
    }

    private final ContactRepository repository;

    public ContactAdminController(ContactRepository repository) {
        this.repository = repository;
    }

    @GetMapping
    public Messages all() {
        return new Messages(repository.all());
    }

    @PostMapping("/{id}")
    public ResponseEntity<Void> status(@PathVariable UUID id, @RequestParam String status) {
        if (!List.of("new", "done").contains(status)) throw ApiException.badRequest("Stare necunoscută.");
        if (!repository.setStatus(id, status)) throw ApiException.notFound();
        return ResponseEntity.noContent().build();
    }
}
