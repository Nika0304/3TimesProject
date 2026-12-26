using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;

namespace ThreeTimes.Data
{
    /// <summary>
    /// Numele locului pentru cartea poștală (strada și orașul), de la server (GET /api/v1/place, care întreabă
    /// OpenStreetMap). Fără server sau fără răspuns în câteva secunde: gol, iar cartea apare fără loc.
    /// </summary>
    public static class PlaceApi
    {
        [Serializable] class Place { public string name; }

        public static IEnumerator Name(double lat, double lng, Action<string> done)
        {
            string server = ServerSettings.Url;
            if (string.IsNullOrEmpty(server)) { done?.Invoke(""); yield break; }
            string url = $"{server}/api/v1/place?lat={lat.ToString("F6", CultureInfo.InvariantCulture)}" +
                         $"&lng={lng.ToString("F6", CultureInfo.InvariantCulture)}";
            using var request = UnityWebRequest.Get(url);
            request.timeout = 6;
            yield return request.SendWebRequest();
            string name = "";
            if (request.result == UnityWebRequest.Result.Success)
            {
                try { name = JsonUtility.FromJson<Place>(request.downloadHandler.text)?.name ?? ""; }
                catch (Exception) { name = ""; }
            }
            done?.Invoke(name);
        }
    }
}
