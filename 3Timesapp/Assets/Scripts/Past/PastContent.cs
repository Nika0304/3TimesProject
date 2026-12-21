using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.Networking;

namespace ThreeTimes.Past
{
    /// <summary>
    /// Trecutul corectat din admin (backend: /api/v1/past): textele notițelor și ale ghidului vocal, alinierea comună a
    /// clădirilor, plus trimiterea alinierilor făcute pe telefon și a sugestiilor utilizatorilor.
    /// Fără server (sau până răspunde), aplicația folosește textele și pozițiile ei.
    /// </summary>
    public static class PastContent
    {
        [Serializable] class TextDto { public string key; public string label; public string noteText; public string guideText; }
        [Serializable] class OffsetDto { public string id; public float x; public float y; public float z; public float yaw; }
        [Serializable] class ContentDto { public List<TextDto> texts = new List<TextDto>(); public List<OffsetDto> offsets = new List<OffsetDto>(); }
        [Serializable] class AlignmentDto { public string place; public float x; public float y; public float z; public float yaw; }
        [Serializable] class SuggestionDto { public string place; public int year; public string text; }

        static readonly Dictionary<string, TextDto> texts = new Dictionary<string, TextDto>();
        static float fetchedAt = -1000f;
        static bool fetching;

        static string Base => ServerSettings.Url + "/api/v1/past";

        /// <summary>Cheia unei notițe: titlul; la Catedrală, titlul și momentul (1936 / 1938 / 1946).</summary>
        public static string KeyFor(string title, int year)
        {
            if (title == "Catedrala Mitropolitană")
                return title + "|" + (year >= 1946 ? 1946 : year >= 1938 ? 1938 : 1936);
            return title;
        }

        /// <summary>Textul notiței din admin, dacă a fost scris acolo; altfel cel din aplicație.</summary>
        public static string Note(string key, string fallback) =>
            texts.TryGetValue(key, out var t) && !string.IsNullOrWhiteSpace(t.noteText) ? t.noteText : fallback;

        /// <summary>Povestea ghidului din admin (null dacă nu există).</summary>
        public static string Guide(string key) =>
            texts.TryGetValue(key, out var t) && !string.IsNullOrWhiteSpace(t.guideText) ? t.guideText : null;

        /// <summary>Ia textele și alinierea comună de pe server (cel mult o dată pe minut).</summary>
        public static IEnumerator Refresh()
        {
            if (!ServerSettings.IsConfigured || fetching || Time.realtimeSinceStartup - fetchedAt < 60f) yield break;
            fetching = true;
            var request = UnityWebRequest.Get(Base + "/content");
            TraceApi.Prepare(request, 8, false);
            yield return request.SendWebRequest();
            fetching = false;
            fetchedAt = Time.realtimeSinceStartup;
            bool ok = request.result == UnityWebRequest.Result.Success;
            string json = ok ? request.downloadHandler.text : null;
            if (!ok) Debug.Log("[3Times] Trecutul de pe server: " + TraceApi.ErrorOf(request));
            request.Dispose();
            if (!ok) yield break;
            ContentDto content = null;
            try { content = JsonUtility.FromJson<ContentDto>(json); }
            catch (Exception) { /* rămân textele din aplicație */ }
            if (content == null) yield break;
            texts.Clear();
            foreach (var t in content.texts) if (!string.IsNullOrEmpty(t.key)) texts[t.key] = t;
            AlignStore.ClearServer();
            foreach (var o in content.offsets) AlignStore.SetServer(o.id, new Vector4(o.x, o.y, o.z, o.yaw));
            TestLog.Add($"Trecutul de pe server: {texts.Count} texte, {content.offsets.Count} alinieri comune");
        }

        /// <summary>Trimite alinierea făcută pe telefon (adminul o poate aplica pentru toți).</summary>
        public static IEnumerator SendAlignment(string place, Vector4 v)
        {
            if (!ServerSettings.IsConfigured) yield break;
            var body = JsonUtility.ToJson(new AlignmentDto { place = place, x = v.x, y = v.y, z = v.z, yaw = v.w });
            var request = Post("/alignments", body);
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
                Debug.Log("[3Times] Alinierea nu a ajuns la server: " + TraceApi.ErrorOf(request));
            request.Dispose();
        }

        /// <summary>Trimite o sugestie; done(eroare sau null).</summary>
        public static IEnumerator SendSuggestion(string place, int year, string text, Action<string> done)
        {
            if (!ServerSettings.IsConfigured)
            {
                done?.Invoke("Sugestiile ajung la echipă prin server: pune adresa lui în Meniu, la „Server”.");
                yield break;
            }
            var body = JsonUtility.ToJson(new SuggestionDto { place = place, year = year, text = text });
            var request = Post("/suggestions", body);
            yield return request.SendWebRequest();
            string error = request.result == UnityWebRequest.Result.Success ? null : TraceApi.ErrorOf(request);
            request.Dispose();
            done?.Invoke(error);
        }

        static UnityWebRequest Post(string path, string json)
        {
            var request = new UnityWebRequest(Base + path, "POST",
                new DownloadHandlerBuffer(), new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)));
            request.SetRequestHeader("Content-Type", "application/json");
            TraceApi.Prepare(request, 10, false);
            return request;
        }
    }
}
