using System;
using System.Collections;
using System.Text;
using ThreeTimes.Data;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace ThreeTimes.UI
{
    /// <summary>
    /// Meniu → „Ia legătura cu noi”: un mesaj către echipa 3Times (o problemă, o idee, altceva), cu email opțional pentru
    /// răspuns. Pleacă la server (POST /api/v1/contact) și apare în admin, la „Mesaje”. Nu e public.
    /// </summary>
    public class ContactView
    {
        [Serializable] class Body { public string reason; public string text; public string email; }

        static readonly string[] Reasons = { "problema", "idee", "altceva" };

        readonly UIRouter router;
        readonly MonoBehaviour host;
        readonly VisualElement screen, form, done;
        readonly Button[] tabs = new Button[3];
        readonly TextField text, email;
        readonly Button send;
        readonly Label status;
        int reason;
        bool sending;

        public bool IsOpen => screen != null && !screen.ClassListContains("hidden");

        public ContactView(VisualElement root, UIRouter router, MonoBehaviour host)
        {
            this.router = router;
            this.host = host;
            screen = root.Q("screen-contact");
            form = root.Q("contact-form");
            done = root.Q("contact-done");
            text = root.Q<TextField>("contact-text");
            email = root.Q<TextField>("contact-email");
            send = root.Q<Button>("contact-send");
            status = root.Q<Label>("contact-status");
            string[] names = { "contact-reason-problem", "contact-reason-idea", "contact-reason-other" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                tabs[i] = root.Q<Button>(names[i]);
                if (tabs[i] != null) tabs[i].clicked += () => Pick(k);
            }
            root.Q<Button>("contact-back").clicked += Close;
            root.Q<Button>("menu-contact").clicked += Open;
            root.Q<Button>("contact-again").clicked += () => ShowForm(true);
            send.clicked += Send;
        }

        public void Open()
        {
            ShowForm(true);
            if (email != null && string.IsNullOrEmpty(email.value) && AccountSession.IsSignedIn) email.value = AccountSession.Email;
            UIRouter.SetVisible(screen, true);
        }

        public void Close() => UIRouter.SetVisible(screen, false);

        void ShowForm(bool on)
        {
            UIRouter.SetVisible(form, on);
            UIRouter.SetVisible(done, !on);
            if (on)
            {
                if (text != null) text.value = "";
                if (status != null) status.text = "";
                Pick(reason);
            }
        }

        void Pick(int k)
        {
            reason = k;
            for (int i = 0; i < 3; i++) tabs[i]?.EnableInClassList("seg--active", i == k);
            if (text != null)
                text.textEdition.placeholder = k == 0 ? "Ce nu a mers? Unde erai și ce ai apăsat?"
                    : k == 1 ? "Ce ți-ar plăcea să vezi în 3Times?" : "Scrie-ne orice.";
        }

        void Send()
        {
            if (sending) return;
            var message = (text?.value ?? "").Trim();
            if (message.Length == 0) { Status("Scrie mai întâi mesajul."); return; }
            if (!ServerSettings.IsConfigured) { Status("Mesajele ajung la echipă prin server: pune adresa lui în Meniu, la „Server”."); return; }
            host.StartCoroutine(SendRoutine(message, (email?.value ?? "").Trim()));
        }

        IEnumerator SendRoutine(string message, string mail)
        {
            sending = true;
            send.SetEnabled(false);
            Status("Se trimite…");
            var json = JsonUtility.ToJson(new Body { reason = Reasons[reason], text = message, email = mail });
            var request = new UnityWebRequest(ServerSettings.Url + "/api/v1/contact", "POST",
                new DownloadHandlerBuffer(), new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)));
            request.SetRequestHeader("Content-Type", "application/json");
            TraceApi.Prepare(request, 12);
            yield return request.SendWebRequest();
            bool ok = request.result == UnityWebRequest.Result.Success;
            string error = ok ? null : TraceApi.ErrorOf(request);
            request.Dispose();
            sending = false;
            send.SetEnabled(true);
            if (!ok) { Status("Mesajul nu a plecat: " + error); yield break; }
            TestLog.Add("Mesaj către echipă trimis");
            ShowForm(false);
        }

        void Status(string message)
        {
            if (status != null) status.text = message;
        }
    }
}
