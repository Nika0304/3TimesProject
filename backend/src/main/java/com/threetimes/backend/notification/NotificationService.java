package com.threetimes.backend.notification;

import java.util.UUID;

import org.springframework.stereotype.Service;
import org.springframework.transaction.support.TransactionSynchronization;
import org.springframework.transaction.support.TransactionSynchronizationManager;

import com.threetimes.backend.account.CodeMailer;
import com.threetimes.backend.notification.NotificationRepository.TraceRef;

/**
 * Notificările pentru lucrurile serioase care se întâmplă cu o urmă (decis 22 dec): ștearsă de moderatori, ascunsă
 * după raportări, readusă de moderatori. Apar în aplicație (Meniu → Notificări) și, la conturi cu emailul verificat,
 * pleacă și pe email. Emailul pleacă după ce schimbarea s-a salvat; dacă nu se poate trimite, nu se strică nimic.
 * Nu se trimite nimic la fiecare raportare, doar când urma ajunge ascunsă.
 */
@Service
public class NotificationService {

    private final NotificationRepository repository;
    private final CodeMailer mailer;

    public NotificationService(NotificationRepository repository, CodeMailer mailer) {
        this.repository = repository;
        this.mailer = mailer;
    }

    /** Urma (sau urma din capsulă) cu id-ul dat, citită înainte de a o șterge. */
    public java.util.Optional<TraceRef> ref(boolean capsuleItem, UUID id) {
        return repository.ref(capsuleItem, id);
    }

    public void traceRemoved(TraceRef t, String reason) {
        send(t, "TRACE_REMOVED", "Urmă ștearsă de moderatori",
                what(t) + " a fost ștearsă de moderatori."
                        + (reason == null || reason.isBlank() ? "" : "\nMotiv: " + reason.trim() + "."));
    }

    public void traceHidden(TraceRef t) {
        send(t, "TRACE_HIDDEN", "Urmă ascunsă după raportări",
                what(t) + " a fost raportată de mai mulți oameni, așa că e ascunsă până o verifică moderatorii. "
                        + "Dacă e în regulă, va fi din nou vizibilă.");
    }

    public void traceRestored(TraceRef t) {
        send(t, "TRACE_RESTORED", "Urma ta e din nou vizibilă",
                what(t) + " a fost verificată de moderatori și se vede din nou.");
    }

    private void send(TraceRef t, String kind, String title, String body) {
        repository.insert(t.user(), t.device(), kind, title, body);
        var to = repository.recipient(t.user()).orElse(null);
        if (to == null) return; // fără cont (sau email neverificat): doar în aplicație
        Runnable mail = () -> mailer.sendNotice(to.email(), to.firstName(), title,
                body + "\n\nO găsești și în aplicație, la Meniu → Notificări.");
        if (TransactionSynchronizationManager.isSynchronizationActive()) {
            TransactionSynchronizationManager.registerSynchronization(new TransactionSynchronization() {
                @Override
                public void afterCommit() {
                    mail.run();
                }
            });
        } else {
            mail.run();
        }
    }

    /** „Urma ta din 25 noiembrie 2026 („holaa”)” sau „Urma pe care ai pus-o într-o capsulă pe …”. */
    private static String what(TraceRef t) {
        String day = NotificationRepository.dateText(t.createdAt());
        String what = t.inCapsule() ? "Urma pe care ai pus-o într-o capsulă pe " + day : "Urma ta din " + day;
        String excerpt = excerpt(t);
        return excerpt == null ? what : what + " (" + excerpt + ")";
    }

    /** Câteva cuvinte din urmă, ca omul să știe care. */
    private static String excerpt(TraceRef t) {
        String text = t.content() == null ? "" : t.content().trim().replaceAll("\\s+", " ");
        if (!text.isEmpty()) return "„" + (text.length() > 60 ? text.substring(0, 57).trim() + "…" : text) + "”";
        if ("PHOTO".equals(t.type())) return "o poză";
        if ("VOICE".equals(t.type())) return "un mesaj vocal";
        return null;
    }
}
