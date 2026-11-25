#!/usr/bin/env python3
"""Lance, arrête et relance les services listés dans services.json.

Usage : python services.py <commande>
Lancez "python services.py help" pour connaître les commandes disponibles.
"""

import json
import os
import signal
import subprocess
import sys
import threading
import time
from pathlib import Path

BASE_DIR = Path(__file__).resolve().parent
SERVICES_FILE = BASE_DIR / "services.json"
STATE_FILE = BASE_DIR / ".services_state.json"  # PID des services lancés (utilisé par "stop")

IS_WINDOWS = os.name == "nt"

if IS_WINDOWS:
    os.system("")  # active les codes couleur ANSI dans la console Windows
    POPEN_FLAGS = {"creationflags": subprocess.CREATE_NEW_PROCESS_GROUP}
else:
    POPEN_FLAGS = {"start_new_session": True}

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(errors="replace")

# Palette ANSI 256 couleurs, choisie pour que les teintes soient bien distinctes les unes des autres.
# Si le nombre de services dépasse la taille de la palette, les couleurs se répètent (ajoutez-en au besoin).
COLORS = [f"\033[38;5;{n}m" for n in (
    45,   # cyan
    214,  # orange
    78,   # vert
    170,  # rose
    75,   # bleu clair
    220,  # jaune
    141,  # violet
    203,  # rouge saumon
    118,  # vert citron
    37,   # turquoise foncé
    180,  # beige
    105,  # indigo
)]
RESET = "\033[0m"


class CommandError(Exception):
    """Erreur d'utilisation du script (commande inconnue, fichier manquant, ...)."""


# --------------------------------------------------------------------------- #
# Dispatcher de commandes
# --------------------------------------------------------------------------- #

COMMANDS = {}


def command(name):
    """Décorateur : enregistre la fonction sous le nom de commande donné."""
    def decorator(func):
        COMMANDS[name] = func
        return func
    return decorator


def run_command(name):
    """Lance la fonction associée au nom de commande, ou lève une erreur si elle n'existe pas."""
    func = COMMANDS.get(name)
    if func is None:
        raise CommandError(
            f'Unknown command: "{name}". '
            'Run the "help" command to see the available commands.'
        )
    func()


# --------------------------------------------------------------------------- #
# Utilitaires
# --------------------------------------------------------------------------- #

def load_services():
    """Lit services.json (dossier des releases + liste des .exe relatifs à ce dossier) et renvoie les chemins absolus."""
    if not SERVICES_FILE.exists():
        raise CommandError(f"File not found: {SERVICES_FILE}")

    try:
        config = json.loads(SERVICES_FILE.read_text(encoding="utf-8"))
    except json.JSONDecodeError as ex:
        raise CommandError(f"{SERVICES_FILE.name} is not valid JSON: {ex}") from ex

    if not isinstance(config, dict):
        raise CommandError(f'{SERVICES_FILE.name} must be an object with "releaseDirectory" and "services".')

    release_directory = config.get("releaseDirectory")
    services = config.get("services")

    if not isinstance(release_directory, str) or not release_directory.strip():
        raise CommandError(f'{SERVICES_FILE.name} must contain a "releaseDirectory" (string).')
    if not isinstance(services, list) or not services or not all(isinstance(p, str) for p in services):
        raise CommandError(f'{SERVICES_FILE.name} must contain a non-empty "services" list of paths (strings).')

    # Le dossier des releases est résolu par rapport au dossier du script,
    # puis chaque service par rapport au dossier des releases.
    release_path = (BASE_DIR / release_directory).resolve()
    if not release_path.is_dir():
        raise CommandError(f"Release directory not found: {release_path}")

    paths = [(release_path / p).resolve() for p in services]
    missing = [str(p) for p in paths if not p.is_file()]
    if missing:
        raise CommandError("Executables not found:\n  " + "\n  ".join(missing))
    return paths


def kill_process_tree(pid):
    """Arrête le processus et tous ses enfants."""
    if IS_WINDOWS:
        subprocess.run(["taskkill", "/PID", str(pid), "/T", "/F"], capture_output=True)
    else:
        try:
            os.killpg(pid, signal.SIGTERM)  # start_new_session => pgid == pid
        except ProcessLookupError:
            pass


def stream_output(name, process, prefix, lock):
    """Affiche chaque ligne du service dans la console, préfixée par son nom."""
    for line in process.stdout:
        with lock:
            print(f"{prefix} {line.rstrip()}", flush=True)
    code = process.wait()
    with lock:
        print(f"{prefix} stopped (code {code})", flush=True)


# --------------------------------------------------------------------------- #
# Commandes
# --------------------------------------------------------------------------- #

@command("start")
def start():
    """Starts the services in the order of services.json and displays their logs (Ctrl+C to stop everything)."""
    if STATE_FILE.exists():
        raise CommandError('Services seem to be already running. Run "stop" (or "restart") first.')

    paths = load_services()
    width = max(len(p.stem) for p in paths)
    colorize = sys.stdout.isatty()
    lock = threading.Lock()

    processes = []  # (nom, Popen)
    threads = []
    try:
        for index, path in enumerate(paths):
            name = path.stem
            color = COLORS[index % len(COLORS)] if colorize else ""
            reset = RESET if colorize else ""
            prefix = f"{color}[{name:<{width}}]{reset}"
            try:
                process = subprocess.Popen(
                    [str(path)],
                    cwd=path.parent,  # pour que appsettings.json soit trouvé
                    stdout=subprocess.PIPE,
                    stderr=subprocess.STDOUT,
                    text=True,
                    encoding="utf-8",
                    errors="replace",
                    bufsize=1,
                    **POPEN_FLAGS,
                )
            except OSError as ex:
                raise CommandError(f"Unable to start {path}: {ex}") from ex

            processes.append((name, process))
            thread = threading.Thread(target=stream_output, args=(name, process, prefix, lock), daemon=True)
            thread.start()
            threads.append(thread)
            print(f"{prefix} started (pid {process.pid})", flush=True)

            # Écrit après chaque lancement pour que "stop" puisse tout fermer en cas d'échec.
            STATE_FILE.write_text(json.dumps({
                "owner": os.getpid(),
                "services": [{"name": n, "pid": p.pid} for n, p in processes],
            }, indent=2), encoding="utf-8")

        # Reste au premier plan tant qu'un service tourne (join avec timeout : Ctrl+C reste possible).
        while any(t.is_alive() for t in threads):
            for t in threads:
                t.join(timeout=0.5)
    except KeyboardInterrupt:
        print("\nStopping services...")
    finally:
        for name, process in reversed(processes):
            if process.poll() is None:
                kill_process_tree(process.pid)
        # Ne supprime l'état que s'il nous appartient (cas d'un "restart" lancé depuis un autre terminal).
        if STATE_FILE.exists():
            try:
                state = json.loads(STATE_FILE.read_text(encoding="utf-8"))
                if state.get("owner") == os.getpid():
                    STATE_FILE.unlink()
            except (json.JSONDecodeError, OSError):
                pass


@command("stop")
def stop():
    """Stops all the services started by "start" (from any terminal)."""
    if not STATE_FILE.exists():
        print("[stop] No services running.")
        return

    state = json.loads(STATE_FILE.read_text(encoding="utf-8"))
    for service in reversed(state["services"]):  # ordre inverse du lancement
        kill_process_tree(service["pid"])
        print(f"[stop] {service['name']} (pid {service['pid']})")

    STATE_FILE.unlink(missing_ok=True)


@command("restart")
def restart():
    """Restarts all the services (stop then start)."""
    stop()
    time.sleep(1)  # laisse le temps aux ports d'être libérés
    start()


@command("help")
def help_():
    """Displays the available commands."""
    print("Usage: python services.py <command>\n")
    print("Available commands:")
    for name, func in COMMANDS.items():
        print(f"  {name:<10}{func.__doc__}")


# --------------------------------------------------------------------------- #
# Point d'entrée
# --------------------------------------------------------------------------- #

def main(argv):
    if len(argv) != 2:
        raise CommandError(
            "Exactly one command is expected as argument. "
            'Run the "help" command to see the available commands.'
        )
    run_command(argv[1])


if __name__ == "__main__":
    try:
        main(sys.argv)
    except CommandError as error:
        print(f"Error: {error}", file=sys.stderr)
        sys.exit(1)