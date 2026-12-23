using System.Security.Cryptography;

namespace ThreeTimes.Core
{
    /// <summary>
    /// „Generează o parolă” (decis 22 dec): patru cuvinte scurte, ușor de citit și de scris (fără diacritice), cu
    /// cratimă între ele și două cifre la final, de ex. „Ceai-Luna-Pod-Nor-47”. ~22 de biți pe cuvânt × 4 + cifrele:
    /// destul de puternică; trece de „puternică” și la indicatorul aplicației (≥16 caractere, 4 feluri de caractere).
    /// </summary>
    public static class PasswordGenerator
    {
        static readonly string[] Words =
        {
            "Ceai", "Luna", "Pod", "Nor", "Mare", "Lac", "Brad", "Cer", "Stea", "Ploaie", "Vara", "Iarna", "Munte",
            "Vale", "Pana", "Cana", "Mar", "Para", "Nuca", "Fluture", "Urs", "Vulpe", "Lup", "Cerb", "Bufnita",
            "Rata", "Gasca", "Pisica", "Catel", "Zmeu", "Balaur", "Castel", "Turn", "Opera", "Tramvai", "Bicicleta",
            "Barca", "Vapor", "Tren", "Gara", "Strada", "Parc", "Banca", "Fantana", "Floare", "Lalea", "Trandafir",
            "Busuioc", "Cafea", "Lapte", "Miere", "Paine", "Covrig", "Gogoasa", "Clatita", "Vioara", "Pian", "Toba",
            "Chitara", "Carte", "Caiet", "Creion", "Ceas", "Umbrela", "Palarie", "Fular", "Manusa", "Soare", "Vant",
            "Fulger", "Curcubeu", "Zapada", "Gheata", "Nisip", "Scoica", "Val", "Port", "Far", "Insula", "Padure",
            "Frunza", "Ghinda", "Castana", "Dovleac", "Morcov", "Ardei", "Cirese", "Caise", "Prune", "Struguri"
        };

        public static string Words4()
        {
            var parts = new string[5];
            for (int i = 0; i < 4; i++) parts[i] = Words[RandomNumberGenerator.GetInt32(Words.Length)];
            parts[4] = RandomNumberGenerator.GetInt32(10, 100).ToString();
            return string.Join("-", parts);
        }
    }
}
