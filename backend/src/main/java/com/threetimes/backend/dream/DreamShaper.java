package com.threetimes.backend.dream;

import java.text.Normalizer;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Optional;

import org.springframework.stereotype.Service;

import com.threetimes.backend.emotion.GeminiClient;

/**
 * Forma unei idei din Orașul visat, după fraza omului: „aș vrea un patinoar aici” → o sală de sport; „o cafenea” →
 * o clădire-cafenea. Întâi cuvinte cheie (repede, fără AI); dacă nu se potrivește nimic, întreabă Gemini; altfel
 * rămâne „Altceva” (steaua de lumină).
 */
@Service
public class DreamShaper {

    /** Forma aleasă: felul (TREE, BENCH...) și, la clădiri, ce fel de clădire. */
    public record Shape(String kind, String variant) {
    }

    public static final List<String> VARIANTS = List.of("CAFE", "LIBRARY", "SPORT", "HOMES", "PLAIN");

    // Ordinea contează: întâi cele mai precise.
    private static final Map<String, Shape> WORDS = new LinkedHashMap<>();
    static {
        word(new Shape("BUILDING", "CAFE"), "cafenea", "cafea", "ceainarie", "patiserie", "cofetarie", "bistro", "restaurant", "cafe");
        word(new Shape("BUILDING", "LIBRARY"), "biblioteca", "carti", "librarie", "muzeu", "galerie", "centru cultural", "library");
        word(new Shape("BUILDING", "SPORT"), "patinoar", "sala de sport", "bazin", "piscina", "sport", "fitness", "teren de", "stadion", "arena");
        word(new Shape("BUILDING", "HOMES"), "locuinte", "apartamente", "bloc", "case", "camin", "locuit");
        word(new Shape("BUILDING", "PLAIN"), "cladire", "scoala", "gradinita", "spital", "cinema", "teatru", "piata acoperita", "magazin", "building");
        word(new Shape("BIKE", ""), "bicicl", "pista", "trotinet", "bike");
        word(new Shape("PLAY", ""), "loc de joaca", "joaca", "leagan", "tobogan", "copii", "playground");
        word(new Shape("FOUNTAIN", ""), "fantana", "cismea", "apa", "havuz", "fountain");
        word(new Shape("FLOWERS", ""), "flori", "floare", "gradina", "trandafir", "lalele", "flowers");
        word(new Shape("BENCH", ""), "banca", "banci", "sezut", "loc de stat", "bench");
        word(new Shape("LIGHT", ""), "lumina", "felinar", "iluminat", "becuri", "lampa", "light");
        word(new Shape("TREE", ""), "copac", "pom", "arbore", "umbra", "padure", "parc", "verdeata", "tree");
    }

    private static void word(Shape shape, String... words) {
        for (String w : words) WORDS.put(w, shape);
    }

    private final GeminiClient gemini;

    public DreamShaper(GeminiClient gemini) {
        this.gemini = gemini;
    }

    /** Forma pentru frază, sau goală dacă nu se potrivește nimic. */
    public Optional<Shape> shape(String text) {
        if (text == null || text.isBlank()) return Optional.empty();
        String plain = plain(text);
        for (var e : WORDS.entrySet()) if (plain.contains(e.getKey())) return Optional.of(e.getValue());
        return gemini.dreamShape(text, DreamController.KINDS, VARIANTS)
                .map(r -> new Shape(r[0], r[1]))
                .filter(s -> DreamController.KINDS.contains(s.kind()));
    }

    /** Fără diacritice, litere mici: „Fântână” → „fantana”. */
    static String plain(String s) {
        String n = Normalizer.normalize(s.toLowerCase(Locale.ROOT), Normalizer.Form.NFD);
        return n.replaceAll("\\p{M}", "").replace('ş', 's').replace('ţ', 't');
    }
}
