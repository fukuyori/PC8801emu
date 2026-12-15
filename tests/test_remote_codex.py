"""Transport and protocol tests with no SSH connections or private data."""

import copy
import importlib.util
import io
import json
import subprocess
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import Mock, patch


SPEC = importlib.util.spec_from_file_location("remote_codex", Path(__file__).parents[1] / "scripts" / "remote-codex.py")
REMOTE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(REMOTE)
REVISION = "a" * 40
HOST = "fuk@192.168.12.12"


def request():
    return {
        "protocol_version": 1, "request_id": "test-linux-001", "task_title": "環境確認",
        "target": {"os": "linux", "ssh": HOST, "workdir": "~/source/forth/PC8801emu"},
        "source_revision": REVISION,
        "permissions": {"mode": "verify", "write_paths": [], "shared_dir": "~/Dropbox/.agent"},
        "checks": [{"id": "os", "argv": ["uname", "-s"], "pass_when": "exit code is zero"}],
        "evidence_dir": "~/Dropbox/.agent/PC8801emu/test-linux-001",
    }


def inspection(revision=REVISION, status="", workdir="/home/fuk/source/forth/PC8801emu",
               shared_dir="/home/fuk/Dropbox/.agent"):
    return subprocess.CompletedProcess([], 0, "PC88_SOURCE_V2\n" + workdir + "\n" + shared_dir + "\n" + revision + "\n" + status, "")


def source_state():
    return {"workdir": "/home/fuk/source/forth/PC8801emu", "shared_dir": "/home/fuk/Dropbox/.agent",
            "revision": REVISION, "entries": []}


def result(data=None):
    data = request() if data is None else data
    value = REMOTE.make_report(data)
    value["status"] = "passed"
    value["source"].update(actual_revision=REVISION, changed_paths_before=[], changed_paths_after=[])
    value["checks"][0].update(status="passed", exit_code=0)
    return value


def execution(value=None, *, code=0, extra=None, complete=True):
    value = result() if value is None else value
    events = [
        {"type": "thread.started", "thread_id": "test-thread"},
        {"type": "item.completed", "item": {"type": "agent_message", "phase": "commentary", "text": "Checking"}},
        {"type": "item.completed", "item": {"type": "agent_message", "phase": "final_answer", "text": json.dumps(value)}},
    ]
    if extra:
        events.extend(extra)
    if complete:
        events.append({"type": "turn.completed"})
    return subprocess.CompletedProcess([], code, "\n".join(json.dumps(event) for event in events), "diagnostic")


class RemoteCodexTests(unittest.TestCase):
    def run_task(self, data=None, process=None, before=None, after=None):
        runner = Mock(side_effect=[inspection() if before is None else before,
                                   execution() if process is None else process,
                                   inspection() if after is None else after])
        report, stdout, stderr = REMOTE.run_request(request() if data is None else data, HOST,
                                                   "/home/fuk/.local/bin/codex", runner=runner)
        return report, runner, stdout, stderr

    def test_success_collects_final_json_and_checks_actual_revision(self):
        report, runner, stdout, stderr = self.run_task()
        self.assertEqual(report["status"], "passed")
        self.assertEqual(report["source"]["actual_revision"], REVISION)
        self.assertEqual(report["source"]["changed_paths_after"], [])
        self.assertEqual(runner.call_count, 3)
        self.assertIn("turn.completed", stdout)
        self.assertEqual(stderr, "diagnostic")

    def test_invocation_is_noninteractive_and_requests_only_assigned_work(self):
        _, runner, _, _ = self.run_task()
        args, kwargs = runner.call_args_list[1]
        command = args[0]
        self.assertEqual(command[0], "ssh")
        self.assertIn("StrictHostKeyChecking=yes", command)
        self.assertIn("--ephemeral --json --sandbox read-only", command[-1])
        self.assertIn('--add-dir /home/fuk/Dropbox/.agent', command[-1])
        self.assertIn(' -C /home/fuk/source/forth/PC8801emu', command[-1])
        self.assertIn("Do not update tque", kwargs["input"])
        self.assertIn("Do not reset, stash, checkout", kwargs["input"])
        self.assertIn("test-linux-001", kwargs["input"])

    def test_codex_path_is_shell_quoted(self):
        command = REMOTE.build_codex_command(request(), "/path with spaces/$(touch BAD);codex", source_state())
        self.assertTrue(command.startswith("'/path with spaces/$(touch BAD);codex' exec"))
        self.assertEqual(REMOTE.remote_path("~/dir with space/$VALUE"), '\"$HOME\"/\'dir with space/$VALUE\'')

    def test_symlinked_shared_folder_uses_its_authorized_physical_directory(self):
        shared = "/Users/fuk/Library/CloudStorage/Dropbox (Personal)/.agent"
        workdir = "/Users/fuk/source/forth/PC8801emu"
        snapshot = inspection(workdir=workdir, shared_dir=shared)
        report, runner, _, _ = self.run_task(before=snapshot, after=snapshot)
        command = runner.call_args_list[1].args[0][-1]
        self.assertIn("--add-dir '/Users/fuk/Library/CloudStorage/Dropbox (Personal)/.agent'", command)
        self.assertNotIn('--add-dir "$HOME"/Dropbox/.agent', command)
        self.assertIn(" -C /Users/fuk/source/forth/PC8801emu", command)
        self.assertEqual(runner.call_count, 3)
        self.assertEqual(report["status"], "passed")
        self.assertEqual(report["environment"]["authorized_directories"]["physical_shared_dir"], shared)
        preflight = runner.call_args_list[0].args[0][-1]
        self.assertIn('(cd "$HOME"/Dropbox/.agent; pwd -P)', preflight)

    def test_changed_shared_directory_alias_is_failure(self):
        report, _, _, _ = self.run_task(after=inspection(shared_dir="/different/location"))
        self.assertEqual(report["status"], "failed")
        self.assertIn("different location", " ".join(report["issues"]))

    def test_prompt_provides_exact_final_result_template(self):
        prompt = REMOTE.build_prompt(request(), source_state())
        raw = prompt.split("Final result template (exact keys):\n", 1)[1].split("\nRequest:\n", 1)[0]
        template = json.loads(raw)
        self.assertEqual(template["source"], {
            "expected_revision": REVISION, "actual_revision": REVISION,
            "workdir": source_state()["workdir"], "changed_paths_before": [], "changed_paths_after": []})
        self.assertEqual(template["checks"][0]["argv"], ["uname", "-s"])
        self.assertEqual(template["checks"][0]["status"], "not_run")
        self.assertIsNone(template["checks"][0]["exit_code"])
        self.assertEqual(template["checks"][0]["evidence"], [])
        self.assertIn("not actual_argv", prompt)

    def test_blocked_final_result_can_use_known_preflight_source_fields(self):
        value = REMOTE.make_report(request())
        value["source"].update(actual_revision=REVISION, changed_paths_before=[], changed_paths_after=[])
        value["issues"].append("The requested command cannot run in this environment")
        value["unverified"].append("os check was not run")
        report, _, _, _ = self.run_task(process=execution(value))
        self.assertEqual(report["status"], "blocked")
        self.assertEqual(report["checks"][0]["status"], "not_run")

    def test_invented_result_field_names_are_rejected(self):
        value = result()
        value["checks"][0]["actual_argv"] = value["checks"][0].pop("argv")
        value["source"]["revision"] = value["source"].pop("actual_revision")
        report, _, _, _ = self.run_task(process=execution(value))
        self.assertEqual(report["status"], "failed")

    def test_mismatched_revision_blocks_before_codex(self):
        report, runner, _, _ = self.run_task(before=inspection("b" * 40))
        self.assertEqual(report["status"], "blocked")
        self.assertEqual(runner.call_count, 1)

    def test_dirty_worktree_blocks_before_codex(self):
        report, runner, _, _ = self.run_task(before=inspection(status=" M src/cpu.fs\x00"))
        self.assertEqual(report["status"], "blocked")
        self.assertEqual(report["source"]["changed_paths_before"], ["src/cpu.fs"])
        self.assertEqual(runner.call_count, 1)

    def test_failed_preflight_blocks_before_codex(self):
        report, runner, _, _ = self.run_task(before=subprocess.CompletedProcess([], 255, "", "SSH refused"))
        self.assertEqual(report["status"], "blocked")
        self.assertEqual(runner.call_count, 1)

    def test_nonzero_codex_ssh_exit_is_failure(self):
        report, _, _, _ = self.run_task(process=execution(code=255))
        self.assertEqual(report["status"], "failed")
        self.assertIn("255", " ".join(report["issues"]))

    def test_turn_failed_is_failure_even_with_passed_final_json(self):
        report, _, _, _ = self.run_task(process=execution(extra=[{"type": "turn.failed"}]))
        self.assertEqual(report["status"], "failed")

    def test_missing_turn_completion_is_failure(self):
        report, _, _, _ = self.run_task(process=execution(complete=False))
        self.assertEqual(report["status"], "failed")

    def test_missing_final_json_is_failure(self):
        process = subprocess.CompletedProcess([], 0, '{"type":"turn.completed"}', "")
        report, _, _, _ = self.run_task(process=process)
        self.assertEqual(report["status"], "failed")

    def test_non_json_stdout_is_failure(self):
        process = execution()
        process.stdout += "\nnot JSON"
        report, _, _, _ = self.run_task(process=process)
        self.assertEqual(report["status"], "failed")

    def test_malformed_event_item_is_failure_instead_of_a_crash(self):
        report, _, _, _ = self.run_task(process=execution(extra=[{"type": "item.completed", "item": []}]))
        self.assertEqual(report["status"], "failed")

    def test_wrong_request_id_is_failure(self):
        value = result()
        value["request_id"] = "different-request"
        report, _, _, _ = self.run_task(process=execution(value))
        self.assertEqual(report["status"], "failed")

    def test_failed_required_check_cannot_report_success(self):
        for updates in ({"exit_code": 1}, {"status": "not_run", "exit_code": None}):
            with self.subTest(updates=updates):
                value = result()
                value["checks"][0].update(updates)
                report, _, _, _ = self.run_task(process=execution(value))
                self.assertEqual(report["status"], "failed")

    def test_missing_or_duplicate_required_check_is_failure(self):
        for checks in ([], [result()["checks"][0]] * 2):
            with self.subTest(checks=checks):
                value = result()
                value["checks"] = checks
                report, _, _, _ = self.run_task(process=execution(value))
                self.assertEqual(report["status"], "failed")

    def test_a_different_command_does_not_satisfy_the_requested_check(self):
        value = result()
        value["checks"][0]["argv"] = ["true"]
        report, _, _, _ = self.run_task(process=execution(value))
        self.assertEqual(report["status"], "failed")

    def test_malformed_check_id_is_failure_instead_of_a_crash(self):
        value = result()
        value["checks"][0]["id"] = []
        report, _, _, _ = self.run_task(process=execution(value))
        self.assertEqual(report["status"], "failed")

    def test_source_changed_by_verify_is_failure(self):
        report, _, _, _ = self.run_task(after=inspection(status=" M src/cpu.fs\x00"))
        self.assertEqual(report["status"], "failed")
        self.assertIn("src/cpu.fs", report["source"]["changed_paths_after"])

    def test_revision_changed_by_agent_is_failure(self):
        report, _, _, _ = self.run_task(after=inspection("b" * 40))
        self.assertEqual(report["status"], "failed")

    def test_postflight_connection_failure_is_not_success(self):
        report, _, _, _ = self.run_task(after=subprocess.CompletedProcess([], 255, "", "Disconnected"))
        self.assertEqual(report["status"], "failed")

    def test_verify_artifacts_enable_writes_but_do_not_allow_tracked_changes(self):
        data = request()
        data["permissions"]["write_paths"] = [".work/"]
        report, runner, _, _ = self.run_task(data=data, after=inspection(status="?? .work/log.txt\x00"))
        self.assertEqual(report["status"], "passed")
        self.assertIn("--sandbox workspace-write", runner.call_args_list[1].args[0][-1])
        report, _, _, _ = self.run_task(data=data, after=inspection(status=" M .work/tracked.txt\x00"))
        self.assertEqual(report["status"], "failed")

    def test_implement_allows_only_assigned_paths(self):
        data = request()
        data["permissions"].update(mode="implement", write_paths=["src/rom.fs", "tests/rom/"])
        report, _, _, _ = self.run_task(data=data, after=inspection(status=" M src/rom.fs\x00?? tests/rom/check.fs\x00"))
        self.assertEqual(report["status"], "passed")
        report, _, _, _ = self.run_task(data=data, after=inspection(status=" M src/cpu.fs\x00"))
        self.assertEqual(report["status"], "failed")

    def test_shared_evidence_write_is_explicit_and_keeps_source_unchanged(self):
        data = request()
        data["permissions"]["shared_write"] = True
        report, runner, _, _ = self.run_task(data=data)
        self.assertEqual(report["status"], "passed")
        self.assertIn("--sandbox workspace-write", runner.call_args_list[1].args[0][-1])
        report, _, _, _ = self.run_task(data=data, after=inspection(status=" M src/cpu.fs\x00"))
        self.assertEqual(report["status"], "failed")

    def test_rename_checks_old_and_new_paths(self):
        entries = REMOTE.parse_status("R  src/new.fs\x00src/old.fs\x00")
        self.assertEqual([item["path"] for item in entries], ["src/new.fs", "src/old.fs"])

    def test_timeout_does_not_claim_remote_task_was_stopped(self):
        runner = Mock(side_effect=[inspection(), subprocess.TimeoutExpired("ssh", 5), inspection()])
        report, _, _ = REMOTE.run_request(request(), HOST, "/codex", timeout=5, runner=runner)
        self.assertEqual(report["status"], "failed")
        self.assertIn("termination has not been confirmed", " ".join(report["issues"]))

    def test_invalid_request_never_starts_ssh(self):
        for modify in (
            lambda value: value["target"].update(ssh="different-host"),
            lambda value: value["permissions"].update(write_paths=["../other"]),
            lambda value: value.update(source_revision="short"),
            lambda value: value["permissions"].update(shared_dir="/other"),
            lambda value: value.update(evidence_dir="~/Dropbox/.agent/../../outside"),
            lambda value: value.update(target=[]),
            lambda value: value.update(permissions=[]),
        ):
            with self.subTest(modify=modify):
                data = copy.deepcopy(request())
                modify(data)
                runner = Mock()
                with self.assertRaises(ValueError):
                    REMOTE.run_request(data, HOST, "/codex", runner=runner)
                runner.assert_not_called()

    def test_cli_writes_result_and_optional_evidence_without_running_ssh(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            incoming = root / "request.json"
            outgoing = root / "result.json"
            events = root / "events.jsonl"
            stderr = root / "stderr.txt"
            incoming.write_text(json.dumps(request()), encoding="utf-8")
            with patch.object(REMOTE, "run_request", return_value=(result(), "event log", "stderr log")) as run:
                with redirect_stdout(io.StringIO()) as stdout:
                    code = REMOTE.main(["--host", HOST, "--request", str(incoming), "--codex", "/codex",
                                        "--output", str(outgoing), "--events", str(events), "--stderr", str(stderr)])
            self.assertEqual(code, 0)
            self.assertEqual(json.loads(outgoing.read_text(encoding="utf-8"))["status"], "passed")
            self.assertEqual(json.loads(stdout.getvalue())["request_id"], request()["request_id"])
            self.assertEqual(events.read_text(encoding="utf-8"), "event log")
            self.assertEqual(stderr.read_text(encoding="utf-8"), "stderr log")
            run.assert_called_once()


if __name__ == "__main__":
    unittest.main()
