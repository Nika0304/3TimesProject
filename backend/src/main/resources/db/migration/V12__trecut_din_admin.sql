-- 3Times, migrarea 12: Trecutul se poate corecta din admin, fără o versiune nouă a aplicației.
--  past_text: notițele și poveștile ghidului vocal (cheie = titlul notiței; la Catedrală, titlu|an).
--             Pornesc cu textele din aplicație; aplicația le ia de aici când intră în Trecut.
--             O poveste a ghidului schimbată aici e citită de vocea telefonului (înregistrarea veche nu se mai potrivește).
--  past_offset: alinierea comună a clădirilor (cheie = „Opera”, „Palatul Weiss”, „Catedrala”...), în metri și grade,
--             în cadrul ancorei clădirii. E punctul de pornire pe toate telefoanele (fiecare își poate corecta local).
--  past_alignment: alinierile făcute pe telefoane (propuneri; adminul aplică una pentru toți).
--  past_suggestion: sugestiile utilizatorilor pentru Trecut (o corectură, o poveste, o amintire).
CREATE TABLE past_text (
    key         VARCHAR(80) PRIMARY KEY,
    label       VARCHAR(120) NOT NULL,
    note_text   TEXT,
    guide_text  TEXT,
    sort_order  INT NOT NULL DEFAULT 100,
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE past_offset (
    id          VARCHAR(80) PRIMARY KEY,
    x           REAL NOT NULL DEFAULT 0,
    y           REAL NOT NULL DEFAULT 0,
    z           REAL NOT NULL DEFAULT 0,
    yaw         REAL NOT NULL DEFAULT 0,
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE past_alignment (
    id          UUID PRIMARY KEY,
    place       VARCHAR(80) NOT NULL,
    owner_hash  CHAR(64) NOT NULL,
    x           REAL NOT NULL,
    y           REAL NOT NULL,
    z           REAL NOT NULL,
    yaw         REAL NOT NULL,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX past_alignment_place_idx ON past_alignment (place, created_at DESC);

CREATE TABLE past_suggestion (
    id          UUID PRIMARY KEY,
    place       VARCHAR(120),
    year        INT,
    text        TEXT NOT NULL,
    owner_hash  CHAR(64) NOT NULL,
    status      VARCHAR(12) NOT NULL DEFAULT 'new',   -- new / done / dismissed
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX past_suggestion_status_idx ON past_suggestion (status, created_at DESC);

INSERT INTO past_text (key, label, note_text, guide_text, sort_order) VALUES
    ('Opera', 'Opera din 1900', NULL, 'Bun venit în Timișoara anului 1900. În fața ta e Teatrul orașului, ridicat între 1871 și 1875 după planurile arhitecților vienezi Fellner și Helmer, cei care au construit teatre în tot imperiul. Fațada e în stil neorenascentist: arcade la intrare, o logie cu trei arce, statui în nișe și medalioane sub cornișă. Locul pe care stai acum era pe atunci aproape gol. Zidurile vechii cetăți tocmai erau dărâmate, iar piața și palatele din jurul ei urmau abia să apară. Seara, străzile erau luminate electric: Timișoara avea iluminat public electric încă din 1884. Întoarce-te încet spre clădirile din jur și ascultă cum se schimbă orașul.', 1),
    ('Palatul Lloyd', 'Palatul Lloyd', 'Palatul Lloyd, terminat în 1912: prima clădire ridicată în piață după Teatru. Arhitect Lipót Baumhorn, constructor Arnold Merbl.', 'Palatul Lloyd, terminat în 1912, a fost prima clădire ridicată în piață după Teatru. L-a proiectat arhitectul Lipót Baumhorn, iar constructor a fost Arnold Merbl. Cu el începe partea de vest a pieței, promenada pe care timișorenii o numeau Corso, unde lumea ieșea la plimbare.', 10),
    ('Palatul Neuhausz', 'Palatul Neuhausz', 'Palatul Neuhausz, 1910–1912: ridicat de întreprinzătorul Ernő Neuhausz, după planurile lui László Székely, arhitectul-șef al orașului.', 'Palatul Neuhausz a fost ridicat între 1910 și 1912 de întreprinzătorul Ernő Neuhausz. Planurile sunt ale lui László Székely, arhitectul-șef al orașului, care a desenat o bună parte din piața pe care o vezi.', 10),
    ('Palatul Merbl', 'Palatul Merbl', 'Palatul Merbl, 1911–1912: casa lui Arnold Merbl, constructorul palatelor Lloyd și Weiss.', 'Palatul Merbl, din 1911 și 1912, a fost casa lui Arnold Merbl. Este același constructor care a ridicat palatele Lloyd și Weiss, așa că aici își arăta, practic, propria meserie.', 10),
    ('Palatul Dauerbach', 'Palatul Dauerbach', 'Palatul Dauerbach, 1911–1913, de László Székely: sobru, cu ornamente gri-închis și plăci smălțuite albastru-cobalt.', 'Palatul Dauerbach a fost construit între 1911 și 1913 după planurile lui László Székely. E o fațadă sobră, cu ornamente gri închis și cu plăci smălțuite albastru cobalt, care strălucesc când bate soarele.', 10),
    ('Palatul Hilt-Vogel', 'Palatul Hilt-Vogel', 'Palatul Hilt-Vogel, 1911–1913, tot de László Székely: motive geometrice, adesea grupate câte trei.', 'Palatul Hilt-Vogel, ridicat între 1911 și 1913, poartă tot semnătura lui László Székely. Privește ornamentele: motivele geometrice sunt adesea grupate câte trei, un joc pe care arhitectul îl repetă pe toată fațada.', 10),
    ('Palatul Széchényi', 'Palatul Széchényi', 'Palatul Széchényi, 1911–1914, de László Székely: parterul a fost gândit de la început pentru un local.', 'Palatul Széchényi a fost construit între 1911 și 1914, tot de László Székely. Parterul a fost gândit de la început pentru un local, așa că aici se aduna lumea la o cafea și la o vorbă.', 10),
    ('Palatul Löffler', 'Palatul Löffler', 'Palatul Löffler, 1912–1913: casa lui Jacob Löffler și a celor trei fii ai lui, de aceea are trei intrări. La parter s-a deschis o cafenea.', 'Palatul Löffler a fost ridicat între 1912 și 1913 pentru Jacob Löffler și cei trei fii ai lui. De aceea are trei intrări. La parter s-a deschis o cafenea. Înainte de Primul Război Mondial, era singura clădire pe această parte a pieței.', 10),
    ('Palatul Weiss', 'Palatul Weiss', 'Palatul Weiss, 1912: construit de firma lui Arnold Merbl după planurile lui Adalbert Szladek, cu 27 de apartamente și magazine la parter.', 'Palatul Weiss a fost construit în 1912 de firma lui Arnold Merbl, după planurile lui Adalbert Szladek. Avea douăzeci și șapte de apartamente, iar la parter, magazine cu vitrine mari spre piață.', 10),
    ('Piața Victoriei', 'Piața Victoriei', 'Pe această parte a pieței, înainte de Primul Război Mondial era doar Palatul Löffler. Celelalte clădiri au apărut după război.', 'Pe această parte a pieței, înainte de Primul Război Mondial, stătea doar Palatul Löffler. Celelalte clădiri pe care le vezi azi au apărut după război, așa că aici era încă loc liber.', 20),
    ('Catedrala Mitropolitană|1936', 'Catedrala Mitropolitană', '1936: episcopul Andrei Magieru sfințește piatra de temelie a Catedralei. Proiectul e al arhitectului Ion Trajanescu.', 'Suntem în 1936. Pe locul acesta, episcopul Andrei Magieru sfințește piatra de temelie a Catedralei Mitropolitane. Proiectul e al arhitectului Ion Trajanescu. Privește cum începe să crească.', 30),
    ('Catedrala Mitropolitană|1938', 'Catedrala Mitropolitană', 'Cam așa arăta șantierul: zidurile și turlele urcă în schele. Pe terenul mlăștinos, clădirea stă pe peste 1000 de stâlpi de beton, înfipți 20 m în pământ. Structura e gata în 1940.', 'Doi ani mai târziu, șantierul e în plin avânt. Zidurile și turlele urcă în schele. Terenul de aici e mlăștinos, așa că întreaga clădire se sprijină pe peste o mie de stâlpi de beton, înfipți douăzeci de metri în pământ. Structura avea să fie gata în 1940.', 32),
    ('Catedrala Mitropolitană|1946', 'Catedrala Mitropolitană', '6 octombrie 1946: Catedrala e sfințită de Patriarhul Nicodim Munteanu, în prezența regelui Mihai. Are 11 turle și acoperiș de țiglă smălțuită.', 'Șase octombrie 1946. Catedrala este sfințită de Patriarhul Nicodim Munteanu, în prezența regelui Mihai. Are unsprezece turle, iar turla din mijloc se ridică la aproape nouăzeci de metri. Acoperișul e din țiglă smălțuită. Ascultă clopotele.', 40),
    ('Opera 1920', 'Opera după 1920 (adăugat la notița Catedralei)', ' Între timp, Opera arsese în 1920 și primise fațada de azi, a lui Duiliu Marcu.', ' Între timp, Teatrul ars în 1920 primise fațada pe care o vezi și azi, gândită de arhitectul Duiliu Marcu.', 50),
    ('Balconul Operei', 'Balconul Operei', '20 decembrie 1989. Peste o sută de mii de oameni umplu piața. Din balconul Operei se rostesc primele revendicări, se formează Frontul Democratic Român, iar Timișoara e proclamată primul oraș liber de comunism.', 'Suntem în 20 decembrie 1989. După patru zile de proteste și după zeci de oameni împușcați, piața din fața Operei e plină: peste o sută de mii de timișoreni. Din balconul Operei se rostesc primele revendicări politice și se formează Frontul Democratic Român. Timișoara este proclamată primul oraș din România liber de comunism. Privește steagurile: au o gaură în mijloc, pentru că oamenii au tăiat stema comunistă. Mulțimea strigă: Azi în Timișoara, mâine-n toată țara! În aceeași zi, mii de oameni îngenunchează cu fața spre Catedrală și rostesc Tatăl Nostru. Astăzi, în fiecare an, pe 20 decembrie la ora douăsprezece, sirenele sună în tot orașul, în amintirea acestei zile.', 60),
    ('Treptele Catedralei', 'Treptele Catedralei', 'Aici, pe 17 decembrie, oamenii au cântat „Deșteaptă-te, române” și s-a tras în ei. A doua zi au revenit cu lumânări. Lumânările sunt în amintirea celor care au murit pentru libertate.', 'Pe aceste trepte, pe 17 decembrie 1989, oamenii au urcat cu un drapel și au cântat Deșteaptă-te, române, un cântec interzis pe atunci. Armata a primit ordin să tragă. În seara aceea, la Timișoara au murit zeci de oameni, printre ei și copii. A doua zi, alții au venit din nou aici, cu lumânări în mâini. Lumânările pe care le vezi sunt în amintirea lor. Și astăzi, în fiecare decembrie, timișorenii aprind candele pe aceste trepte.', 61);
