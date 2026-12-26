package com.threetimes.backend.place;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.time.Duration;
import java.util.LinkedHashMap;
import java.util.Locale;
import java.util.Map;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;

/**
 * Numele locului pentru cartea poștală (strada și orașul), din coordonate:
 * <pre>
 * GET /api/v1/place?lat=44.3348&amp;lng=23.7786   →   {"name": "Calea București, Craiova"}
 * </pre>
 * Întrebăm OpenStreetMap (Nominatim), gratuit, cu regulile lor: cel mult o cerere pe secundă și un User-Agent cu
 * datele noastre. Răspunsurile se țin minte (pe pătrate de ~50 m), ca să nu întrebăm de două ori pentru același loc.
 * Dacă nu se află nimic, numele e gol, iar cartea apare fără loc.
 */
@RestController
@RequestMapping("/api/v1/place")
public class PlaceController {

    private static final Logger log = LoggerFactory.getLogger(PlaceController.class);
    private static final int CACHE_MAX = 2000;

    public record Place(String name) {
    }

    private final ObjectMapper json;
    private final HttpClient http = HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(3)).build();
    private final Map<String, String> cache = new LinkedHashMap<>(256, 0.75f, true) {
        @Override
        protected boolean removeEldestEntry(Map.Entry<String, String> eldest) {
            return size() > CACHE_MAX;
        }
    };
    private long lastCallAt;

    public PlaceController(ObjectMapper json) {
        this.json = json;
    }

    @GetMapping
    public Place name(@RequestParam double lat, @RequestParam double lng) {
        if (Double.isNaN(lat) || Double.isNaN(lng) || Math.abs(lat) > 90 || Math.abs(lng) > 180) return new Place("");
        String key = String.format(Locale.ROOT, "%.4f,%.4f", Math.round(lat * 2000) / 2000.0, Math.round(lng * 2000) / 2000.0);
        synchronized (cache) {
            String known = cache.get(key);
            if (known != null) return new Place(known);
        }
        String name = lookup(lat, lng);
        if (name != null) synchronized (cache) { cache.put(key, name); }
        return new Place(name == null ? "" : name);
    }

    private String lookup(double lat, double lng) {
        try {
            synchronized (this) {
                long wait = lastCallAt + 1100 - System.currentTimeMillis();
                if (wait > 0) Thread.sleep(wait);
                lastCallAt = System.currentTimeMillis();
            }
            var request = HttpRequest.newBuilder()
                    .uri(URI.create(String.format(Locale.ROOT,
                            "https://nominatim.openstreetmap.org/reverse?format=jsonv2&zoom=17&accept-language=ro&lat=%.6f&lon=%.6f",
                            lat, lng)))
                    .header("User-Agent", "3Times (proiect UPT; 3times.app@gmail.com)")
                    .timeout(Duration.ofSeconds(4))
                    .GET().build();
            var response = http.send(request, HttpResponse.BodyHandlers.ofString());
            if (response.statusCode() != 200) {
                log.info("[loc] OpenStreetMap a răspuns {}", response.statusCode());
                return null;
            }
            JsonNode address = json.readTree(response.body()).path("address");
            String street = first(address, "pedestrian", "square", "road", "footway", "neighbourhood", "suburb");
            String town = first(address, "city", "town", "village", "municipality", "county");
            if (town.isEmpty()) return street;
            return street.isEmpty() ? town : street + ", " + town;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            return null;
        } catch (Exception e) {
            log.info("[loc] Nu am aflat numele locului: {}", e.getMessage());
            return null;
        }
    }

    private static String first(JsonNode address, String... keys) {
        for (String k : keys) {
            String v = address.path(k).asText("").trim();
            if (!v.isEmpty()) return v;
        }
        return "";
    }
}
