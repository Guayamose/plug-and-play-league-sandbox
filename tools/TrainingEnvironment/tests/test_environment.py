"""Standard-library contract tests, including actual subprocess isolation/reaping.

The child is a protocol stand-in, not evidence of engine/content correctness.
Actual runtime validation is performed separately by TrainingValidation.
"""
import hashlib
import json
import pathlib
import sys
import tempfile
import unittest
from unittest import mock

from tools.TrainingEnvironment import DEFAULT_EPISODE_MAX_MS, LocalEnvironment
from tools.TrainingEnvironment.environment import SUPPORTED_CHAMPIONS


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def generate_test_profile(env, blue, purple):
    path = env.run_directory / "effective-gameinfo.json"
    path.write_text(json.dumps(dict(champions=blue + purple, behavior=getattr(env, "test_behavior", None))))
    return path


class LocalEnvironmentTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = pathlib.Path(self.temporary.name)
        self.runtime = self.root / "runtime"
        self.runtime.mkdir()
        self.worker = self.runtime / "EnvironmentWorker.dll"
        self.worker.write_bytes(pathlib.Path(__file__).with_name("fake_worker.py").read_bytes())
        self.engine = self.runtime / "GameServerLib.dll"
        self.engine.write_bytes(b"not an engine; ownership test fixture only")
        self.dependency = self.runtime / "GameServerCore.dll"
        self.dependency.write_bytes(b"dependency fixture")
        self.runtime_config = self.runtime / "EnvironmentWorker.runtimeconfig.json"
        self.runtime_config.write_text('{"runtimeOptions":{"tfm":"net6.0"}}')
        identity = dict(kind="content-path-sha256-v1", fingerprintSha256="a" * 64, fileCount=1)
        catalog = dict(schemaVersion=1, status="accepted", revision=2, patch="4.20.1", mapId=11,
                       itemIds=list(range(1000, 1074)), championBuilds=[dict(champions=sorted(SUPPORTED_CHAMPIONS))],
                       policy=dict(requireInventoryConstraints=True, inventoryConstraintContract="map11-shop-4.20-v1",
                                   onUnsupportedItem="reject", errorCode="unsupported_item"),
                       validation=dict(engineSha256=digest(self.engine), contentIdentity=identity))
        self.catalog_path = self.runtime / "supported-catalog-420.json"
        self.catalog_path.write_text(json.dumps(catalog))
        self.manifest_path = self.runtime / "runtime-manifest.json"
        self.manifest = dict(schemaVersion=1, workerFile=self.worker.name, catalogFile=self.catalog_path.name,
                             workerSha256=digest(self.worker), engineSha256=digest(self.engine),
                             catalogSha256=digest(self.catalog_path), contentIdentity=identity)
        self.write_manifest()
        self.profile_patch = mock.patch.object(LocalEnvironment, "_generate_profile", generate_test_profile)
        self.profile_patch.start()
        self.addCleanup(self.profile_patch.stop)

    def write_manifest(self, refresh_files=True):
        if refresh_files:
            self.manifest["files"] = [dict(path=path.relative_to(self.runtime).as_posix(),
                                          sha256=digest(path), sizeBytes=path.stat().st_size)
                                      for path in sorted(self.runtime.rglob("*"))
                                      if path.is_file() and path != self.manifest_path and path.suffix != ".pdb"]
        self.manifest_path.write_text(json.dumps(self.manifest))

    def environment(self, **kwargs):
        env = LocalEnvironment(runtime_dir=self.runtime, dotnet=sys.executable, pwsh=sys.executable,
                               run_root=self.root / "runs", **kwargs)
        self.addCleanup(env.close)
        return env

    def test_default_is_explicit_sixty_minutes_and_does_not_spawn(self):
        env = self.environment()
        self.assertEqual(DEFAULT_EPISODE_MAX_MS, 3600000)
        self.assertEqual(env.episode_max_ms, 3600000)
        self.assertIsNone(env.pid)
        self.assertFalse((self.root / "runs").exists())

    def test_two_resets_have_distinct_processes_and_run_directories(self):
        env = self.environment()
        first = env.reset(seed=123)
        process1, dir1 = env._worker.process, env.run_directory
        self.assertTrue(first["status"]["started"])
        env.reset(seed=123)
        process2, dir2 = env._worker.process, env.run_directory
        self.assertNotEqual(process1.pid, process2.pid)
        self.assertNotEqual(dir1, dir2)
        self.assertEqual(process1.poll(), 0)
        self.assertEqual(env.last_closed_pid, process1.pid)
        self.assertEqual(first["observations"], env.observe()["observations"])
        env.close()
        self.assertEqual(process2.poll(), 0)
        self.assertEqual(env.last_returncode, 0)
        self.assertIsNone(env.pid)
        env.close()

    def test_independent_ownership_closing_one_preserves_other(self):
        left, right = self.environment(), self.environment()
        left.reset()
        right.reset()
        left_process, right_process = left._worker.process, right._worker.process
        left.step([], ticks=3)
        self.assertEqual(right.observe()["status"]["gameTimeMs"], 0)
        left.close()
        self.assertEqual(left_process.poll(), 0)
        self.assertIsNone(right_process.poll())
        self.assertEqual(right.step([], ticks=2)["status"]["gameTimeMs"], 100)

    def test_distinct_actor_views_and_three_separate_flags(self):
        env = self.environment(episode_max_ms=100)
        response = env.reset()
        self.assertEqual([v["clientId"] for v in response["observations"]], list(range(10)))
        response["observations"][0]["self"]["clientId"] = 999
        self.assertEqual(response["observations"][1]["self"]["clientId"], 1)
        rejected = env.step([dict(clientId=0, type="reject")])
        self.assertEqual(rejected["code"], "invalid_request")
        self.assertFalse(rejected["terminated"] or rejected["truncated"] or rejected["invalid"])
        result = env.step([], ticks=2)
        self.assertTrue(result["truncated"])
        self.assertFalse(result["terminated"] or result["invalid"])
        self.assertNotIn("reward", result)

    def test_catalog_is_mandatory(self):
        self.catalog_path.unlink()
        with self.assertRaises(FileNotFoundError):
            self.environment()

    def test_hash_mismatch_fails_before_launch(self):
        for path in (self.worker, self.engine, self.catalog_path):
            with self.subTest(path=path.name):
                original = path.read_bytes()
                path.write_bytes(original + b" ")
                with self.assertRaisesRegex(ValueError, "SHA256 mismatch"):
                    self.environment()
                path.write_bytes(original)

    def test_catalog_must_enforce_strict_inventory_and_74_items(self):
        catalog = json.loads(self.catalog_path.read_text())
        for change in (lambda c: c["itemIds"].pop(), lambda c: c["policy"].update(requireInventoryConstraints=False)):
            candidate = json.loads(json.dumps(catalog))
            change(candidate)
            self.catalog_path.write_text(json.dumps(candidate))
            self.manifest["catalogSha256"] = digest(self.catalog_path)
            self.write_manifest()
            with self.assertRaisesRegex(ValueError, "strict 15-champion/74-item"):
                self.environment()

    def test_manifest_paths_cannot_escape_runtime(self):
        self.manifest["workerFile"] = "../escape.dll"
        self.write_manifest()
        with self.assertRaisesRegex(ValueError, "escapes"):
            self.environment()

    def test_dependency_and_runtime_config_changes_fail_before_launch(self):
        for path in (self.dependency, self.runtime_config):
            with self.subTest(path=path.name):
                original = path.read_bytes()
                # Preserve length to establish that content hashes are checked.
                path.write_bytes(bytes((original[0] ^ 1,)) + original[1:])
                with self.assertRaisesRegex(ValueError, "SHA256 mismatch"):
                    self.environment()
                path.write_bytes(original)
        self.assertFalse((self.root / "runs").exists())

    def test_inventory_path_cannot_escape_runtime(self):
        outside = self.root / "outside.dll"
        outside.write_bytes(b"outside")
        self.manifest["files"].append(dict(path="../outside.dll", sha256=digest(outside), sizeBytes=outside.stat().st_size))
        self.write_manifest(refresh_files=False)
        with self.assertRaisesRegex(ValueError, "escapes"):
            self.environment()

    def test_inventory_paths_must_be_unique_after_resolution(self):
        entry = next(entry for entry in self.manifest["files"] if entry["path"] == self.dependency.name)
        self.manifest["files"].append(dict(entry, path="./" + entry["path"]))
        self.write_manifest(refresh_files=False)
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            self.environment()

    def test_inventory_size_is_checked_even_when_hash_matches(self):
        entry = next(entry for entry in self.manifest["files"] if entry["path"] == self.runtime_config.name)
        entry["sizeBytes"] += 1
        self.write_manifest(refresh_files=False)
        with self.assertRaisesRegex(ValueError, "size mismatch"):
            self.environment()

    def test_inventory_is_mandatory_and_cannot_omit_dependency(self):
        original = self.manifest["files"]
        for inventory in (None, [], [entry for entry in original if entry["path"] != self.dependency.name]):
            with self.subTest(inventory=inventory):
                self.manifest["files"] = inventory
                self.write_manifest(refresh_files=False)
                with self.assertRaisesRegex(ValueError, "inventory"):
                    self.environment()

    def test_added_runtime_dependency_is_rejected_but_pdb_is_outside_scope(self):
        (self.runtime / "symbols.pdb").write_bytes(b"unhashed symbols")
        self.environment()
        (self.runtime / "unlisted.dll").write_bytes(b"unlisted dependency")
        with self.assertRaisesRegex(ValueError, "inventory differs"):
            self.environment()

    def test_content_identity_preserves_optional_evidence_and_compares_canonical_fields(self):
        catalog = json.loads(self.catalog_path.read_text())
        catalog["validation"]["contentIdentity"].update(manifestPath="evidence.json", manifestSha256="b" * 64)
        self.catalog_path.write_text(json.dumps(catalog))
        self.manifest["catalogSha256"] = digest(self.catalog_path)
        self.write_manifest()
        env = self.environment()
        env.reset()
        self.assertEqual(env.catalog["validation"]["contentIdentity"]["manifestPath"], "evidence.json")
        env.close()
        for field, mismatch in (("kind", "other-contract"), ("fingerprintSha256", "c" * 64), ("fileCount", 2)):
            with self.subTest(field=field):
                original = self.manifest["contentIdentity"][field]
                self.manifest["contentIdentity"][field] = mismatch
                self.write_manifest()
                with self.assertRaises(ValueError):
                    self.environment()
                self.manifest["contentIdentity"][field] = original

    def test_manifest_identity_can_have_evidence_absent_from_catalog(self):
        self.manifest["contentIdentity"]["manifestPath"] = "preserved-evidence.json"
        self.write_manifest()
        env = self.environment()
        env.reset()
        self.assertEqual(env.manifest["contentIdentity"]["manifestPath"], "preserved-evidence.json")

    def test_reset_rechecks_hashes_after_reaping_owned_process(self):
        env = self.environment()
        env.reset()
        process = env._worker.process
        self.engine.write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "SHA256 mismatch"):
            env.reset()
        self.assertEqual(process.poll(), 0)
        self.assertIsNone(env.pid)

    def test_invalid_finite_episode_limits_fail_before_launch(self):
        for value in (float("nan"), float("inf"), -1, 0, 20, 51, 7200050, True):
            with self.subTest(value=value), self.assertRaises(ValueError):
                self.environment(episode_max_ms=value)
        for value in (float("nan"), float("inf"), 0, -1):
            with self.subTest(timeout=value), self.assertRaises(ValueError):
                self.environment(timeout=value)

    def test_ready_identity_failure_reaps_started_child(self):
        env = self.environment()
        env.test_behavior = "reject-ready"
        with self.assertRaisesRegex(RuntimeError, "ready handshake"):
            env.reset()
        self.assertIsNone(env.pid)
        self.assertIsNotNone(env.last_closed_pid)
        self.assertIsNotNone(env.last_returncode)

    def test_step_timeout_kills_and_reaps_only_owned_child(self):
        env = self.environment(timeout=0.4)
        env.test_behavior = "hang-step"
        env.reset()
        process = env._worker.process
        with self.assertRaises(TimeoutError):
            env.step([])
        self.assertIsNotNone(process.poll())
        self.assertIsNone(env.pid)
        self.assertEqual(env.last_closed_pid, process.pid)

    def test_close_timeout_also_reaps_and_remains_idempotent(self):
        env = self.environment(timeout=0.4)
        env.test_behavior = "hang-close"
        env.reset()
        process = env._worker.process
        with self.assertRaises(TimeoutError):
            env.close()
        self.assertIsNotNone(process.poll())
        self.assertEqual(env.last_closed_pid, process.pid)
        env.close()

    def test_nonfinite_actions_do_not_write_or_advance(self):
        env = self.environment()
        env.reset()
        with self.assertRaises(ValueError):
            env.step([dict(clientId=0, type="move", position=dict(x=float("nan"), y=0))])
        self.assertEqual(env.observe()["status"]["gameTimeMs"], 0)

    def test_context_exception_reaps_child(self):
        env = self.environment()
        with self.assertRaisesRegex(RuntimeError, "test body"):
            with env:
                env.reset()
                process = env._worker.process
                raise RuntimeError("test body")
        self.assertIsNotNone(process.poll())
        self.assertIsNone(env.pid)


if __name__ == "__main__":
    unittest.main()
