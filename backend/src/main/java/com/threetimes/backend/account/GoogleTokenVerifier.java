package com.threetimes.backend.account;

import java.net.URI;
import java.net.URLEncoder;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.util.Set;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Component;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.threetimes.backend.common.ApiException;

/**
 * Verifică tokenul primit de aplicație de la „Continuă cu Google” (Credential Manager pe Android), la Google
 * (oauth2.googleapis.com/tokeninfo): semnătura și expirarea le verifică Google; aici verificăm că tokenul e pentru
 * aplicația noastră (aud = GOOGLE_CLIENT_ID, clientul Web din Google Cloud), emisă de Google, cu emailul verificat.
 * GOOGLE_CLIENT_ID se pune în backend/.env (nu e secret, dar stă într-un singur loc; aplicația îl cere de la server).
 */
@Component
public class GoogleTokenVerifier {

    private static final Logger log = LoggerFactory.getLogger(GoogleTokenVerifier.class);
    private static final Set<String> ISSUERS = Set.of("accounts.google.com", "https://accounts.google.com");

    /** Ce aflăm din tokenul Google: id-ul contului Google, emailul (verificat), prenumele și numele. */
    public record GoogleUser(String sub, String email, String firstName, String lastName) {
    }

    private final String clientId;
    private final ObjectMapper json;
    private final HttpClient http = HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(5)).build();

    public GoogleTokenVerifier(@Value("${threetimes.google-client-id:}") String clientId, ObjectMapper json) {
        this.clientId = clientId == null ? "" : clientId.trim();
        this.json = json;
    }

    /** ID-ul clientului Web (gol dacă nu e pus): aplicația îl cere ca să știe pentru cine cere tokenul. */
    public String clientId() {
        return clientId;
    }

    public GoogleUser verify(String idToken) {
        if (clientId.isEmpty())
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "Conectarea cu Google nu e încă pornită pe server.");
        if (idToken == null || idToken.isBlank() || idToken.length() > 4096)
            throw ApiException.badRequest("Lipsește răspunsul de la Google.");
        JsonNode info;
        try {
            var request = HttpRequest.newBuilder()
                    .uri(URI.create("https://oauth2.googleapis.com/tokeninfo?id_token="
                            + URLEncoder.encode(idToken.trim(), StandardCharsets.UTF_8)))
                    .timeout(Duration.ofSeconds(8))
                    .GET().build();
            var response = http.send(request, HttpResponse.BodyHandlers.ofString());
            if (response.statusCode() != 200)
                throw new ApiException(HttpStatus.UNAUTHORIZED, "Google n-a confirmat contul. Mai încearcă o dată.");
            info = json.readTree(response.body());
        } catch (ApiException e) {
            throw e;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "Google nu răspunde acum. Mai încearcă puțin mai târziu.");
        } catch (Exception e) {
            log.warn("[cont] Verificarea Google n-a mers: {}", e.getMessage());
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "Google nu răspunde acum. Mai încearcă puțin mai târziu.");
        }
        String aud = info.path("aud").asText("");
        String iss = info.path("iss").asText("");
        String sub = info.path("sub").asText("");
        String email = info.path("email").asText("").trim().toLowerCase(java.util.Locale.ROOT);
        boolean verified = "true".equalsIgnoreCase(info.path("email_verified").asText(""));
        long exp = info.path("exp").asLong(0);
        if (!clientId.equals(aud) || !ISSUERS.contains(iss) || sub.isEmpty() || exp * 1000 < System.currentTimeMillis()) {
            log.warn("[cont] Token Google respins (aud {}, iss {}).", aud, iss);
            throw new ApiException(HttpStatus.UNAUTHORIZED, "Google n-a confirmat contul. Mai încearcă o dată.");
        }
        if (email.isEmpty() || !verified)
            throw new ApiException(HttpStatus.UNAUTHORIZED, "Contul Google nu are un email verificat.");
        return new GoogleUser(sub, email, text(info, "given_name"), text(info, "family_name"));
    }

    private static String text(JsonNode info, String field) {
        String v = info.path(field).asText("").trim();
        return v.isEmpty() ? null : v;
    }
}
