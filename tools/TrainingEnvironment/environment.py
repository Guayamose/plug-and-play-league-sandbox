"""Thin API over EnvironmentWorker's JSONL protocol; one process per reset."""
from collections.abc import Sequence
import hashlib
import importlib.util
import json
import math
import pathlib
import shutil
import socket
import subprocess
import tempfile


DEFAULT_EPISODE_MAX_MS = 60 * 60 * 1000
CLIENT_IDS = list(range(10))
SUPPORTED_CHAMPIONS = frozenset((
    "Garen", "Malphite", "Darius", "Amumu", "Warwick", "XinZhao", "Annie",
    "Brand", "Veigar", "Ezreal", "Ashe", "Tristana", "Leona", "Janna", "Blitzcrank",
))
DEFAULT_BLUE = ("Garen", "Amumu", "Annie", "Ashe", "Leona")
DEFAULT_PURPLE = ("Malphite", "Warwick", "Brand", "Ezreal", "Janna")
REPOSITORY = pathlib.Path(__file__).resolve().parents[2]
_spec = importlib.util.spec_from_file_location(
    "_training_environment_worker_client", REPOSITORY / "tools/EnvironmentWorker/client.py")
_module = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(_module)
WorkerClient = _module.WorkerClient


def _sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def _read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def _executable(value, name):
    found = shutil.which(str(value) if value is not None else name)
    if not found:
        raise FileNotFoundError(f"{name} executable not found; supply its explicit path")
    return found


def _finite_number(value, name, minimum, maximum):
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise ValueError(f"{name} must be a finite number")
    if not minimum <= value <= maximum or not math.isfinite(value):
        raise ValueError(f"{name} must be finite and in {minimum}..{maximum}")
    return value


def _content_identity(value):
    """Compare only the canonical identity, preserving optional evidence fields."""
    if not isinstance(value, dict):
        raise ValueError("Runtime requires a pinned Content identity")
    fingerprint = value.get("fingerprintSha256")
    if (value.get("kind") != "content-path-sha256-v1"
            or type(value.get("fileCount")) is not int or value["fileCount"] < 1
            or not isinstance(fingerprint, str) or len(fingerprint) != 64
            or any(character not in "0123456789abcdef" for character in fingerprint)):
        raise ValueError("Runtime requires a pinned Content identity")
    return {key: value[key] for key in ("kind", "fingerprintSha256", "fileCount")}


def _expand_units(response):
    """Rebuild independent mutable actor views from a response-local unit table."""
    table = response.pop("unitTableV1", None)
    if not isinstance(table, list):
        raise RuntimeError("Missing indexed unit table")
    # The table is private to this function. Transfer each original row
    # to its first owner and only clone it for additional actor views.
    assigned = bytearray(len(table))
    for view in response["observations"]:
        rows = []
        for index in view["visibleUnits"]:
            if type(index) is not int or not 0 <= index < len(table):
                raise RuntimeError("Invalid visible unit index")
            if not assigned[index]:
                assigned[index] = 1
                rows.append(table[index])
                continue
            # The worker has already applied each player's sight and cast
            # redaction. Avoid passing table indices or shared mutable state to
            # a controller. These are all nested fields in unit schema v1.
            row = table[index].copy()
            row["position"] = row["position"].copy()
            row["direction"] = row["direction"].copy()
            row["shields"] = row["shields"].copy()
            row["buffs"] = [buff.copy() for buff in row["buffs"]] if row["buffs"] else []
            if row["cast"] is not None:
                row["cast"] = row["cast"].copy()
            rows.append(row)
        view["visibleUnits"] = rows


class LocalEnvironment:
    """Selected independent actor views, native actions and separate terminal flags.

    Runtime/catalog hashes are checked before each launch. reset() reaps the
    previous owned process, writes a new legal 5v5 profile in a unique directory,
    launches a new worker, validates its ready metadata and sends init + start.
    No process is spawned by construction. Methods are synchronous, single-owner
    and not thread-safe. See README.md for action and response contracts.

    trace_mode="full" preserves the worker's command/response trace. "actions"
    records only ordered step inputs in buffered actions.jsonl; replay them after
    reset() with the launch.json seed/rosters/profile. Rejected worker requests
    are included. "none" keeps episode metadata and logs without step tracing.
    Action traces are flushed when the episode closes or fails.
    observer_ids selects a nonempty ordered subset of actor views (default all
    ten); the episode still contains the complete legal 5v5 roster.
    """

    def __init__(self, *, runtime_dir, dotnet=None, pwsh=None, run_root=None,
                 repository_path=None, episode_max_ms=DEFAULT_EPISODE_MAX_MS,
                 timeout=45, port=None, trace_mode="full", observer_ids=None, decoder="stdlib"):
        _module.response_loader(decoder)
        self.decoder = decoder
        if trace_mode not in ("full", "actions", "none"):
            raise ValueError("trace_mode must be 'full', 'actions' or 'none'")
        self.trace_mode = trace_mode
        self._action_trace = None
        if observer_ids is not None and not isinstance(observer_ids, Sequence):
            raise ValueError("observer_ids must be a nonempty ordered sequence of unique integers in 0..9")
        observers = list(CLIENT_IDS if observer_ids is None else observer_ids)
        if (not observers or any(type(value) is not int or not 0 <= value <= 9 for value in observers)
                or len(set(observers)) != len(observers)):
            raise ValueError("observer_ids must be a nonempty ordered sequence of unique integers in 0..9")
        self.observer_ids = observers
        self.episode_max_ms = _finite_number(episode_max_ms, "episode_max_ms", 50, 7200000)
        if self.episode_max_ms % 50:
            raise ValueError("episode_max_ms must be an integer number of 50ms ticks")
        self.timeout = _finite_number(timeout, "timeout", 0.001, 3600)
        if port is not None and (isinstance(port, bool) or not isinstance(port, int) or not 1 <= port <= 65535):
            raise ValueError("port must be an integer in 1..65535")
        self.port = port
        self.runtime_dir = pathlib.Path(runtime_dir).resolve()
        self.repository_path = pathlib.Path(repository_path or REPOSITORY).resolve()
        self.run_root = pathlib.Path(run_root or self.repository_path / "artifacts/training-runs").resolve()
        self.dotnet = _executable(dotnet, "dotnet")
        self.pwsh = _executable(pwsh, "pwsh")
        self._worker = None
        self.last_closed_pid = None
        self.last_returncode = None
        self.run_directory = None
        self.ready = None
        self._validate_runtime()

    @property
    def pid(self):
        """Current owned process ID, or None after close/failure."""
        return self._worker.process.pid if self._worker is not None else None

    def _runtime_file(self, value):
        if not isinstance(value, str) or not value or pathlib.Path(value).anchor:
            raise ValueError("Runtime manifest file paths must be relative to runtime_dir")
        resolved = (self.runtime_dir / value).resolve()
        if not resolved.is_relative_to(self.runtime_dir):
            raise ValueError("Runtime manifest path escapes runtime_dir")
        if not resolved.is_file():
            raise FileNotFoundError(resolved)
        return resolved

    def _validate_inventory(self, manifest, required_paths):
        entries = manifest.get("files")
        if not isinstance(entries, list) or not entries:
            raise ValueError("Runtime manifest requires a nonempty files inventory")
        seen = set()
        for entry in entries:
            if not isinstance(entry, dict):
                raise ValueError("Runtime files inventory entries must be objects")
            path = self._runtime_file(entry.get("path"))
            if path in seen:
                raise ValueError(f"Duplicate runtime inventory path: {entry['path']}")
            seen.add(path)
            expected_size = entry.get("sizeBytes")
            if type(expected_size) is not int or expected_size < 0 or path.stat().st_size != expected_size:
                raise ValueError(f"Runtime file size mismatch: {entry['path']}")
            expected_hash = entry.get("sha256")
            if (not isinstance(expected_hash, str) or len(expected_hash) != 64
                    or _sha256(path) != expected_hash.lower()):
                raise ValueError(f"Runtime file SHA256 mismatch: {entry['path']}")
        if not set(required_paths).issubset(seen):
            raise ValueError("Runtime files inventory must include worker, engine and catalog")
        # Match the builder's explicit inventory scope. Additional runtime files
        # (including an omitted dependency) must not silently escape hash checks.
        actual = {path.resolve() for path in self.runtime_dir.rglob("*")
                  if path.is_file() and path.suffix.lower() != ".pdb"
                  and path != self.runtime_dir / "runtime-manifest.json"}
        if actual != {path for path in seen if path.suffix.lower() != ".pdb"}:
            raise ValueError("Runtime files inventory differs from the runtime directory")

    def _validate_runtime(self):
        manifest = _read_json(self.runtime_dir / "runtime-manifest.json")
        if manifest.get("schemaVersion") != 1:
            raise ValueError("Runtime manifest schemaVersion must be 1")
        worker = self._runtime_file(manifest.get("workerFile"))
        catalog_path = self._runtime_file(manifest.get("catalogFile"))
        engine = self._runtime_file(manifest.get("engineFile", "GameServerLib.dll"))
        for name, path in (("worker", worker), ("catalog", catalog_path), ("engine", engine)):
            expected = manifest.get(name + "Sha256")
            if not isinstance(expected, str) or len(expected) != 64 or _sha256(path) != expected.lower():
                raise ValueError(f"Runtime {name} SHA256 mismatch")
        self._validate_inventory(manifest, (worker, catalog_path, engine))
        identity = _content_identity(manifest.get("contentIdentity"))
        catalog = _read_json(catalog_path)
        policy = catalog.get("policy", {})
        ids = catalog.get("itemIds", [])
        champions = {champion for build in catalog.get("championBuilds", []) for champion in build.get("champions", [])}
        validation = catalog.get("validation", {})
        if (catalog.get("schemaVersion") != 1 or catalog.get("status") != "accepted"
                or catalog.get("revision", 0) < 2 or catalog.get("patch") != "4.20.1"
                or catalog.get("mapId") != 11 or len(ids) != 74 or len(set(ids)) != 74
                or champions != SUPPORTED_CHAMPIONS
                or policy.get("requireInventoryConstraints") is not True
                or policy.get("inventoryConstraintContract") != "map11-shop-4.20-v1"
                or policy.get("onUnsupportedItem") != "reject" or policy.get("errorCode") != "unsupported_item"
                or validation.get("engineSha256", "").lower() != manifest["engineSha256"].lower()
                or _content_identity(validation.get("contentIdentity")) != identity):
            raise ValueError("Runtime requires the accepted strict 15-champion/74-item revision2 catalog")
        self.manifest, self.catalog = manifest, catalog
        self.worker_path, self.catalog_path = worker, catalog_path

    @staticmethod
    def _roster(value, default):
        roster = list(default if value is None else value)
        if len(roster) != 5 or any(champion not in SUPPORTED_CHAMPIONS for champion in roster):
            raise ValueError("Each roster must contain five names from the supported 15 champions")
        return roster

    def _generate_profile(self, blue, purple):
        # -File cannot pass native string[] parameters portably. This small
        # wrapper reads JSON, then invokes the existing script with real arrays.
        inputs = dict(script=str(self.repository_path / "tools/EnvironmentProfiles/New-LocalProfile.ps1"),
                      repository=str(self.repository_path), output=str(self.run_directory / "effective-gameinfo.json"),
                      blue=blue, purple=purple)
        parameters = self.run_directory / "profile-input.json"
        parameters.write_text(json.dumps(inputs, indent=2), encoding="utf-8")
        wrapper = self.run_directory / "create-profile.ps1"
        wrapper.write_text(
            "param([Parameter(Mandatory)][string]$ParametersPath)\n"
            "$ErrorActionPreference='Stop'\n"
            "$p=Get-Content -LiteralPath $ParametersPath -Raw|ConvertFrom-Json\n"
            "& $p.script -RepositoryPath $p.repository -OutputPath $p.output "
            "-BlueRoster @($p.blue) -PurpleRoster @($p.purple)\n", encoding="utf-8")
        result = subprocess.run([self.pwsh, "-NoProfile", "-NonInteractive", "-File", str(wrapper),
                                 "-ParametersPath", str(parameters)], cwd=self.repository_path,
                                capture_output=True, text=True, encoding="utf-8", timeout=self.timeout)
        (self.run_directory / "profile.stdout.log").write_text(result.stdout, encoding="utf-8")
        (self.run_directory / "profile.stderr.log").write_text(result.stderr, encoding="utf-8")
        if result.returncode:
            raise RuntimeError(f"Legal profile generation failed: {result.stderr.strip()}")
        return pathlib.Path(inputs["output"])

    def reset(self, seed=420, blue_roster=None, purple_roster=None):
        """Reap the preceding worker and start a fresh legal 5v5 episode."""
        if isinstance(seed, bool) or not isinstance(seed, int) or not -(2**31) <= seed < 2**31:
            raise ValueError("seed must be a signed 32-bit integer")
        blue, purple = self._roster(blue_roster, DEFAULT_BLUE), self._roster(purple_roster, DEFAULT_PURPLE)
        self.close()
        self.ready = None
        self._validate_runtime()
        self.run_root.mkdir(parents=True, exist_ok=True)
        self.run_directory = pathlib.Path(tempfile.mkdtemp(prefix=f"episode-{seed}-", dir=self.run_root))
        config = self._generate_profile(blue, purple)
        pinned_catalog = self.run_directory / "item-catalog.json"
        shutil.copyfile(self.catalog_path, pinned_catalog)
        if self.port is None:
            # The worker requires a UDP port. The brief close/bind race is handled
            # by its real startup validation, never by claiming ownership of peers.
            with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as probe:
                probe.bind(("127.0.0.1", 0))
                port = probe.getsockname()[1]
        else:
            port = self.port
        launch = dict(schemaVersion=1, seed=seed, port=port, fixedStepMs=50,
                      episodeMaxMs=self.episode_max_ms, runtimeDir=str(self.runtime_dir),
                      runtimeManifest=self.manifest, profileSha256=_sha256(config))
        trace_path = self.run_directory / "commands-responses.jsonl" if self.trace_mode == "full" else None
        actions_path = self.run_directory / "actions.jsonl" if self.trace_mode == "actions" else None
        log_path = self.run_directory / "worker.stderr.log"
        launch.update(traceMode=self.trace_mode, observerIds=self.observer_ids, decoder=self.decoder,
                      tracePath=str(trace_path) if trace_path is not None else None,
                      actionsPath=str(actions_path) if actions_path is not None else None,
                      workerLogPath=str(log_path),
                      profileStdoutPath=str(self.run_directory / "profile.stdout.log"),
                      profileStderrPath=str(self.run_directory / "profile.stderr.log"))
        (self.run_directory / "launch.json").write_text(json.dumps(launch, indent=2), encoding="utf-8")
        try:
            if actions_path is not None:
                self._action_trace = actions_path.open("w", encoding="utf-8", buffering=65536)
            self._worker = WorkerClient(
                self.dotnet, self.worker_path, config, seed=seed, port=port,
                fixed_step_ms=50, episode_max_ms=self.episode_max_ms, timeout=self.timeout,
                log_path=log_path, trace_path=trace_path, item_catalog=pinned_catalog, decoder=self.decoder)
            self.ready = self._worker.ready
            self._validate_ready(blue + purple)
            initialized = self._request("init")
            if initialized["type"] != "initialized" or initialized["invalid"]:
                raise RuntimeError(f"Worker init failed: {initialized}")
            started = self._request("start")
            if started["type"] != "started" or started["invalid"]:
                raise RuntimeError(f"Worker start failed: {started}")
            return started
        except BaseException:
            self._dispose(graceful=False)
            raise

    def _validate_ready(self, champions):
        ready = self.ready
        metadata = ready.get("itemCatalog") or {}
        roster = ready.get("roster", [])
        if (ready.get("protocol") != 1 or ready.get("status", {}).get("invalid") is not False
                or ready.get("status", {}).get("isInitialized") is not True
                or metadata.get("runtimeIdentityVerified") is not True
                or metadata.get("sha256", "").lower() != self.manifest["catalogSha256"].lower()
                or metadata.get("engineSha256", "").lower() != self.manifest["engineSha256"].lower()
                or _content_identity(metadata.get("contentIdentity")) != _content_identity(self.manifest["contentIdentity"])
                or metadata.get("membershipEnforced") is not True
                or metadata.get("constraintsEnforced") is not True
                or metadata.get("inventoryConstraintContract") != "map11-shop-4.20-v1"
                or metadata.get("constraintEnforcementOwner") != "engine_shop"
                or sorted(metadata.get("itemIds", [])) != sorted(self.catalog["itemIds"])
                or [p.get("clientId") for p in roster] != CLIENT_IDS
                or [p.get("champion") for p in roster] != champions
                or [p.get("team") for p in roster] != [100] * 5 + [200] * 5
                or ready.get("fixedStepMs") != 50 or ready.get("episodeMaxMs") != self.episode_max_ms):
            raise RuntimeError("Worker ready handshake differs from the pinned strict runtime/5v5 contract")

    def _request(self, operation, **fields):
        if self._worker is None:
            raise RuntimeError("No live episode; call reset() first")
        try:
            if operation == "step" and self._action_trace is not None:
                # Write before dispatch so worker rejections and transport errors
                # retain the attempted input. Line order is the replay order;
                # observations/responses are deliberately never serialized here.
                self._action_trace.write(json.dumps(
                    dict(op=operation, actions=fields["actions"], ticks=fields["ticks"]),
                    allow_nan=False, separators=(",", ":")) + "\n")
            # Retain the original diagnostic wire format for full traces, old
            # workers and single observers. No cross-frame state is required.
            indexed = (self.trace_mode != "full" and len(self.observer_ids) > 1
                       and self.ready.get("capabilities", {}).get("indexedUnitsV1") is True)
            if indexed:
                fields["unitEncoding"] = "index-v1"
            response = self._worker.request(operation, clientIds=self.observer_ids, **fields)
            if indexed and "observations" in response:
                _expand_units(response)
            status = response["status"]
            for flag in ("terminated", "truncated", "invalid"):
                if type(status.get(flag)) is not bool:
                    raise RuntimeError(f"Malformed worker status: {flag}")
                response[flag] = status[flag]
            if response.get("type") != "error" and not response["invalid"]:
                views = response.get("observations", [])
                if [view.get("clientId") for view in views] != self.observer_ids:
                    raise RuntimeError("Worker failed to return the requested ordered independent actor views")
            return response
        except BaseException:
            self._dispose(graceful=False)
            raise

    def step(self, actions=(), ticks=1):
        """Dispatch native actions and advance 1..200 fixed 50ms ticks.

        A worker rejection is returned with its original type/code/status. It is
        not converted into termination, truncation or an invalid episode.
        """
        if isinstance(ticks, bool) or not isinstance(ticks, int) or not 1 <= ticks <= 200:
            raise ValueError("ticks must be an integer in 1..200")
        actions = list(actions)
        json.dumps(actions, allow_nan=False)  # Reject NaN/Inf before JSONL writes.
        return self._request("step", actions=actions, ticks=ticks)

    def observe(self):
        """Read the selected actor-specific views without advancing the simulation."""
        return self._request("observe")

    def _dispose(self, *, graceful):
        worker, self._worker = self._worker, None
        try:
            if worker is None:
                return
            try:
                if graceful:
                    worker.close()
            finally:
                worker.kill()  # Kill/reap only the subprocess owned by this instance.
                self.last_closed_pid = worker.process.pid
                self.last_returncode = worker.process.returncode
                for stream in (worker.process.stdin, worker.process.stdout):
                    if stream is not None:
                        stream.close()
                worker.reader.join(timeout=1)
        finally:
            trace, self._action_trace = self._action_trace, None
            if trace is not None:
                trace.close()  # Flush buffered actions even when worker cleanup fails.

    def close(self):
        """Idempotently close/reap this instance's worker; retain episode files."""
        self._dispose(graceful=True)

    def __enter__(self):
        return self

    def __exit__(self, exc_type, *_):
        if exc_type is None:
            self.close()
        else:
            self._dispose(graceful=False)
