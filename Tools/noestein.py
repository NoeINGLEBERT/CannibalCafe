"""Assemble the two tested players and verify the corresponding public download."""

import argparse
import hashlib
import http.client
from pathlib import Path, PurePosixPath
import re
import subprocess
import time
import zipfile


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Builds"
APK = OUT / "Android/CannibalCafe.apk"
WIN = OUT / "CannibalCafe-SpeedEating-Windows-x64.zip"
LINK = OUT / "Noestein-lien.txt"
WINDOWS_FILES = {"CannibalCafe.exe", "CannibalCafe.Google.json.example", "UnityPlayer.dll", "UnityCrashHandler64.exe"}
WINDOWS_DIRS = {"D3D12", "MonoBleedingEdge", "CannibalCafe_Data"}
MATERIAL = ("rapport-noestein.md", "speed-eating.md", "speed-eating-ia.md", "google-noestein.md",
            "CannibalCafe.Google.json.example", "CannibalCafe-Atelier-fiches.docx")


def ensure(ok, message):
    if not ok:
        raise ValueError(message)


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def safe_path(name):
    parts = PurePosixPath(name).parts
    ensure(parts and ".." not in parts and name == "/".join(parts) and "\\" not in name
           and ":" not in name and not name.startswith("/"), "Chemin inattendu " + name)
    ensure((len(parts) == 1 and name in WINDOWS_FILES) or (len(parts) > 1 and parts[0] in WINDOWS_DIRS),
           "Élément étranger au client " + name)
    ensure(not name.lower().endswith((".log", ".pdb", ".jks", ".pem", ".key", ".keystore", ".pfx", ".ppk"))
           and "donotship" not in name.lower(), "Fichier de travail inattendu " + name)


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, text=True).strip()


def build(version, revision, gallery):
    ensure(re.fullmatch(r"\d+\.\d+(?:\.\d+)?", version), "Version invalide")
    ensure(re.fullmatch(r"[a-f0-9]{7,40}", revision), "Révision invalide")
    commit = git("rev-parse", "--verify", revision + "^{commit}")
    short = commit[:7]
    date = time.gmtime(int(git("show", "-s", "--format=%ct", commit)))[:6]
    with zipfile.ZipFile(APK) as game, zipfile.ZipFile(WIN) as player:
        ensure("lib/arm64-v8a/libil2cpp.so" in game.namelist(), "APK ARM64 manquant")
        ensure(game.testzip() is None and player.testzip() is None, "Erreur de lecture des clients")
        for source, folder, code, codec in (
            (game, "assets/bin/Data/", "Managed/Metadata/global-metadata.dat", "utf-8"),
            (player, "CannibalCafe_Data/", "Managed/Assembly-CSharp.dll", "utf-16le"),
        ):
            ensure(version.encode() in source.read(folder + "globalgamemanagers"), "Vérifie les versions des clients")
            ensure(b"https://sylvian.ddns.net/cannibalcafe" in source.read(folder + "level0"), "Relais absent")
            ensure("DINNER SMOKE PASSED".encode(codec) not in source.read(folder + code), "Client de diagnostic")
        names = [e.filename for e in player.infolist() if not e.is_dir()]
        for name in names:
            safe_path(name)
        ensure(len(set(n.casefold() for n in names)) == len(names) and WINDOWS_FILES <= set(names),
               "Contenu Windows incomplet ou ambigu")
        ensure(player.read("CannibalCafe.Google.json.example") ==
               (ROOT / "docs" / "CannibalCafe.Google.json.example").read_bytes(), "Exemple Google différent")
        kit = OUT / f"CannibalCafe-Noestein-{version}-{short}.zip"
        attachment = OUT / f"CannibalCafe-Fiches-{version}.html"
        notes = (ROOT / "docs/rapport-noestein.md").read_text(encoding="utf-8-sig")
        ensure(f"Version {version} " in notes, "Rapport à mettre à jour")
        intro = (
            f"Cannibal Café  /  Speed Eating   ·   {version}   ·   {short}\n\n"
            "Extrais l’archive en entier et installe la même version sur les deux appareils.\n"
            "Windows x64    Ouvre Windows-x64/CannibalCafe.exe en gardant les fichiers à côté.\n"
            "Android ARM64  Installe Android/CannibalCafe.apk. La signature est celle des essais.\n\n"
            "Connecte-toi par e-mail avec deux comptes distincts. Dans Host, crée la table.\n"
            "Sur l’autre appareil, ouvre Menu et rejoins la table de ton partenaire.\n"
            "Ouvre Profile pour régler Music et Effects séparément.\n\n"
            "Les changements et les points à tester sont dans docs/rapport-noestein.md.\n"
            "Pour écrire et annoter les douze rôles, fais une copie de docs/CannibalCafe-Atelier-fiches.docx.\n"
        )
        if gallery:
            intro += "Ouvre Fiches.html dans un navigateur pour comparer les tirages sans connexion.\n"
        intro += "Les empreintes SHA-256 du kit sont dans SHA256.txt.\n"
        entries = {"Android/CannibalCafe.apk": APK}
        entries.update({"docs/" + name: ROOT / "docs" / name for name in MATERIAL})
        # Package only the clean worksheet tracked with the report. An edited
        # copy with private playtest notes must not silently replace it.
        worksheet = "docs/CannibalCafe-Atelier-fiches.docx"
        ensure(entries[worksheet].read_bytes() == subprocess.check_output(
            ["git", "show", "HEAD:" + worksheet], cwd=ROOT), "Utilise la fiche vierge du dépôt")
        if gallery:
            entries["Fiches.html"] = attachment
        # A re-run for the same source must not overwrite an already shared, different archive.
        tmp = kit.with_suffix(".zip.tmp")
        signatures = {}

        def add(dest, payload):
            file = zipfile.ZipInfo(dest, date)
            file.compress_type = zipfile.ZIP_STORED if dest.endswith(".apk") else zipfile.ZIP_DEFLATED
            target.writestr(file, payload)
            signatures[dest] = hashlib.sha256(payload).hexdigest()

        with zipfile.ZipFile(tmp, "w") as target:
            for dest, path in entries.items():
                add(dest, path.read_bytes())
            for name in sorted(names):
                add("Windows-x64/" + name, player.read(name))
            add("LIRE-AVANT-DE-JOUER.txt", intro.replace("\n", "\r\n").encode("utf-8-sig"))
            add("SHA256.txt", "".join(f"{h}  {n}\n" for n, h in sorted(signatures.items())).encode())
        with zipfile.ZipFile(tmp) as check:
            ensure({n: hashlib.sha256(check.read(n)).hexdigest() for n in check.namelist()} == signatures,
                   "Archive incomplète")
        ensure(not kit.exists() or digest(tmp) == digest(kit), "Même nom, contenu différent. Vérifie la révision")
        tmp.replace(kit)
        print(kit, kit.stat().st_size, digest(kit))


def verify(filename, url, *, record=False):
    ensure(re.fullmatch(r"CannibalCafe-Noestein-[A-Za-z0-9.-]+\.zip", filename), "Archive attendue dans Builds")
    ensure(re.fullmatch(r"https://sylvian42\.com/ddl/[A-Za-z0-9_-]+/", url), "Utilise la page publique du partage")
    archive = OUT / filename
    expected = digest(archive)
    client = http.client.HTTPSConnection("sylvian42.com", timeout=90)
    try:
        # Use the same public download as the recipient, with no login cookies or redirects.
        client.request("GET", url.removeprefix("https://sylvian42.com") + "?dl=1")
        response = client.getresponse()
        ensure(response.status == 200, f"HTTP {response.status}")
        sha = hashlib.sha256()
        size = 0
        while block := response.read(1024 * 1024):
            size += len(block)
            ensure(size <= archive.stat().st_size, "Téléchargement trop volumineux")
            sha.update(block)
    finally:
        client.close()
    ensure(sha.hexdigest() == expected and size == archive.stat().st_size, "Copie distante différente")
    result = f"{url}\n{filename}\nSHA-256  {expected}\n"
    if record:
        LINK.write_text(result, encoding="utf-8")
    print(result, end="")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="action", required=True)
    pack = sub.add_parser("pack")
    pack.add_argument("version")
    pack.add_argument("revision")
    pack.add_argument("--gallery", action="store_true")
    check = sub.add_parser("verify")
    check.add_argument("filename")
    check.add_argument("url")
    check.add_argument("--record", action="store_true")
    args = parser.parse_args()
    if args.action == "pack":
        build(args.version, args.revision, args.gallery)
    else:
        verify(args.filename, args.url, record=args.record)


if __name__ == "__main__":
    main()
