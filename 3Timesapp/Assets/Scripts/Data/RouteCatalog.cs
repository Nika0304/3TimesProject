using UnityEngine;

namespace ThreeTimes.Data
{
    /// <summary>O oprire a unui traseu ghidat: unde stai (pe trotuar), anul de pe ștampilă, notița și povestea ghidului.</summary>
    public class RouteStop
    {
        public string Name;
        public int Year;
        public double Lat, Lon;
        public string Note;
        /// <summary>Povestea ghidului (textul) și fișierul ei din Resources/Guide.</summary>
        public string Guide, Clip;
    }

    public class RouteSpec
    {
        public string Id, Title, Subtitle, Years;
        public Color Color;
        public int Meters, Minutes;
        public RouteStop[] Stops;
        /// <summary>Drumul pe jos, pe străzi și trotuare (lat, lon, lat, lon, …), din OpenStreetMap.</summary>
        public double[] Path;
    }

    /// <summary>
    /// Traseele ghidate din Timișoara (Meniu → Trasee). Drumurile sunt calculate pe străzile și trotuarele din
    /// OpenStreetMap (© OpenStreetMap contributors, ODbL), cel mai scurt drum pe jos între opriri. Faptele vin din
    /// Wikipedia, Heritage of Timișoara, cronologia UPT și presă (Digi24, Euronews, Europa Liberă, Mediafax).
    /// </summary>
    public static class RouteCatalog
    {
        public static readonly RouteSpec[] Routes =
        {
            new RouteSpec
            {
                Id = "cetate", Title = "Prin Cetate",
                Subtitle = "De la Teatru la Bastion: o plimbare prin orașul vechi, cu povești din trei secole.",
                Years = "1447 · 1734 · 1740 · 1875 · 1912", Color = new Color(0.788f, 0.400f, 0.247f), Meters = 1291, Minutes = 50,
                Stops = new[]
                {
                    new RouteStop { Name = "Palatul Lloyd", Year = 1912, Lat = 45.7535214, Lon = 21.2253574,
                        Note = "Ridicat între 1910 și 1912 de Lipót Baumhorn pentru Societatea Lloyd, bursa grânelor din Banat. Din 1951 e Rectoratul Politehnicii.",
                        Guide = ThreeTimes.Past.RouteTexts.TraseuCetateLloyd, Clip = "TraseuCetateLloyd" },
                    new RouteStop { Name = "Teatrul și Opera", Year = 1875, Lat = 45.7537209, Lon = 21.2260340,
                        Note = "Teatrul orașului, ridicat între 1871 și 1875 de Fellner și Helmer. După incendiul din 1920, Duiliu Marcu i-a dat fațada de azi.",
                        Guide = ThreeTimes.Past.RouteTexts.TraseuCetateOpera, Clip = "TraseuCetateOpera" },
                    new RouteStop { Name = "Castelul Huniade", Year = 1447, Lat = 45.7533633, Lon = 21.2275077,
                        Note = "Cea mai veche clădire a orașului: castel regal din secolul al XIV-lea, refăcut de Iancu de Hunedoara între 1443 și 1447. Acum e în restaurare.",
                        Guide = ThreeTimes.Past.RouteTexts.TraseuCetateHuniade, Clip = "TraseuCetateHuniade" },
                    new RouteStop { Name = "Primăria Veche", Year = 1734, Lat = 45.7559504, Lon = 21.2274916,
                        Note = "Construită între 1731 și 1734 pentru comunitatea germană a orașului, după planurile lui Pietro del Bonzo. Aici s-a ținut consiliul orașului până în 1949.",
                        Guide = ThreeTimes.Past.RouteTexts.TraseuCetatePrimaria, Clip = "TraseuCetatePrimaria" },
                    new RouteStop { Name = "Piața Unirii", Year = 1740, Lat = 45.7576692, Lon = 21.2290004,
                        Note = "Domul romano-catolic (1736–1774) și Coloana Ciumei (1740), adusă de la Viena pe apă, în amintirea ciumei care a ucis o șesime din oraș.",
                        Guide = ThreeTimes.Past.RouteTexts.TraseuCetateUnirii, Clip = "TraseuCetateUnirii" },
                    new RouteStop { Name = "Bastionul Theresia", Year = 1732, Lat = 45.7567266, Lon = 21.2327883,
                        Note = "Singurul bastion rămas din cetatea în stea ridicată de austrieci după 1732. Restul zidurilor au fost dărâmate când orașul a crescut.",
                        Guide = ThreeTimes.Past.RouteTexts.TraseuCetateBastion, Clip = "TraseuCetateBastion" },
                },
                Path = new[]
                {
                    45.7535214, 21.2253574, 45.7535825, 21.2253812, 45.7534689, 21.2258768, 45.7537209, 21.2260340,
                    45.7536702, 21.2262450, 45.7535240, 21.2274759, 45.7534869, 21.2276378, 45.7533586, 21.2275250,
                    45.7534869, 21.2276378, 45.7535240, 21.2274759, 45.7537667, 21.2275214, 45.7537508, 21.2275997,
                    45.7559406, 21.2278542, 45.7559504, 21.2274916, 45.7559442, 21.2279366, 45.7559864, 21.2279317,
                    45.7559415, 21.2286673, 45.7559626, 21.2287373, 45.7574684, 21.2289438, 45.7576692, 21.2290004,
                    45.7575103, 21.2289556, 45.7574423, 21.2299069, 45.7566902, 21.2297916, 45.7566841, 21.2298583,
                    45.7566334, 21.2298506, 45.7564760, 21.2321841, 45.7566116, 21.2322002, 45.7566033, 21.2323493,
                    45.7566872, 21.2323566, 45.7566768, 21.2325352, 45.7567266, 21.2327883,
                },
            },
            new RouteSpec
            {
                Id = "1989", Title = "Decembrie 1989",
                Subtitle = "Pe drumul Revoluției: de la biserica din Piața Maria până la balconul Operei.",
                Years = "15–20 decembrie 1989", Color = new Color(0.698f, 0.227f, 0.180f), Meters = 1423, Minutes = 40,
                Stops = new[]
                {
                    new RouteStop { Name = "Biserica Reformată", Year = 1989, Lat = 45.7483536, Lon = 21.2186934,
                        Note = "Pe 15 decembrie, enoriașii s-au adunat aici ca să-l apere pe pastorul László Tőkés de evacuare. A doua zi, protestul a devenit unul împotriva regimului.",
                        Guide = ThreeTimes.Past.RouteTexts.Traseu1989Biserica, Clip = "Traseu1989Biserica" },
                    new RouteStop { Name = "Treptele Catedralei", Year = 1989, Lat = 45.7513221, Lon = 21.2243635,
                        Note = "Pe 17 decembrie, aici s-a tras în oamenii care cântau „Deșteaptă-te, române”. Lumânările de pe trepte sunt pentru ei.",
                        Guide = ThreeTimes.Past.RouteTexts.Traseu1989Catedrala, Clip = "Traseu1989Catedrala" },
                    new RouteStop { Name = "Piața Libertății", Year = 1989, Lat = 45.7555925, Lon = 21.2266753,
                        Note = "Tot pe 17 decembrie, manifestanții care încercaseră să oprească tancurile au fost împinși până aici, unde militarii au deschis focul.",
                        Guide = ThreeTimes.Past.RouteTexts.Traseu1989Libertatii, Clip = "Traseu1989Libertatii" },
                    new RouteStop { Name = "Balconul Operei", Year = 1989, Lat = 45.7536139, Lon = 21.2259574,
                        Note = "20 decembrie 1989: peste o sută de mii de oameni în piață. Din balconul Operei, Timișoara e proclamată primul oraș liber de comunism.",
                        Guide = ThreeTimes.Past.RouteTexts.Traseu1989Opera, Clip = "Traseu1989Opera" },
                },
                Path = new[]
                {
                    45.7483536, 21.2186934, 45.7485236, 21.2190876, 45.7485788, 21.2191258, 45.7491883, 21.2202330,
                    45.7495554, 21.2207861, 45.7498557, 21.2213663, 45.7499001, 21.2215306, 45.7502091, 21.2221497,
                    45.7504036, 21.2224988, 45.7505289, 21.2226547, 45.7511281, 21.2238280, 45.7512334, 21.2241028,
                    45.7513698, 21.2241757, 45.7513221, 21.2243635, 45.7513698, 21.2241757, 45.7514329, 21.2242079,
                    45.7514720, 21.2240610, 45.7516798, 21.2244374, 45.7535214, 21.2253574, 45.7541438, 21.2255996,
                    45.7541512, 21.2256716, 45.7553436, 21.2258165, 45.7553033, 21.2265389, 45.7555981, 21.2265758,
                    45.7555925, 21.2266753, 45.7555981, 21.2265758, 45.7552189, 21.2265322, 45.7552017, 21.2268334,
                    45.7550477, 21.2268154, 45.7540481, 21.2262110, 45.7540384, 21.2262610, 45.7536139, 21.2259574,
                },
            },
            new RouteSpec
            {
                Id = "politehnica", Title = "Politehnica",
                Subtitle = "De la Rectorat, peste Bega, până la primul calculator construit într-o universitate din România.",
                Years = "1920 · 1961 · 1976", Color = new Color(0.184f, 0.498f, 0.549f), Meters = 1421, Minutes = 40,
                Stops = new[]
                {
                    new RouteStop { Name = "Rectoratul UPT", Year = 1920, Lat = 45.7533424, Lon = 21.2254619,
                        Note = "Politehnica a fost înființată în 1920. Din 1951, Rectoratul ei stă în Palatul Lloyd. Motto-ul: „Nu zidurile fac o școală, ci spiritul ce domnește într-însa”.",
                        Guide = ThreeTimes.Past.RouteTexts.TraseuUptRectorat, Clip = "TraseuUptRectorat" },
                    new RouteStop { Name = "Bustul lui Traian Vuia", Year = 1970, Lat = 45.7472798, Lon = 21.2258909,
                        Note = "Între 1970 și 1991, Institutul Politehnic a purtat numele lui Traian Vuia, bănățeanul care a zburat în 1906, la Paris.",
                        Guide = ThreeTimes.Past.GuideTexts.UptVuia, Clip = "UptVuia" },
                    new RouteStop { Name = "Clădirea Electro", Year = 1976, Lat = 45.7475943, Lon = 21.2267173,
                        Note = "Dată în folosință în 1976 pentru Facultatea de Electrotehnică (arhitect Petru Svoboda). Aici studiază azi Automatică și Calculatoare.",
                        Guide = ThreeTimes.Past.GuideTexts.UptElectro1976, Clip = "UptElectro1976" },
                    new RouteStop { Name = "Muzeul UPT", Year = 1961, Lat = 45.7490889, Lon = 21.2297518,
                        Note = "Aici e păstrat MECIPT-1, pus în funcțiune pe 25 martie 1961: primul calculator construit într-o universitate din România.",
                        Guide = ThreeTimes.Past.RouteTexts.TraseuUptMuzeu, Clip = "TraseuUptMuzeu" },
                },
                Path = new[]
                {
                    45.7533424, 21.2254619, 45.7529771, 21.2252886, 45.7529525, 21.2253400, 45.7528823, 21.2253051,
                    45.7528461, 21.2253662, 45.7527970, 21.2253674, 45.7527556, 21.2255238, 45.7515600, 21.2249336,
                    45.7512305, 21.2250259, 45.7512113, 21.2251201, 45.7510914, 21.2250616, 45.7510023, 21.2252664,
                    45.7494838, 21.2257859, 45.7492541, 21.2258914, 45.7491948, 21.2259699, 45.7489223, 21.2257744,
                    45.7484403, 21.2256631, 45.7482837, 21.2256944, 45.7480805, 21.2256905, 45.7476898, 21.2256264,
                    45.7476842, 21.2256791, 45.7474275, 21.2258872, 45.7472798, 21.2258909, 45.7474275, 21.2258872,
                    45.7476842, 21.2256791, 45.7475943, 21.2267173, 45.7476898, 21.2256264, 45.7480805, 21.2256905,
                    45.7482837, 21.2256944, 45.7484403, 21.2256631, 45.7489223, 21.2257744, 45.7491180, 21.2259117,
                    45.7490766, 21.2273775, 45.7490849, 21.2278582, 45.7491207, 21.2281058, 45.7490802, 21.2284939,
                    45.7491038, 21.2289569, 45.7489658, 21.2290086, 45.7490889, 21.2297518,
                },
            },
        };

        public static RouteSpec Find(string id)
        {
            foreach (var r in Routes) if (r.Id == id) return r;
            return null;
        }
    }
}
