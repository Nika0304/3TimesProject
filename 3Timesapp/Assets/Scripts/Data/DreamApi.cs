using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace ThreeTimes.Data
{
    /// <summary>O idee din „Orașul visat”, cum vine de la server.</summary>
    [Serializable]
    public class DreamIdea
    {
        public string id;
        public string kind;           // TREE, BENCH, FOUNTAIN, BIKE, LIGHT, PLAY, FLOWERS, BUILDING, OTHER
        public string variant;        // la clădiri: CAFE, LIBRARY, SPORT, HOMES, PLAIN
        public string text;
        public double latitude;
        public double longitude;
        public double altitude;
        public float headingDegrees;  // încotro privește schița (de unde a fost pusă)
        public int votes;
        public bool myVote;
        public bool mine;
        public bool reported;
        public string createdAt;
        public double distanceMeters;
    }

    /// <summary>„Orașul visat” pe server: /api/v1/dreams.</summary>
    public static class DreamApi
    {
        public struct Kind
        {
            public string Id, Label, Phrase;
        }

        /// <summary>Ce se poate visa, în ordinea din foaie.</summary>
        public static readonly Kind[] Kinds =
        {
            new Kind { Id = "TREE", Label = "Copac", Phrase = "un copac" },
            new Kind { Id = "BENCH", Label = "Bancă", Phrase = "o bancă" },
            new Kind { Id = "FOUNTAIN", Label = "Fântână", Phrase = "o fântână" },
            new Kind { Id = "BIKE", Label = "Pistă de biciclete", Phrase = "o pistă de biciclete" },
            new Kind { Id = "LIGHT", Label = "Lumină", Phrase = "mai multă lumină" },
            new Kind { Id = "PLAY", Label = "Loc de joacă", Phrase = "un loc de joacă" },
            new Kind { Id = "FLOWERS", Label = "Flori", Phrase = "flori" },
            new Kind { Id = "BUILDING", Label = "Clădire", Phrase = "o clădire" },
            new Kind { Id = "OTHER", Label = "Altceva", Phrase = "altceva" },
        };

        /// <summary>Felurile de clădire (rândul al doilea din foaie, când alegi „Clădire”).</summary>
        public static readonly Kind[] Buildings =
        {
            new Kind { Id = "CAFE", Label = "Cafenea", Phrase = "o cafenea" },
            new Kind { Id = "LIBRARY", Label = "Bibliotecă", Phrase = "o bibliotecă" },
            new Kind { Id = "SPORT", Label = "Sală de sport", Phrase = "o sală de sport" },
            new Kind { Id = "HOMES", Label = "Locuințe", Phrase = "locuințe" },
            new Kind { Id = "PLAIN", Label = "Altă clădire", Phrase = "o clădire" },
        };

        /// <summary>Ce e ideea, în cuvinte: „o cafenea”, „un copac”...</summary>
        public static string PhraseOf(DreamIdea idea)
        {
            if (idea.kind == "BUILDING")
                foreach (var b in Buildings) if (b.Id == idea.variant) return b.Phrase;
            return KindOf(idea.kind).Phrase;
        }

        public static string LabelOf(DreamIdea idea)
        {
            if (idea.kind == "BUILDING")
                foreach (var b in Buildings) if (b.Id == idea.variant) return b.Label;
            return KindOf(idea.kind).Label;
        }

        public static Kind KindOf(string id)
        {
            foreach (var k in Kinds) if (k.Id == id) return k;
            return Kinds[Kinds.Length - 1];
        }

        [Serializable] class Ideas { public List<DreamIdea> ideas = new List<DreamIdea>(); }
        [Serializable] class ReportBody { public string reason; }

        [Serializable]
        class CreateBody
        {
            public string id, kind, variant, text;
            public double latitude, longitude, altitude;
            public float headingDegrees, accuracyMeters;
        }

        static string Base => ServerSettings.Url + "/api/v1/dreams";

        public static IEnumerator Nearby(double lat, double lng, float radius, Action<List<DreamIdea>, string> done)
        {
            string url = $"{Base}/nearby?lat={F(lat)}&lng={F(lng)}&radius={F(radius)}";
            yield return GetList(url, done);
        }

        public static IEnumerator Top(int limit, Action<List<DreamIdea>, string> done)
        {
            yield return GetList($"{Base}/top?limit={limit}", done);
        }

        static IEnumerator GetList(string url, Action<List<DreamIdea>, string> done)
        {
            var request = UnityWebRequest.Get(url);
            TraceApi.Prepare(request, 10, false);
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                string error = TraceApi.ErrorOf(request);
                request.Dispose();
                done(null, error);
                yield break;
            }
            List<DreamIdea> list = null;
            try { list = JsonUtility.FromJson<Ideas>(request.downloadHandler.text)?.ideas; }
            catch (Exception) { /* răspuns stricat */ }
            request.Dispose();
            done(list ?? new List<DreamIdea>(), null);
        }

        public static IEnumerator Create(DreamIdea idea, float accuracy, Action<DreamIdea, string> done)
        {
            var body = new CreateBody
            {
                id = idea.id, kind = idea.kind, variant = idea.variant ?? "", text = idea.text ?? "",
                latitude = idea.latitude, longitude = idea.longitude, altitude = idea.altitude,
                headingDegrees = idea.headingDegrees, accuracyMeters = accuracy
            };
            yield return Send(Base, "POST", JsonUtility.ToJson(body), done);
        }

        public static IEnumerator Vote(string id, bool on, Action<DreamIdea, string> done)
        {
            yield return Send($"{Base}/{id}/vote?on={(on ? "true" : "false")}", "POST", null, done);
        }

        public static IEnumerator Report(string id, string reason, Action<bool, string> done)
        {
            yield return Send($"{Base}/{id}/report", "POST", JsonUtility.ToJson(new ReportBody { reason = reason ?? "" }),
                (DreamIdea _, string error) => done(error == null, error), expectIdea: false);
        }

        public static IEnumerator Delete(string id, Action<bool, string> done)
        {
            yield return Send($"{Base}/{id}", "DELETE", null,
                (DreamIdea _, string error) => done(error == null, error), expectIdea: false);
        }

        static IEnumerator Send(string url, string method, string json, Action<DreamIdea, string> done, bool expectIdea = true)
        {
            var request = new UnityWebRequest(url, method, new DownloadHandlerBuffer(),
                json == null ? null : new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)));
            if (json != null) request.SetRequestHeader("Content-Type", "application/json");
            TraceApi.Prepare(request, 20);
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                string error = TraceApi.ErrorOf(request);
                request.Dispose();
                done(null, error);
                yield break;
            }
            DreamIdea idea = null;
            if (expectIdea)
            {
                try { idea = JsonUtility.FromJson<DreamIdea>(request.downloadHandler.text); }
                catch (Exception) { /* răspuns stricat */ }
            }
            request.Dispose();
            done(idea, null);
        }

        static string F(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
