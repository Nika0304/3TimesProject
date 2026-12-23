package com.threetimes.backend.contact;

import java.util.List;
import java.util.regex.Pattern;

import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

import com.threetimes.backend.account.CodeMailer;
import com.threetimes.backend.common.ApiException;
import com.threetimes.backend.common.DeviceIds;

/**
 * „Ia legătura cu noi”, din aplicație:
 * <pre>
 * POST /api/v1/contact   {"reason": "problema" | "idee" | "altceva", "text", "email"?}
 * </pre>
 * Cere antetul X-Device-Id (ca urmele). Cel mult 5 mesaje pe oră de pe același telefon.
 * Mesajul se salvează pentru admin („Mesaje”) și pleacă și pe emailul aplicației (CodeMailer.sendContact).
 */
@RestController
@RequestMapping("/api/v1/contact")
public class ContactController {

    static final int MAX_TEXT = 2000;
    static final int PER_HOUR = 5;
    static final Pattern EMAIL = Pattern.compile("^[^\\s@]+@[^\\s@]+\\.[^\\s@]{2,}$");

    public record ContactRequest(String reason, String text, String email) {
    }

    private final ContactRepository repository;
    private final DeviceIds devices;
    private final CodeMailer mailer;

    public ContactController(ContactRepository repository, DeviceIds devices, CodeMailer mailer) {
        this.repository = repository;
        this.devices = devices;
        this.mailer = mailer;
    }

    @PostMapping
    @ResponseStatus(HttpStatus.CREATED)
    public void send(@RequestHeader(value = DeviceIds.HEADER, required = false) String deviceId,
                     @RequestBody ContactRequest body) {
        String owner = devices.require(deviceId);
        if (body == null) throw ApiException.badRequest("Scrie mesajul.");
        String reason = body.reason() == null ? "altceva" : body.reason().trim();
        if (!List.of("problema", "idee", "altceva").contains(reason)) reason = "altceva";
        String text = body.text() == null ? "" : body.text().trim();
        if (text.isEmpty()) throw ApiException.badRequest("Scrie mesajul.");
        if (text.length() > MAX_TEXT)
            throw ApiException.badRequest("Mesajul e prea lung (cel mult " + MAX_TEXT + " de caractere).");
        String email = body.email() == null ? null : body.email().trim();
        if (email != null && email.isEmpty()) email = null;
        if (email != null && (email.length() > 200 || !EMAIL.matcher(email).matches()))
            throw ApiException.badRequest("Adresa de email nu pare corectă.");
        if (repository.recent(owner) >= PER_HOUR)
            throw ApiException.badRequest("Ai trimis mai multe mesaje în ultima oră. Mai încearcă puțin mai târziu.");
        repository.add(reason, text, email, owner);
        String label = switch (reason) {
            case "problema" -> "Problemă";
            case "idee" -> "Idee";
            default -> "Altceva";
        };
        mailer.sendContact(label, text, email);
    }
}
