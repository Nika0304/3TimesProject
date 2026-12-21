#!/usr/bin/env python3
"""
Generează vocea ghidului din Trecut, ca fișiere .wav, cu Gemini TTS (Google).

Textele vin din 3Timesapp/Assets/Scripts/Past/GuideTexts.cs (o singură sursă: ce scrie acolo, aia se aude).
Cheia vine din backend/.env (GEMINI_API_KEY), aceeași ca pentru server. Cheia nu se afișează nicăieri.

Pași:
  1. Ascultă vocile și alege una:
       python3 tools/ghid_vocal/genereaza_ghid.py --mostre
     (fișierele apar în _teste/voci/, câte unul pentru fiecare voce)
  2. Generează tot ghidul cu vocea aleasă:
       python3 tools/ghid_vocal/genereaza_ghid.py --voce Charon
     (fișierele apar în 3Timesapp/Assets/Resources/Guide/; aplicația le folosește singură)
  După ce schimbi un text în GuideTexts.cs, rulează din nou pasul 2 cu --din-nou ca să refaci înregistrările.

Merge doar cu biblioteca standard Python (fără pip install).
"""
import argparse
import base64
import json
import os
import re
import struct
import sys
import time
import urllib.error
import urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEXTS = os.path.join(ROOT, "3Timesapp", "Assets", "Scripts", "Past", "GuideTexts.cs")
# Poveștile traseelor ghidate (aceeași regulă: numele constantei = numele fișierului audio).
ROUTE_TEXTS = os.path.join(ROOT, "3Timesapp", "Assets", "Scripts", "Past", "RouteTexts.cs")
OUT = os.path.join(ROOT, "3Timesapp", "Assets", "Resources", "Guide")
SAMPLES = os.path.join(ROOT, "_teste", "voci")
ENV = os.path.join(ROOT, "backend", ".env")

STYLE = ("Ghid de muzeu care povestește în limba română: cald, calm și limpede, "
         "cu pauze firești între fraze, ca și cum ai sta lângă cineva în piață.")
# Vocile de încercat la --mostre (Google le descrie așa: Warm, Informative, Knowledgeable, Mature, Soft, Gentle).
SAMPLE_VOICES = ["Sulafat", "Charon", "Sadaltager", "Gacrux", "Achernar", "Vindemiatrix"]
MODELS = ["gemini-3.8-flash-tts", "gemini-3.1-flash-tts-preview"]
FALLBACK_MODEL = "gemini-2.5-flash-preview-tts"
API = "https://generativelanguage.googleapis.com/v1beta"


def read_key():
    key = os.environ.get("GEMINI_API_KEY", "").strip()
    if key:
        return key
    if os.path.exists(ENV):
        with open(ENV, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if line.startswith("GEMINI_API_KEY="):
                    return line.split("=", 1)[1].strip().strip('"').strip("'")
    sys.exit("Nu găsesc GEMINI_API_KEY (nici în mediu, nici în backend/.env).")


def read_texts():
    with open(TEXTS, encoding="utf-8") as f:
        src = f.read()
    if os.path.exists(ROUTE_TEXTS):
        with open(ROUTE_TEXTS, encoding="utf-8") as f:
            src += "\n" + f.read()
    texts = {}
    for m in re.finditer(r'public const string (\w+)\s*=\s*((?:"(?:[^"\\]|\\.)*"\s*\+?\s*)+);', src):
        parts = re.findall(r'"((?:[^"\\]|\\.)*)"', m.group(2))
        texts[m.group(1)] = "".join(p.replace('\\"', '"') for p in parts).strip()
    if not texts:
        sys.exit("N-am găsit textele în GuideTexts.cs.")
    return texts


def post(url, body, key):
    req = urllib.request.Request(url, data=json.dumps(body).encode("utf-8"), method="POST",
                                 headers={"Content-Type": "application/json", "x-goog-api-key": key})
    with urllib.request.urlopen(req, timeout=180) as r:
        return json.loads(r.read().decode("utf-8"))


def find_audio(node):
    """Ultimul bloc audio din răspuns (orice formă ar avea)."""
    found = None
    if isinstance(node, dict):
        if node.get("type") == "audio" and isinstance(node.get("data"), str):
            found = node["data"]
        inline = node.get("inlineData") or node.get("inline_data")
        if isinstance(inline, dict) and isinstance(inline.get("data"), str):
            found = inline["data"]
        for v in node.values():
            f = find_audio(v)
            if f:
                found = f
    elif isinstance(node, list):
        for v in node:
            f = find_audio(v)
            if f:
                found = f
    return found


def wav(pcm, rate=24000):
    return (b"RIFF" + struct.pack("<I", 36 + len(pcm)) + b"WAVEfmt " +
            struct.pack("<IHHIIHH", 16, 1, 1, rate, rate * 2, 2, 16) + b"data" + struct.pack("<I", len(pcm)) + pcm)


def synthesize(text, voice, key):
    last_error = None
    for model in MODELS:
        body = {
            "model": model,
            "input": [{"type": "user_input", "content": [{
                "type": "text", "text": text,
                "annotations": [{"type": "speech_metadata", "style": STYLE}]}]}],
            "response_format": {"type": "audio"},
            "generation_config": {"speech_config": [{"voice": voice}]},
        }
        try:
            data = find_audio(post(API + "/interactions", body, key))
            if data:
                audio = base64.b64decode(data)
                return audio if audio[:4] == b"RIFF" else wav(audio)
        except urllib.error.HTTPError as e:
            if e.code == 429:
                raise
            last_error = f"{model}: HTTP {e.code}"
    # Varianta mai veche a API-ului (generateContent).
    body = {
        "contents": [{"parts": [{"text": "Citește în limba română, cu vocea caldă și calmă a unui ghid de muzeu: " + text}]}],
        "generationConfig": {"responseModalities": ["AUDIO"],
                             "speechConfig": {"voiceConfig": {"prebuiltVoiceConfig": {"voiceName": voice}}}},
    }
    try:
        data = find_audio(post(f"{API}/models/{FALLBACK_MODEL}:generateContent", body, key))
        if data:
            audio = base64.b64decode(data)
            return audio if audio[:4] == b"RIFF" else wav(audio)
    except urllib.error.HTTPError as e:
        if e.code == 429:
            raise
        last_error = f"{FALLBACK_MODEL}: HTTP {e.code} {e.read()[:300].decode('utf-8', 'replace')}"
    raise RuntimeError(last_error or "răspuns fără audio")


PATIENT = False   # --rabdare: la limită, așteaptă oricât (până se resetează cererile pe zi)


def make(path, text, voice, key):
    attempt = 0
    while True:
        attempt += 1
        if attempt > 6 and not PATIENT:
            return False
        try:
            audio = synthesize(text, voice, key)
            with open(path, "wb") as f:
                f.write(audio)
            seconds = (len(audio) - 44) / 48000
            print(f"  gata: {os.path.relpath(path, ROOT)} ({seconds:.0f} s)")
            return True
        except urllib.error.HTTPError as e:
            if e.code == 429:
                wait = 600 if attempt > 6 else 20 * attempt
                print(f"  prea multe cereri, aștept {wait // 60} min..." if wait >= 60 else f"  prea multe cereri, aștept {wait} s...")
                time.sleep(wait)
                continue
            print(f"  eroare: HTTP {e.code}")
            if PATIENT and attempt < 12:
                time.sleep(120)
                continue
            return False
        except Exception as e:  # noqa: BLE001
            print(f"  eroare: {e}")
            if PATIENT and attempt < 40:
                print("  nu merge acum, aștept 10 min și reîncerc...")
                time.sleep(600)
                continue
            return False


def main():
    ap = argparse.ArgumentParser(description="Vocea ghidului din Trecut (Gemini TTS).")
    ap.add_argument("--mostre", action="store_true", help="câte o mostră pentru fiecare voce, în _teste/voci/")
    ap.add_argument("--voce", help="vocea aleasă, de exemplu Charon")
    ap.add_argument("--din-nou", action="store_true", help="refă și fișierele care există deja")
    ap.add_argument("--rabdare", action="store_true",
                    help="nu sări nicio poveste: la limita de cereri așteaptă (poate rula toată noaptea)")
    args = ap.parse_args()
    global PATIENT
    PATIENT = args.rabdare
    if not args.mostre and not args.voce:
        ap.print_help()
        return

    if args.voce:
        # „Sulafat.wav”, „sulafat” sau „ Sulafat ” → „Sulafat”
        args.voce = os.path.splitext(os.path.basename(args.voce.strip()))[0].capitalize()
    key = read_key()
    texts = read_texts()

    if args.mostre:
        os.makedirs(SAMPLES, exist_ok=True)
        sample = ". ".join(texts["Opera1900"].split(". ")[:3]) + "."
        print(f"Mostre în {os.path.relpath(SAMPLES, ROOT)}/ :")
        for v in SAMPLE_VOICES:
            make(os.path.join(SAMPLES, f"{v}.wav"), sample, v, key)
            time.sleep(4)
        print("Ascultă-le și alege vocea, apoi: python3 tools/ghid_vocal/genereaza_ghid.py --voce NUME")
        return

    os.makedirs(OUT, exist_ok=True)
    print(f"Ghidul cu vocea {args.voce}, în {os.path.relpath(OUT, ROOT)}/ :")
    ok = 0
    for name, text in texts.items():
        path = os.path.join(OUT, f"{name}.wav")
        if os.path.exists(path) and not args.din_nou:
            print(f"  există deja: {name}.wav")
            ok += 1
            continue
        if make(path, text, args.voce, key):
            ok += 1
        time.sleep(4)
    with open(os.path.join(OUT, "VOCE.txt"), "w", encoding="utf-8") as f:
        f.write(f"Voce: {args.voce} (Gemini TTS, Google). Texte: Assets/Scripts/Past/GuideTexts.cs.\n")
    print(f"Gata: {ok} din {len(texts)} povești. Deschide Unity ca să le importe, apoi Build And Run.")


if __name__ == "__main__":
    main()
