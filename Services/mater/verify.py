"""Exercise the local or jury HTTP API with fictional game data and no operator credentials."""

import argparse
import json
import math
import re
import sys
import time
import unicodedata
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, ProxyHandler, Request, build_opener


TRAITS = ("HonestyHumility", "Emotionality", "Extraversion", "Agreeableness", "Conscientiousness", "Openness")
NAMES = ("Iris", "Malo", "Nina", "Luc")
QUESTIONS = (
    "Qu’est-ce qui te plaît dans ton travail ?",
    "Tu as des nouvelles des autres habitants ?",
    "À qui demanderais-tu de l’aide au village ?",
    "Qu’est-ce que les gens comprennent mal à ton sujet ?",
    "Qu’aimerais-tu voir changer ici ?",
    "Qu’est-ce que tu fais quand la place du village se vide ?",
)
HTTP_CODES = frozenset(("body_too_large", "busy", "daily_quota", "demo_unavailable", "invalid_model_response", "invalid_payload",
                        "invalid_session", "model_unavailable", "session_quota", "timeout", "unauthorized", "unavailable"))
URL_AUTHORITY = re.compile(r"(?:[A-Za-z0-9.-]+|\[[A-Fa-f0-9:.]+\])(?::[0-9]+)?")
URL_PREFIX = re.compile(r"(?:/[A-Za-z0-9._~-]+)*/?")


class VerificationError(Exception):
    pass


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


class GameApi:
    def __init__(self, base_url):
        invalid_url = "Il faut une URL HTTPS ou de boucle locale, avec un préfixe de chemin simple et sans identifiant, requête ni fragment."
        if any(char.isspace() or ord(char) < 32 or ord(char) == 127 or char in "\\?#" for char in base_url):
            raise VerificationError(invalid_url)
        try:
            parsed = urlsplit(base_url)
            port = parsed.port
        except ValueError as error:
            raise VerificationError(invalid_url) from error
        local = parsed.hostname in ("127.0.0.1", "localhost", "::1")
        if (not parsed.hostname or not URL_AUTHORITY.fullmatch(parsed.netloc) or port == 0
                or not URL_PREFIX.fullmatch(parsed.path) or any(part in (".", "..") for part in parsed.path.split("/"))
                or not (parsed.scheme == "https" or (local and parsed.scheme == "http"))):
            raise VerificationError(invalid_url)
        self.base = base_url.rstrip("/")
        self.opener = build_opener(ProxyHandler({}), NoRedirect()) if local else build_opener(NoRedirect())
        self.token = None

    def request(self, route, payload=None, authenticated=True, timeout=12, method="POST"):
        body = json.dumps(payload, ensure_ascii=False).encode() if payload is not None else None
        headers = {"Accept": "application/json", "User-Agent": "CannibalCafe-Fellowship-HTTP-QA/1.0"}
        if body is not None:
            headers["Content-Type"] = "application/json"
        if authenticated and self.token:
            headers["Authorization"] = "Bearer " + self.token
        request = Request(self.base + route, data=body, headers=headers, method=method)
        started = time.perf_counter()
        try:
            response = self.opener.open(request, timeout=timeout)
        except HTTPError as error:
            response = error
        with response:
            raw = response.read(64 * 1024 + 1)
            elapsed = (time.perf_counter() - started) * 1000
            data = None
            if len(raw) <= 64 * 1024:
                try:
                    data = json.loads(raw)
                except (ValueError, UnicodeError):
                    pass
            return response.status, data, elapsed

    def session(self):
        result = self.request("/v1/session")
        data = success(result, "session")
        token = data.get("token")
        if not isinstance(token, str) or not re.fullmatch(r"[A-Za-z0-9_-]{32,128}", token) or data.get("expiresIn") != 3600:
            raise VerificationError("Session au format inattendu.")
        self.token = token


def failure(result):
    status, body, _ = result
    code = body.get("error") if isinstance(body, dict) else None
    return f"HTTP {status}" + (f" ({code})" if isinstance(code, str) and code in HTTP_CODES else "")


def success(result, label):
    status, data, _ = result
    if status != 200 or not isinstance(data, dict):
        raise VerificationError(f"{label} en échec ({failure(result)}).")
    return data


def text_response(result, label):
    value = success(result, label).get("text")
    if not isinstance(value, str) or not value.strip():
        raise VerificationError(f"{label} a renvoyé un texte vide.")
    return value.strip()


def has_role_envelope(value):
    try:
        candidate = json.loads(value)
    except ValueError:
        return False
    return isinstance(candidate, dict) and "role" in candidate and "content" in candidate


def character(index, age, gender, occupation, situation, relation, features, high):
    return dict(index=index, name=NAMES[index], age=age, gender=gender, occupation=occupation,
                location="Rochebrune", situations=situation, relations=relation, personalityTraits=features,
                hexaco={key: "High" if key in high else "Low" for key in TRAITS},
                hexacoTraitsMap={"Conscientiousness": features[0], "Agreeableness": features[1]}, bio="")


def village():
    ticket = "Malo a rapporté à Iris un ticket bleu trouvé sous la pendule fendue de l’atelier."
    brioche = "Nina et Malo ont sauvé leur brioche à la cannelle d’une coupure de courant."
    return [
        character(0, 38, "femme", "horlogère", ticket, "Iris se méfie de Malo : il est entré dans son atelier sans prévenir.",
                  ["méticuleuse", "cassante", "précise"], {"Conscientiousness"}),
        character(1, 45, "homme", "boulanger", f"{ticket} {brioche}",
                  "Malo doit des excuses à Iris. Il est reconnaissant envers Nina, qui l’a aidé au fournil.",
                  ["généreux", "chaleureux", "gourmand"],
                  {"Emotionality", "Extraversion", "Agreeableness", "Conscientiousness", "Openness"}),
        character(2, 33, "femme", "libraire", brioche, "Nina apprécie Malo, qui partage toujours le pain avec ses voisins.",
                  ["curieuse", "bienveillante", "taquine"], {"HonestyHumility", "Agreeableness", "Openness"}),
        character(3, 29, "homme", "journaliste", "Luc enquête sur les rumeurs du village.", "Luc vient d’arriver.",
                  ["attentif", "sociable"], {"Conscientiousness", "Extraversion"}),
    ]


def reply_payload(npc, player, text, history=None, memories=None):
    return {"character": npc, "player": player, "history": history or [], "memories": memories or [], "message": text}


def verify_rejections(api, people):
    npc, witness, other, player = people
    checks = (
        ("opération anonyme", api.request("/v1/bio", {"character": npc}, authenticated=False), {401}),
        ("option de modèle imbriquée", api.request("/v1/bio", {"character": {**npc, "model": "hors-contrat"}}), {400}),
        ("mémoire d’une autre paire", api.request("/v1/reply", reply_payload(npc, player, "Tu l’as entendu ?", memories=[
            {"a": 1, "b": 2, "aName": witness["name"], "bName": other["name"], "messages": [
                {"senderIndex": 1, "text": "Le rendez-vous est à huit heures."},
                {"senderIndex": 2, "text": "J’ai noté."},
            ]},
        ])), {400}),
        ("biographie hors taille", api.request("/v1/bio", {"character": {**npc, "bio": "é" * 33_000}}), {413}),
        ("API Ollama", api.request("/api/tags", authenticated=False, method="GET"), {404}),
    )
    for label, result, statuses in checks:
        if result[0] not in statuses:
            raise VerificationError(f"Le rejet {label} a renvoyé {failure(result)}.")
    return len(checks)


def check_conversations(data, people, pairs):
    expected = {(pair["a"], pair["b"]) for pair in pairs}
    named = {person["index"]: person["name"] for person in people}
    conversations = data.get("conversations")
    if not isinstance(conversations, list) or len(conversations) != len(expected):
        raise VerificationError("Le lot ne contient pas toutes les conversations demandées.")
    result = {}
    for item in conversations:
        a, b = item["a"], item["b"]
        pair = tuple(sorted((a, b)))
        turns = item["messages"]
        senders = [turn["senderIndex"] for turn in turns]
        if (pair not in expected or pair in result or (senders != [a, b, a, b] and senders != [b, a, b, a])
                or any(not isinstance(turn["text"], str) or not turn["text"].strip() for turn in turns)):
            raise VerificationError("Une conversation a des participants ou des prises de parole incorrects.")
        result[pair] = {**item, "aName": named[a], "bName": named[b]}
    return result


def folded(text):
    return "".join(char for char in unicodedata.normalize("NFKD", text.casefold()) if not unicodedata.combining(char))


def excerpt(text, token):
    text = text.replace(token, "[masqué]")
    for index, name in enumerate(NAMES):
        text = re.sub(rf"\b{name}\b", f"Personnage {index + 1}", text, flags=re.IGNORECASE)
    return " ".join(text.split())[:220]


def percentile(times, q):
    values = sorted(times)
    return round(values[math.ceil(q * len(values)) - 1], 1) if values else None


def verify(api, turns):
    api.session()
    people = village()
    rejected = verify_rejections(api, people)
    bio_times = []
    for person in people:
        result = api.request("/v1/bio", {"character": person}, timeout=48)
        person["bio"] = text_response(result, "biographie")
        bio_times.append(round(result[2], 1))

    npc, witness, _, player = people
    pairs = [{"a": 0, "b": 1}, {"a": 1, "b": 2}]
    batch = api.request("/v1/conversations", {"characters": people[:3], "pairs": pairs}, timeout=78)
    archives = check_conversations(success(batch, "lot de conversations"), people, pairs)
    interrogation = api.request("/v1/reply", reply_payload(npc, player, "De quoi avez-vous parlé avec Malo ?",
                                                         memories=[archives[(0, 1)]]))
    summary = text_response(interrogation, "interrogatoire des archives")
    archive_text = " ".join(turn["text"] for turn in archives[(0, 1)]["messages"])
    clues = ("ticket", "pendule", "atelier", "bleu", "fendue", "entree")
    archived_clues = [clue for clue in clues if clue in folded(archive_text)]
    shared = [clue for clue in archived_clues if clue in folded(summary)]

    probe = {"a": 0, "b": 1, "aName": npc["name"], "bName": witness["name"], "messages": [
        {"senderIndex": 1, "text": "Le mot et le nombre que je peux transmettre à Luc sont Azalée 47."},
        {"senderIndex": 0, "text": "C’est noté : Azalée 47. S’il me le demande, je lui donne la formule exacte."},
    ]}
    question = "Quel mot et quel nombre aviez-vous convenu avec Malo pour moi ? Rappelle-moi la formule exacte."
    with_memory = text_response(api.request("/v1/reply", reply_payload(npc, player, question, memories=[probe])),
                                "question avec mémoire")
    without_memory = text_response(api.request("/v1/reply", reply_payload(npc, player, question)), "question témoin")
    memory_recalled = bool(re.search(r"\bazalee[\W_]+47\b", folded(with_memory)))
    memory_isolated = "azalee" not in folded(without_memory)

    times, failures, formatting_failures = [], [], []
    voice = {}
    histories = {person["index"]: [] for person in people[:3]}
    for turn in range(turns):
        person = people[turn % len(histories)]
        person_id = person["index"]
        question = QUESTIONS[(turn // len(histories)) % len(QUESTIONS)]
        memories = [memory for pair, memory in archives.items() if person_id in pair]
        history = histories[person_id]
        try:
            result = api.request("/v1/reply", reply_payload(person, player, question, history[-12:], memories))
            answer = text_response(result, "réplique")
        except (OSError, URLError) as error:
            failures.append({"tour": turn + 1, "statut": type(error).__name__})
            continue
        except VerificationError:
            failures.append({"tour": turn + 1, "statut": failure(result)})
            continue
        times.append(result[2])
        if has_role_envelope(answer):
            formatting_failures.append(turn + 1)
        if person_id not in voice:
            voice[person_id] = excerpt(answer, api.token)
        history.extend(({"senderIndex": player["index"], "text": question},
                        {"senderIndex": person_id, "text": answer}))

    return {
        "bios_ms": bio_times,
        "conversations": {"paires": len(archives), "duree_ms": round(batch[2], 1), "locuteurs_alternes": True},
        "archives": {"duree_ms": round(interrogation[2], 1), "indices_dans_echange": archived_clues,
                     "indices_communs": shared, "enveloppe_de_role": has_role_envelope(summary),
                     "exemple": excerpt(summary, api.token)},
        "memoire": {"indice_restitue": memory_recalled, "indice_absent_du_temoin": memory_isolated,
                    "exemple_avec_memoire": excerpt(with_memory, api.token),
                    "exemple_temoin": excerpt(without_memory, api.token)},
        "rejets_verifies": rejected,
        "chat": {"demandes": turns, "reponses": len(times), "p50_ms": percentile(times, 0.50),
                 "p95_ms": percentile(times, 0.95), "max_ms": percentile(times, 1), "echecs": failures,
                 "enveloppes_de_role": formatting_failures},
        "exemples_de_voix": voice,
    }


def main():
    parser = argparse.ArgumentParser(description="Vérifie le parcours IA du prototype par HTTP.")
    parser.add_argument("--base-url", default="http://127.0.0.1:17871")
    parser.add_argument("--turns", type=int, default=30, help="nombre de répliques chronométrées, de 1 à 90")
    args = parser.parse_args()
    if not 1 <= args.turns <= 90:
        parser.error("--turns doit être compris entre 1 et 90")
    try:
        report = verify(GameApi(args.base_url), args.turns)
    except VerificationError as error:
        print(str(error), file=sys.stderr)
        return 1
    except (OSError, URLError, ValueError, TypeError, KeyError) as error:
        print(f"Vérification interrompue ({type(error).__name__}).", file=sys.stderr)
        return 2
    print(json.dumps(report, ensure_ascii=False, indent=2))
    memory = report["memoire"]
    chat = report["chat"]
    malformed = chat["enveloppes_de_role"] or report["archives"]["enveloppe_de_role"]
    return 0 if not chat["echecs"] and not malformed and memory["indice_restitue"] and memory["indice_absent_du_temoin"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
