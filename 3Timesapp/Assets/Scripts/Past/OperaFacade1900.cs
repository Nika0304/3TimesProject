using UnityEngine;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Fațada principală a Teatrului Ferenc József din Timișoara (azi Opera / Palatul Culturii), așa cum arăta între
    /// 1882 și 1920: proiectul Fellner &amp; Helmer (1871–1875), neorenascentist, înainte ca Duiliu Marcu să o refacă.
    /// Proporțiile sunt măsurate pe cartea poștală OSZK „Temesvár. Belváros; Városi Ferenc József Színház” (1914):
    /// risalit central lat (~23 m) cu loggia în trei arce și două pavilioane cu pilaștri dubli, aripi cu trei travee și
    /// trei rânduri de ferestre, parter cu bosaje în benzi, uși de lemn cu ochi de geam, frize cu ghirlande, medalioane
    /// și cartușe în atic, frontoane curbe cu steaguri, acoperiș de cupru cu cupolă joasă, coșuri și stâlpi de tramvai.
    ///
    /// Origine: mijlocul fațadei, la nivelul trotuarului, în planul aripilor laterale. x spre dreapta (privind fațada),
    /// y în sus, z spre piață.
    /// </summary>
    public static class OperaFacade1900
    {
        // Lățimi
        const float HalfWidth = 21f;      // jumătate din lățimea totală
        const float RisalitHalf = 11.5f;  // jumătate din risalitul central (cu pavilioanele)
        const float RisalitDepth = 1.0f;  // cât iese risalitul în față
        const float InnerHalf = 6.2f;     // jumătate din partea cu loggia
        const float Pavilion = (RisalitHalf + InnerHalf) / 2; // mijlocul pavilioanelor (8,85)
        const float LoggiaBay = 3.8f;     // distanța dintre coloanele loggiei

        // Înălțimi
        const float Plinth = 0.6f;
        const float GroundTop = 6.6f;     // parterul cu bosaje
        const float BandTop = 7.1f;       // brâul de peste parter
        const float Row1Sill = 8.4f, Row1Top = 10.8f;   // etajul nobil (cu frontoane)
        const float Band1 = 12.0f;
        const float Row2Sill = 13.0f, Row2Top = 15.4f;
        const float Band2 = 16.3f;
        const float Row3Sill = 17.4f, Row3Top = 19.3f;  // ferestrele mici de sub cornișă
        const float CorniceY = 20.2f;     // cornișa aripilor
        const float SideTop = 21.9f;      // parapetul aripilor
        const float RisalitTop = 22.4f;   // cornișa risalitului
        const float RisalitCornice = 23.3f;
        const float FriezeY = 16.6f;      // friza cu ghirlande a risalitului

        const FacadeMaterial Stone = FacadeMaterial.Stone;
        const FacadeMaterial Trim = FacadeMaterial.Trim;
        const FacadeMaterial Rustic = FacadeMaterial.Rustic;
        const FacadeMaterial Glass = FacadeMaterial.Glass;
        const FacadeMaterial Roof = FacadeMaterial.Roof;          // cupru verde (și verdeața de pe balcon)
        const FacadeMaterial Sculpture = FacadeMaterial.Sculpture;
        const FacadeMaterial Shadow = FacadeMaterial.Shadow;      // adâncituri, lemnul ușilor, fonta stâlpilor

        public static FacadeMesh Build()
        {
            var m = new FacadeMesh();
            Walls(m);
            for (int side = -1; side <= 1; side += 2) Wing(m, side);
            Risalit(m);
            Roofs(m);
            TramPole(m, -8f, 9f, 14f, 1);
            TramPole(m, 14f, 12f, 14f, -1);
            return m;
        }

        // ---------------------------------------------------------------- volumul, brâiele, cornișele

        static void Walls(FacadeMesh m)
        {
            const float back = -1.5f;
            float zr = RisalitDepth;
            float wingBay = (HalfWidth - RisalitHalf) / 3f;

            for (int side = -1; side <= 1; side += 2)
            {
                float x0 = side < 0 ? -HalfWidth : RisalitHalf;
                float x1 = side < 0 ? -RisalitHalf : HalfWidth;
                m.Box(x0, x1, 0, Plinth, 0, 0.25f, Rustic);
                m.Box(x0, x1, 0, GroundTop, back, 0, Rustic);
                var holes = new Vector4[3];
                for (int i = 0; i < 3; i++) holes[i] = new Vector4(x0 + wingBay * (i + 0.5f), 1.2f, 1.2f, 5.35f);
                Rustication(m, x0, x1, 0, holes);
                m.Box(x0, x1, GroundTop, BandTop, 0, 0.3f, Trim);
                m.Box(x0, x1, GroundTop + 0.12f, GroundTop + 0.3f, 0.3f, 0.36f, Trim);
                m.Box(x0, x1, BandTop, CorniceY, back, 0, Stone);
                m.Box(x0, x1, Band1, Band1 + 0.4f, 0, 0.16f, Trim);
                m.Box(x0, x1, Band2, Band2 + 0.25f, 0, 0.12f, Trim);
                m.Box(x0, x1, Row3Top + 0.3f, Row3Top + 0.6f, 0, 0.05f, Trim);   // friza de sub cornișă
                Cornice(m, x0, x1, CorniceY, back, 0);
                m.Box(x0, x1, CorniceY + 1.15f, SideTop, back, 0.1f, Stone);
                m.Box(x0, x1, SideTop, SideTop + 0.15f, back, 0.2f, Trim);
            }

            // Risalitul
            float rx = RisalitHalf;
            m.Box(-rx, rx, 0, Plinth, zr, zr + 0.25f, Rustic);
            m.Box(-rx, rx, 0, GroundTop, back, zr, Rustic);
            Rustication(m, -rx, rx, zr, new[]
            {
                new Vector4(-Pavilion, 1.2f, 1.2f, 5.35f),
                new Vector4(-LoggiaBay, 1.6f, 0f, 5.8f),
                new Vector4(0, 1.6f, 0f, 5.8f),
                new Vector4(LoggiaBay, 1.6f, 0f, 5.8f),
                new Vector4(Pavilion, 1.2f, 1.2f, 5.35f),
            });
            m.Box(-rx - 0.2f, rx + 0.2f, GroundTop, BandTop, zr, zr + 0.3f, Trim);
            m.Box(-rx - 0.2f, rx + 0.2f, GroundTop + 0.12f, GroundTop + 0.3f, zr + 0.3f, zr + 0.36f, Trim);
            m.Box(-rx, rx, BandTop, RisalitTop, back, zr, Stone);
            // Brâul de la etajul 2 doar pe pavilioane (la mijloc e loggia)
            foreach (int s in new[] { -1, 1 })
                m.Box(s < 0 ? -rx : InnerHalf, s < 0 ? -InnerHalf : rx, Band1, Band1 + 0.4f, zr, zr + 0.16f, Trim);
            // Friza cu ghirlande peste arce și brâul de deasupra
            m.Box(-rx, rx, FriezeY, FriezeY + 0.8f, zr, zr + 0.08f, Trim);
            for (float x = -rx + 0.75f; x < rx - 0.5f; x += 1.15f) Garland(m, x, FriezeY + 0.62f, zr + 0.08f, 0.8f);
            m.Box(-rx - 0.1f, rx + 0.1f, FriezeY + 0.9f, FriezeY + 1.3f, zr, zr + 0.25f, Trim);
            Cornice(m, -rx - 0.2f, rx + 0.2f, RisalitTop, back, zr);

            // Colțuri cu blocuri alternante la marginile fațadei
            foreach (float x in new[] { -HalfWidth, HalfWidth - 0.75f })
                Quoins(m, x, x + 0.75f, BandTop, CorniceY, 0);
        }

        /// <summary>Cornișa în trepte: denticuli, trei trepte tot mai ieșite și console (modilioane) sub ultima.</summary>
        static void Cornice(FacadeMesh m, float x0, float x1, float y, float back, float z)
        {
            for (float x = x0 + 0.16f; x < x1 - 0.1f; x += 0.32f)
                m.Box(x - 0.09f, x + 0.09f, y - 0.22f, y, z, z + 0.16f, Trim);
            m.Box(x0, x1, y - 0.3f, y - 0.22f, z, z + 0.2f, Trim);
            m.Box(x0, x1, y, y + 0.35f, back, z + 0.25f, Trim);
            m.Box(x0, x1, y + 0.35f, y + 0.75f, back, z + 0.5f, Trim);
            for (float x = x0 + 0.5f; x < x1 - 0.3f; x += 1.05f)
                m.Box(x - 0.1f, x + 0.1f, y + 0.4f, y + 0.75f, z + 0.5f, z + 0.82f, Trim);
            m.Box(x0, x1, y + 0.75f, y + 1.15f, back, z + 0.88f, Trim);
            m.Box(x0, x1, y + 1.05f, y + 1.15f, z + 0.88f, z + 0.95f, Trim);
        }

        /// <summary>
        /// Bosaje în benzi: asize de piatră ieșite din zid, despărțite de rosturi adânci, întrerupte în dreptul golurilor.
        /// Fiecare gol e (x mijloc, jumătate de lățime, jos, sus).
        /// </summary>
        static void Rustication(FacadeMesh m, float x0, float x1, float z, Vector4[] holes)
        {
            for (float y = Plinth; y < GroundTop - 0.3f; y += 0.6f)
            {
                float top = Mathf.Min(y + 0.5f, GroundTop);
                float start = x0;
                foreach (var h in holes)
                {
                    if (top <= h.z || y >= h.w) continue;
                    Course(m, start, h.x - h.y, y, top, z);
                    start = h.x + h.y;
                }
                Course(m, start, x1, y, top, z);
                m.Box(x0, x1, top, Mathf.Min(top + 0.1f, GroundTop), z, z + 0.01f, Shadow, false);
            }
        }

        static void Course(FacadeMesh m, float a, float b, float y0, float y1, float z)
        {
            if (b - a < 0.05f) return;
            m.Box(a, b, y0, y1, z, z + 0.1f, Rustic);
            m.Box(a + 0.04f, b - 0.04f, y0 + 0.04f, y1 - 0.04f, z + 0.1f, z + 0.13f, Rustic);   // fața ușor bombată
        }

        /// <summary>Colțuri cu blocuri alternante (lung / scurt), ușor ieșite.</summary>
        static void Quoins(FacadeMesh m, float x0, float x1, float y0, float y1, float z)
        {
            bool longBlock = true;
            for (float y = y0; y < y1 - 0.1f; y += 0.62f)
            {
                float top = Mathf.Min(y + 0.55f, y1);
                float w = longBlock ? (x1 - x0) : (x1 - x0) * 0.7f;
                float cx = (x0 + x1) / 2;
                m.Box(cx - w / 2, cx + w / 2, y, top, z, z + 0.14f, Trim);
                longBlock = !longBlock;
            }
        }

        // ---------------------------------------------------------------- aripile (câte 3 travee, 3 rânduri)

        static void Wing(FacadeMesh m, int side)
        {
            float x0 = side < 0 ? -HalfWidth : RisalitHalf;
            float bay = (HalfWidth - RisalitHalf) / 3f;

            // Lesene între travee
            for (int i = 1; i < 3; i++)
            {
                float x = x0 + bay * i;
                m.Box(x - 0.28f, x + 0.28f, BandTop, CorniceY - 0.3f, 0, 0.08f, Stone);
            }

            for (int i = 0; i < 3; i++)
            {
                float cx = x0 + bay * (i + 0.5f);
                bool middle = i == 1;

                // Parter: fereastră în arc, cu cheie de boltă
                ArchedOpening(m, cx, 1.4f, 1.8f, 4.0f, 0, 0.32f, 1.15f);

                // Etajul nobil: balconaș, fereastră cu ancadrament, console, cornișă și fronton (alternant)
                float w = 1.6f;
                m.Box(cx - 1.2f, cx + 1.2f, BandTop, BandTop + 0.2f, 0, 0.48f, Trim);
                m.Box(cx - 1.05f, cx - 0.85f, GroundTop - 0.35f, GroundTop, 0, 0.42f, Trim);
                m.Box(cx + 0.85f, cx + 1.05f, GroundTop - 0.35f, GroundTop, 0, 0.42f, Trim);
                Balustrade(m, cx - 1.1f, cx + 1.1f, BandTop + 0.2f, Row1Sill - 0.15f, 0.08f, 0.42f);
                Window(m, cx, w, Row1Sill, Row1Top, 0);
                Frame(m, cx, w, Row1Sill, Row1Top, 0.2f, 0, 0.18f);
                m.Box(cx - 1.1f, cx - 0.9f, Row1Top - 0.6f, Row1Top + 0.3f, 0, 0.3f, Trim);
                m.Box(cx + 0.9f, cx + 1.1f, Row1Top - 0.6f, Row1Top + 0.3f, 0, 0.3f, Trim);
                m.Box(cx - 1.25f, cx + 1.25f, Row1Top + 0.3f, Row1Top + 0.52f, 0, 0.36f, Trim);
                if (middle) m.SegmentPediment(cx - 1.25f, cx + 1.25f, Row1Top + 0.52f, 0.5f, 0, 0.3f, 12, Trim);
                else m.Pediment(cx - 1.25f, cx + 1.25f, Row1Top + 0.52f, 0.6f, 0, 0.3f, Trim);

                // Etajul 2: fereastră cu ancadrament, cornișă dreaptă și pervaz pe console
                float w2 = 1.5f;
                Window(m, cx, w2, Row2Sill, Row2Top, 0);
                Frame(m, cx, w2, Row2Sill, Row2Top, 0.18f, 0, 0.15f);
                m.Box(cx - 1.05f, cx + 1.05f, Row2Top + 0.18f, Row2Top + 0.42f, 0, 0.24f, Trim);
                m.Box(cx - 0.95f, cx + 0.95f, Row2Sill - 0.38f, Row2Sill - 0.18f, 0, 0.24f, Trim);
                m.Box(cx - 0.7f, cx - 0.5f, Band1 + 0.4f, Row2Sill - 0.38f, 0, 0.18f, Trim);
                m.Box(cx + 0.5f, cx + 0.7f, Band1 + 0.4f, Row2Sill - 0.38f, 0, 0.18f, Trim);

                // Etajul 3: fereastră mică sub cornișă, cu panou și ghirlandă dedesubt
                float w3 = 1.3f;
                Window(m, cx, w3, Row3Sill, Row3Top, 0);
                Frame(m, cx, w3, Row3Sill, Row3Top, 0.15f, 0, 0.12f);
                m.Box(cx - 0.85f, cx + 0.85f, Row3Sill - 0.3f, Row3Sill - 0.15f, 0, 0.2f, Trim);
                Garland(m, cx, Band2 + 0.65f, 0.02f, 0.7f);
            }
        }

        // ---------------------------------------------------------------- risalitul central

        static void Risalit(FacadeMesh m)
        {
            float zr = RisalitDepth;

            // Parter: trei uși de lemn în arc, cu ochi de geam
            for (int i = -1; i <= 1; i++) ArchedDoor(m, i * LoggiaBay, 2.4f, 4.3f, zr);

            // Balconul peste intrare, pe console, cu balustradă și flori
            float bx = InnerHalf - 0.3f;
            m.Box(-bx, bx, BandTop, BandTop + 0.35f, zr, zr + 1.1f, Trim);
            for (float x = -bx + 0.25f; x <= bx - 0.2f; x += 1.15f)
            {
                m.Box(x - 0.14f, x + 0.14f, GroundTop - 0.55f, BandTop, zr, zr + 0.95f, Trim);
                m.Box(x - 0.1f, x + 0.1f, GroundTop - 0.75f, GroundTop - 0.55f, zr, zr + 0.5f, Trim);
            }
            float rail = BandTop + 1.35f;
            Balustrade(m, -bx, bx, BandTop + 0.35f, rail, zr + 0.8f, zr + 1.1f);
            foreach (float x in new[] { -4.7f, -2.9f, -0.9f, 0.9f, 2.9f, 4.7f }) Planter(m, x, rail, zr + 0.95f);

            // Loggia: trei arce pe patru coloane
            float floor = BandTop + 0.35f;
            float colTop = 13.6f, spring = 14.7f;
            float colR = 0.36f, colZ = zr + 0.5f;
            float[] columns = { -1.5f * LoggiaBay, -0.5f * LoggiaBay, 0.5f * LoggiaBay, 1.5f * LoggiaBay };
            foreach (float x in columns)
            {
                m.Box(x - 0.5f, x + 0.5f, floor, floor + 0.5f, zr, zr + 1.0f, Trim);           // soclu
                m.Frustum(x, colZ, floor + 0.5f, floor + 0.62f, colR + 0.14f, colR + 0.1f, 16, Trim);
                m.Frustum(x, colZ, floor + 0.62f, floor + 0.8f, colR + 0.06f, colR, 16, Trim);   // bază
                m.Frustum(x, colZ, floor + 0.8f, colTop - 0.2f, colR, colR * 0.88f, 16, Trim);  // fus cu entază
                m.Frustum(x, colZ, colTop - 0.2f, colTop - 0.12f, colR * 0.95f, colR * 0.95f, 16, Trim);
                m.Frustum(x, colZ, colTop - 0.12f, colTop + 0.35f, colR * 0.9f, colR + 0.25f, 16, Sculpture); // capitel
                m.Box(x - 0.62f, x + 0.62f, colTop + 0.35f, colTop + 0.55f, zr, zr + 1.08f, Trim);  // abac
                m.Box(x - 0.55f, x + 0.55f, colTop + 0.55f, spring, zr, zr + 1.0f, Trim);         // impostă
                m.Disc(x, 15.75f, 0.36f, zr, zr + 0.12f, 14, Sculpture);                        // rozetă
                m.Disc(x, 15.75f, 0.16f, zr + 0.12f, zr + 0.2f, 10, Sculpture);
            }
            for (int i = -1; i <= 1; i++)
            {
                float cx = i * LoggiaBay;
                float open = LoggiaBay - 1.2f, r = open / 2;
                // Golul loggiei (umbră), arhivolta în două trepte și cheia de boltă cu mascaron
                m.ArchPanel(cx, floor, open, spring, zr, zr + 0.015f, 18, Shadow);
                m.ArchRing(cx, spring, r, r + 0.22f, zr, zr + 0.4f, 18, Trim);
                m.ArchRing(cx, spring, r + 0.22f, r + 0.38f, zr, zr + 0.28f, 18, Trim);
                m.Box(cx - 0.26f, cx + 0.26f, spring + r - 0.1f, FriezeY + 0.1f, zr, zr + 0.5f, Trim);
                m.Disc(cx, spring + r + 0.25f, 0.2f, zr + 0.5f, zr + 0.62f, 10, Sculpture);
                // Ușa-fereastră din fundul loggiei, cu fronton, și o fereastră mică deasupra
                float w = 1.6f, sill = floor + 0.4f, top = 11.4f;
                Window(m, cx, w, sill, top, zr + 0.015f);
                Frame(m, cx, w, sill, top, 0.22f, zr + 0.015f, zr + 0.2f);
                m.Box(cx - 1.15f, cx + 1.15f, top + 0.2f, top + 0.42f, zr + 0.015f, zr + 0.3f, Trim);
                m.Pediment(cx - 1.15f, cx + 1.15f, top + 0.42f, 0.6f, zr + 0.015f, zr + 0.25f, Trim);
                Window(m, cx, 1.1f, 12.9f, 14.2f, zr + 0.015f);
                Frame(m, cx, 1.1f, 12.9f, 14.2f, 0.14f, zr + 0.015f, zr + 0.12f);
            }

            // Aticul dintre pavilioane: trei medalioane cu cartușe între ele
            foreach (float x in new[] { -3.9f, 0f, 3.9f }) Medallion(m, x, 20.4f, 1.05f, zr);
            foreach (float x in new[] { -5.6f, -1.95f, 1.95f, 5.6f }) Cartouche(m, x, 20.4f, zr);

            // Pavilioanele risalitului
            foreach (int s in new[] { -1, 1 })
            {
                float cx = s * Pavilion;

                // Parter: fereastră în arc
                ArchedOpening(m, cx, 1.4f, 1.8f, 4.0f, zr, 0.32f, 1.15f);

                // Pilaștri dubli, de ordin colosal, cu bază și capitel
                foreach (float off in new[] { -2.3f, -1.68f, 1.68f, 2.3f })
                {
                    float x = cx + off;
                    m.Box(x - 0.3f, x + 0.3f, BandTop, BandTop + 0.5f, zr, zr + 0.3f, Trim);
                    m.Box(x - 0.24f, x + 0.24f, BandTop + 0.5f, 21.55f, zr, zr + 0.2f, Trim);
                    m.Box(x - 0.06f, x + 0.06f, BandTop + 0.9f, 21.2f, zr + 0.2f, zr + 0.21f, Shadow, false); // caneluri
                    m.Box(x - 0.32f, x + 0.32f, 21.55f, 21.95f, zr, zr + 0.3f, Sculpture);
                    m.Box(x - 0.38f, x + 0.38f, 21.95f, 22.1f, zr, zr + 0.34f, Trim);
                }

                // Nișă cu statuie la etajul nobil
                float floorN = BandTop + 0.35f;
                m.Box(cx - 0.75f, cx + 0.75f, floorN - 0.1f, floorN + 0.35f, zr, zr + 0.55f, Trim);
                m.ArchPanel(cx, floorN + 0.35f, 1.3f, 11.0f, zr, zr + 0.015f, 14, Shadow);
                m.ArchRing(cx, 11.0f, 0.65f, 0.9f, zr, zr + 0.22f, 12, Trim);
                m.Box(cx - 0.9f, cx - 0.65f, floorN + 0.35f, 11.0f, zr, zr + 0.22f, Trim);
                m.Box(cx + 0.65f, cx + 0.9f, floorN + 0.35f, 11.0f, zr, zr + 0.22f, Trim);
                m.Box(cx - 0.18f, cx + 0.18f, 11.55f, 11.95f, zr, zr + 0.3f, Trim);
                m.Statue(cx, floorN + 0.35f, zr + 0.3f, 2.9f, Sculpture);

                // Etajul 2: fereastră cu ancadrament și cornișă
                Window(m, cx, 1.4f, Row2Sill, Row2Top, zr);
                Frame(m, cx, 1.4f, Row2Sill, Row2Top, 0.18f, zr, zr + 0.15f);
                m.Box(cx - 1.0f, cx + 1.0f, Row2Top + 0.18f, Row2Top + 0.42f, zr, zr + 0.24f, Trim);
                m.Box(cx - 0.9f, cx + 0.9f, Row2Sill - 0.38f, Row2Sill - 0.18f, zr, zr + 0.24f, Trim);

                // Medalion în chenar sub cornișă
                m.Box(cx - 1.0f, cx + 1.0f, 19.3f, 21.4f, zr, zr + 0.1f, Trim);
                m.Box(cx - 0.82f, cx + 0.82f, 19.48f, 21.22f, zr + 0.1f, zr + 0.12f, Stone);
                Medallion(m, cx, 20.35f, 0.7f, zr + 0.12f);

                // Deasupra cornișei: soclu, fronton curb cu relief și catarg de steag
                float y = RisalitCornice;
                m.Box(cx - 1.6f, cx + 1.6f, y, y + 0.45f, zr - 0.6f, zr + 0.35f, Stone);
                m.SegmentPediment(cx - 1.75f, cx + 1.75f, y + 0.45f, 0.9f, zr - 0.6f, zr + 0.4f, 16, Trim);
                m.SegmentPediment(cx - 1.3f, cx + 1.3f, y + 0.45f, 0.6f, zr + 0.4f, zr + 0.46f, 14, Sculpture);
                float top = y + 0.45f + 0.9f;
                m.Frustum(cx, zr - 0.1f, top - 0.05f, top + 0.3f, 0.2f, 0.1f, 10, Trim);
                m.Cylinder(cx, zr - 0.1f, top + 0.3f, top + 5.5f, 0.06f, 8, Trim);
                m.Dome(new Vector3(cx, top + 5.5f, zr - 0.1f), 0.14f, 0.16f, 0.14f, 8, 3, Sculpture);
            }
            // Balustrada aticului dintre pavilioane
            float px = Pavilion - 1.6f;
            Balustrade(m, -px, px, RisalitCornice, RisalitCornice + 0.85f, zr - 0.3f, zr + 0.05f);
            foreach (float x in new[] { -px, -2.0f, 2.0f, px })
                m.Box(x - 0.25f, x + 0.25f, RisalitCornice, RisalitCornice + 0.95f, zr - 0.35f, zr + 0.1f, Stone);
        }

        /// <summary>Ghirlandă în relief: o bandă și trei bucheți atârnați, cu panglici la capete.</summary>
        static void Garland(FacadeMesh m, float cx, float cy, float z, float scale)
        {
            float s = scale;
            m.Box(cx - 0.5f * s, cx + 0.5f * s, cy - 0.05f * s, cy + 0.05f * s, z, z + 0.08f, Sculpture);
            m.Disc(cx - 0.32f * s, cy - 0.22f * s, 0.18f * s, z, z + 0.12f, 10, Sculpture);
            m.Disc(cx + 0.32f * s, cy - 0.22f * s, 0.18f * s, z, z + 0.12f, 10, Sculpture);
            m.Disc(cx, cy - 0.38f * s, 0.23f * s, z, z + 0.15f, 10, Sculpture);
            m.Box(cx - 0.55f * s, cx - 0.47f * s, cy - 0.45f * s, cy, z, z + 0.06f, Sculpture);
            m.Box(cx + 0.47f * s, cx + 0.55f * s, cy - 0.45f * s, cy, z, z + 0.06f, Sculpture);
        }

        /// <summary>Medalion: ramă de lauri, câmp și un bust în relief.</summary>
        static void Medallion(FacadeMesh m, float cx, float cy, float r, float z)
        {
            m.Disc(cx, cy, r, z, z + 0.14f, 28, Trim);
            m.Disc(cx, cy, r * 0.8f, z + 0.14f, z + 0.16f, 24, Stone);
            m.Disc(cx, cy + r * 0.08f, r * 0.42f, z + 0.16f, z + 0.3f, 16, Sculpture);
            m.Box(cx - r * 0.32f, cx + r * 0.32f, cy - r * 0.55f, cy - r * 0.25f, z + 0.16f, z + 0.26f, Sculpture);
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2 / 12;
                m.Disc(cx + Mathf.Cos(a) * r * 0.9f, cy + Mathf.Sin(a) * r * 0.9f, r * 0.11f, z + 0.14f, z + 0.2f, 6, Sculpture);
            }
        }

        /// <summary>Cartuș: tăblie verticală cu volute sus și jos și un scut oval la mijloc.</summary>
        static void Cartouche(FacadeMesh m, float cx, float cy, float z)
        {
            m.Box(cx - 0.42f, cx + 0.42f, cy - 0.85f, cy + 0.85f, z, z + 0.1f, Trim);
            m.Disc(cx, cy, 0.34f, z + 0.1f, z + 0.2f, 14, Sculpture);
            m.Disc(cx - 0.28f, cy + 0.9f, 0.2f, z, z + 0.16f, 10, Trim);
            m.Disc(cx + 0.28f, cy + 0.9f, 0.2f, z, z + 0.16f, 10, Trim);
            m.Disc(cx - 0.28f, cy - 0.9f, 0.2f, z, z + 0.16f, 10, Trim);
            m.Disc(cx + 0.28f, cy - 0.9f, 0.2f, z, z + 0.16f, 10, Trim);
        }

        /// <summary>Jardinieră pe balustradă, cu flori și verdeață care atârnă în față.</summary>
        static void Planter(FacadeMesh m, float x, float y, float z)
        {
            m.Box(x - 0.28f, x + 0.28f, y, y + 0.3f, z - 0.18f, z + 0.18f, Trim);
            m.Dome(new Vector3(x, y + 0.28f, z), 0.42f, 0.5f, 0.3f, 10, 3, Roof);
            m.Dome(new Vector3(x - 0.18f, y + 0.2f, z + 0.12f), 0.22f, 0.3f, 0.2f, 8, 2, Roof);
            m.Dome(new Vector3(x, y - 0.02f, z + 0.2f), 0.4f, -0.42f, 0.1f, 8, 2, Roof);
        }

        // ---------------------------------------------------------------- acoperișul

        static void Roofs(FacadeMesh m)
        {
            float zr = RisalitDepth;
            // Aripile: acoperiș în patru ape, cu coșuri de zid
            m.HipRoof(-HalfWidth + 0.3f, -RisalitHalf, -10f, -0.3f, SideTop, SideTop + 2.2f, 2.0f, Roof);
            m.HipRoof(RisalitHalf, HalfWidth - 0.3f, -10f, -0.3f, SideTop, SideTop + 2.2f, 2.0f, Roof);
            foreach (float x in new[] { -18.6f, -14.2f, 14.2f, 18.6f })
            {
                float z = -5.5f, top = SideTop + 3.6f;
                m.Box(x - 0.42f, x + 0.42f, SideTop + 0.4f, top, z - 0.32f, z + 0.32f, Stone);
                m.Box(x - 0.52f, x + 0.52f, top, top + 0.18f, z - 0.42f, z + 0.42f, Trim);
                m.Box(x - 0.3f, x + 0.3f, top + 0.18f, top + 0.45f, z - 0.2f, z + 0.2f, Shadow);
            }
            // Risalitul: acoperiș înalt de cupru, cu cupolă joasă și felinar
            float y0 = RisalitCornice;
            m.HipRoof(-RisalitHalf + 0.2f, RisalitHalf - 0.2f, -9f, zr - 1.3f, y0, y0 + 3.2f, 3.0f, Roof);
            var top0 = new Vector3(0, y0 + 3.2f, -3.6f);
            m.Dome(top0, 3.4f, 1.6f, 2.6f, 24, 6, Roof);
            m.Frustum(0, -3.6f, top0.y + 1.5f, top0.y + 2.4f, 0.35f, 0.3f, 10, Roof);
            m.Dome(new Vector3(0, top0.y + 2.4f, -3.6f), 0.42f, 0.35f, 0.42f, 10, 3, Roof);
            m.Frustum(0, -3.6f, top0.y + 2.7f, top0.y + 3.6f, 0.05f, 0.02f, 6, Trim);
        }

        // ---------------------------------------------------------------- stâlpii de tramvai din fața teatrului

        /// <summary>Stâlp de fontă al tramvaiului electric (1899), cu soclu, inele, braț și felinar.</summary>
        static void TramPole(FacadeMesh m, float x, float z, float h, int armDir)
        {
            m.Frustum(x, z, 0, 0.9f, 0.34f, 0.24f, 12, Shadow);
            m.Frustum(x, z, 0.9f, 1.1f, 0.26f, 0.18f, 12, Shadow);
            m.Frustum(x, z, 1.1f, h, 0.14f, 0.09f, 10, Shadow);
            foreach (float y in new[] { 2.6f, 5.5f, h * 0.75f })
                m.Frustum(x, z, y, y + 0.18f, 0.18f, 0.16f, 10, Shadow);
            m.Dome(new Vector3(x, h, z), 0.14f, 0.3f, 0.14f, 8, 3, Shadow);
            // Brațul pentru firul de contact
            float ay = h - 1.2f, ax = x + armDir * 4.5f;
            m.Box(Mathf.Min(x, ax), Mathf.Max(x, ax), ay, ay + 0.08f, z - 0.04f, z + 0.04f, Shadow);
            m.Box(Mathf.Min(x, x + armDir * 2.2f), Mathf.Max(x, x + armDir * 2.2f), ay + 0.5f, ay + 0.55f, z - 0.03f, z + 0.03f, Shadow);
            // Felinarul
            float lx = x + armDir * 0.9f, ly = h - 3.2f;
            m.Box(Mathf.Min(x, lx), Mathf.Max(x, lx), ly + 0.75f, ly + 0.82f, z - 0.03f, z + 0.03f, Shadow);
            m.Box(lx - 0.18f, lx + 0.18f, ly, ly + 0.45f, z - 0.18f, z + 0.18f, Glass);
            m.Frustum(lx, z, ly + 0.45f, ly + 0.7f, 0.3f, 0.05f, 8, Shadow);
            m.Frustum(lx, z, ly - 0.12f, ly, 0.08f, 0.2f, 8, Shadow);
        }

        // ---------------------------------------------------------------- piese repetate

        /// <summary>Un gol în arc (fereastră) cu ancadrament, arhivoltă, cheie de boltă, pervaz și umbra glafului.</summary>
        static void ArchedOpening(FacadeMesh m, float cx, float sill, float width, float spring, float z, float depth, float outer)
        {
            float r = width / 2;
            m.ArchPanel(cx, sill, width, spring, z, z + 0.03f, 14, Glass);
            m.Box(cx - r, cx - r + 0.14f, sill, spring, z + 0.03f, z + 0.035f, Shadow, false);
            ArchMullions(m, cx, width, sill, spring, z + 0.03f);
            m.Box(cx - outer, cx - r, sill - 0.1f, spring, z, z + depth * 0.7f, Trim);
            m.Box(cx + r, cx + outer, sill - 0.1f, spring, z, z + depth * 0.7f, Trim);
            m.ArchRing(cx, spring, r, outer, z, z + depth * 0.7f, 14, Trim);
            m.Box(cx - 0.2f, cx + 0.2f, spring + r - 0.05f, spring + outer + 0.15f, z, z + depth, Trim);
            if (sill > Plinth + 0.1f)
            {
                m.Box(cx - outer - 0.05f, cx + outer + 0.05f, sill - 0.25f, sill - 0.05f, z, z + depth, Trim);
                m.Box(cx - outer + 0.1f, cx - outer + 0.35f, sill - 0.5f, sill - 0.25f, z, z + depth * 0.8f, Trim);
                m.Box(cx + outer - 0.35f, cx + outer - 0.1f, sill - 0.5f, sill - 0.25f, z, z + depth * 0.8f, Trim);
            }
        }

        /// <summary>Ușă de lemn cu două canate și panouri în relief, cu ochi de geam în semicerc deasupra.</summary>
        static void ArchedDoor(FacadeMesh m, float cx, float width, float spring, float z)
        {
            float r = width / 2, outer = r + 0.4f, depth = 0.5f;
            m.ArchPanel(cx, spring - 0.1f, width, spring, z, z + 0.03f, 18, Glass);
            m.ArchRing(cx, spring, r * 0.42f, r * 0.42f + 0.06f, z + 0.03f, z + 0.08f, 10, Trim);
            m.Box(cx - 0.04f, cx + 0.04f, spring, spring + r * 0.42f, z + 0.03f, z + 0.08f, Trim);
            m.Box(cx - r, cx + r, spring - 0.12f, spring + 0.05f, z + 0.03f, z + 0.1f, Trim);    // traversa
            m.Box(cx - r, cx + r, Plinth, spring - 0.12f, z, z + 0.05f, Shadow);
            m.Box(cx - 0.04f, cx + 0.04f, Plinth, spring - 0.12f, z + 0.05f, z + 0.1f, Shadow);
            float h = spring - 0.12f - Plinth;
            foreach (int leaf in new[] { -1, 1 })
            {
                float lx = cx + leaf * r / 2, pw = r - 0.36f;
                float[] rows = { 0.08f, 0.3f, 0.36f, 0.68f, 0.74f, 0.94f };
                for (int k = 0; k < rows.Length; k += 2)
                    m.Box(lx - pw / 2, lx + pw / 2, Plinth + h * rows[k], Plinth + h * rows[k + 1], z + 0.05f, z + 0.1f, Shadow);
                m.Disc(cx + leaf * 0.16f, Plinth + h * 0.5f, 0.05f, z + 0.1f, z + 0.16f, 6, Sculpture);   // clanța
            }
            m.Box(cx - outer, cx - r, Plinth, spring, z, z + depth * 0.7f, Trim);
            m.Box(cx + r, cx + outer, Plinth, spring, z, z + depth * 0.7f, Trim);
            m.Box(cx + r - 0.18f, cx + r, Plinth, spring, z, z + 0.02f, Shadow, false);           // umbra glafului
            m.ArchRing(cx, spring, r, outer, z, z + depth * 0.7f, 18, Trim);
            m.Box(cx - 0.24f, cx + 0.24f, spring + r - 0.05f, spring + outer + 0.2f, z, z + depth, Trim);
            m.Box(cx - outer - 0.1f, cx + outer + 0.1f, 0, Plinth, z, z + depth, Rustic);        // treapta
        }

        /// <summary>Fereastră dreptunghiulară: geam, umbra glafului (sus și într-o parte) și tâmplăria în cruce.</summary>
        static void Window(FacadeMesh m, float cx, float w, float sill, float top, float z)
        {
            m.Box(cx - w / 2, cx + w / 2, sill, top, z, z + 0.03f, Glass);
            m.Box(cx - w / 2, cx + w / 2, top - 0.16f, top, z + 0.03f, z + 0.035f, Shadow, false);
            m.Box(cx - w / 2, cx - w / 2 + 0.12f, sill, top - 0.16f, z + 0.03f, z + 0.035f, Shadow, false);
            Mullions(m, cx, w, sill, top, z + 0.035f);
        }

        /// <summary>Tâmplăria unei ferestre: montant, traversă la două treimi și o șprosă în ochiul de sus.</summary>
        static void Mullions(FacadeMesh m, float cx, float w, float sill, float top, float z)
        {
            m.Box(cx - 0.05f, cx + 0.05f, sill, top, z, z + 0.06f, Trim);
            float t = sill + (top - sill) * 0.68f;
            m.Box(cx - w / 2, cx + w / 2, t - 0.05f, t + 0.05f, z, z + 0.06f, Trim);
            m.Box(cx - w / 2, cx + w / 2, sill + (t - sill) * 0.5f - 0.025f, sill + (t - sill) * 0.5f + 0.025f, z, z + 0.04f, Trim);
        }

        /// <summary>Tâmplăria unui gol în arc: montant și o traversă la naștere.</summary>
        static void ArchMullions(FacadeMesh m, float cx, float w, float sill, float spring, float z)
        {
            m.Box(cx - 0.05f, cx + 0.05f, sill, spring + w / 2 - 0.05f, z, z + 0.06f, Trim);
            m.Box(cx - w / 2, cx + w / 2, spring - 0.05f, spring + 0.05f, z, z + 0.06f, Trim);
        }

        /// <summary>Ancadrament dreptunghiular în jurul unei ferestre (stâlpi și buiandrug), cu „urechi” sus.</summary>
        static void Frame(FacadeMesh m, float cx, float w, float sill, float top, float thick, float z0, float z1)
        {
            m.Box(cx - w / 2 - thick, cx - w / 2, sill - thick, top + thick, z0, z1, Trim);
            m.Box(cx + w / 2, cx + w / 2 + thick, sill - thick, top + thick, z0, z1, Trim);
            m.Box(cx - w / 2, cx + w / 2, top, top + thick, z0, z1, Trim);
            m.Box(cx - w / 2, cx + w / 2, sill - thick, sill, z0, z1, Trim);
            m.Box(cx - w / 2 - thick - 0.1f, cx - w / 2 - thick, top - 0.2f, top + thick, z0, z1 * 0.8f, Trim);
            m.Box(cx + w / 2 + thick, cx + w / 2 + thick + 0.1f, top - 0.2f, top + thick, z0, z1 * 0.8f, Trim);
        }

        /// <summary>Balustradă: soclu, baluștri strunjiți (două trunchiuri de con) și mână curentă.</summary>
        static void Balustrade(FacadeMesh m, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            float zc = (z0 + z1) / 2, r = (z1 - z0) * 0.32f;
            m.Box(x0, x1, y0, y0 + 0.12f, z0, z1, Trim);
            m.Box(x0 - 0.03f, x1 + 0.03f, y1 - 0.14f, y1, z0 - 0.03f, z1 + 0.03f, Trim);
            int n = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 0.3f));
            float mid = y0 + 0.12f + (y1 - y0 - 0.26f) * 0.4f;
            for (int i = 0; i < n; i++)
            {
                float x = x0 + (i + 0.5f) * (x1 - x0) / n;
                m.Frustum(x, zc, y0 + 0.12f, mid, r * 0.55f, r, 6, Trim);
                m.Frustum(x, zc, mid, y1 - 0.14f, r, r * 0.5f, 6, Trim);
            }
        }
    }
}
