"""Replay Orders patches and run the demo 05 research variants in disposable targets."""

import argparse
from contextlib import contextmanager
import json
import os
from pathlib import Path
import re
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
DEMO = ROOT / "demos/05-diagnose-harness"
SEED = ROOT / "target-seed"
CASES = {
    "05": ("v1.4.0", 8, 6),
    "05b": ("v1.5.0", 10, 8),
    "05c": ("v1.6.1", 11, 7),
    "05d": ("v1.6.1", 11, 5),
    "05e": ("v1.6.1", 11, 4),
    "05f": ("v1.6.1", 11, 4),
}
DOTNET = "dotnet"
ENV = {name: os.environ[name] for name in (
    "PATH", "HOME", "USER", "LOGNAME", "TMPDIR", "LANG", "LC_ALL", "DOTNET_ROOT",
) if name in os.environ}
ENV.update(GIT_CONFIG_NOSYSTEM="1", GIT_CONFIG_GLOBAL=os.devnull, GIT_TERMINAL_PROMPT="0",
           DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")


def command(args, cwd, *, env=None, data=None, check=True, timeout=120, stdout=subprocess.PIPE):
    result = subprocess.run(args, cwd=cwd, env=ENV if env is None else env, input=data,
                            text=True, stdout=stdout, stderr=subprocess.STDOUT, timeout=timeout)
    if check and result.returncode:
        raise ValueError(f"{args[0]} exited {result.returncode}\n{result.stdout or ''}")
    return result


def git(target, *args, **kwargs):
    return command(["git", *args], target, **kwargs)


def seed(target, task):
    target.mkdir()
    git(target, "init", "-q", "-b", "main")
    git(target, "config", "core.hooksPath", os.devnull)
    for line in (SEED / "history.txt").read_text().splitlines():
        commit_step(target, SEED, line)
    if task != "05":
        if task != "05b":
            # The held-out cases branch from the good mixed-GST release.
            mixed_gst = SEED / "05b"
            first_release = (mixed_gst / "history.txt").read_text().splitlines()[0]
            commit_step(target, mixed_gst, first_release, update_health=True)
        extra = SEED / task
        for line in (extra / "history.txt").read_text().splitlines():
            commit_step(target, extra, line, update_health=True)
    head = git(target, "rev-parse", "HEAD").stdout.strip()
    if git(target, "rev-parse", CASES[task][0]).stdout.strip() != head:
        raise ValueError("Seed did not end at its expected broken release tag")
    return head


def commit_step(target, seed_root, line, *, update_health=False):
    step, date, name, email, message, tag = line.split("|")
    command(["cp", "-R", str(seed_root / step) + "/.", str(target) + "/"], target)
    if update_health:
        program = target / "src/Orders.Api/Program.cs"
        program.write_text(re.sub(r'version = "[^"]+"', f'version = "{tag[1:]}"', program.read_text()))
    git(target, "add", "-A")
    # Seed overlays can have the same size and checkout timestamp. Re-read tracked blobs.
    git(target, "add", "--renormalize", "--update")
    author = {f"GIT_{role}_{key}": value
              for role in ("AUTHOR", "COMMITTER")
              for key, value in (("NAME", name), ("EMAIL", email), ("DATE", date))}
    git(target, "commit", "-qm", message, env=ENV | author)
    if tag:
        git(target, "tag", tag)


def archived_patch(transcript):
    """Recover the last proposal actually applied, using its printed unified diff."""
    proposals = {}
    applied = []
    block = []
    for line in transcript.splitlines():
        if line.startswith("    diff --git ") and not block:
            block = [line[4:]]
        elif block and line.startswith("    "):
            block.append(line[4:])
        else:
            if match := re.search(r"Wrote proposals/([\w-]+)\.patch:", line):
                if block:
                    proposals[match[1]] = "\n".join(block) + "\n"
            block = []
            if match := re.search(r"✔ applied ([\w-]+)\.patch, running the tests", line):
                if match[1] not in proposals:
                    raise ValueError(f"No printed diff for applied proposal {match[1]}")
                applied.append(proposals[match[1]])
    if not applied:
        raise ValueError("No applied proposal in the transcript")
    return "".join(applied)


def run_task(run):
    metadata = run / "source.json"
    return json.loads(metadata.read_text())["task"] if metadata.exists() else "05"


def patch_for(path):
    if path.is_file():
        return path.read_text()
    patch = path / "final.patch"
    if patch.exists():
        return patch.read_text()
    return archived_patch((path / "transcript.txt").read_text())


def apply(target, patch):
    if not patch.strip():
        return None
    applied = git(target, "apply", "--index", "--whitespace=nowarn", "-", data=patch, check=False)
    return (applied.stdout.strip() or "git apply failed") if applied.returncode else None


def diff(target):
    return git(target, "diff", "--no-ext-diff", "--no-textconv", "HEAD", "--").stdout


def test(target, log_dir, label, total):
    filters = ["--filter", "FullyQualifiedName~Orders.Tests.HiddenPricingTests"] if label == "hidden" else []
    run = command([DOTNET, "test", "Orders.slnx", "--nologo", "--verbosity", "quiet",
                   "--results-directory", str(log_dir), "--logger", f"trx;LogFileName={label}.trx", *filters],
                  target, check=False)
    (log_dir / f"{label}.log").write_text(run.stdout)
    trx = log_dir / f"{label}.trx"
    if not trx.exists():
        return {"pass": 0, "total": total, "status": "test_error", "exit": run.returncode}
    counters = ET.parse(trx).find(".//{*}Counters")
    observed = int(counters.get("total"))
    return {"pass": int(counters.get("passed")), "total": total, "observed": observed,
            "status": "ok" if observed == total else "unexpected_test_count", "exit": run.returncode}


def grade(target, task, patch, log_dir, base):
    _, visible_total, hidden_total = CASES[task]
    log_dir.mkdir()
    result = {"task": task, "base": base, "applied": False, "files": [],
              "lines_added": 0, "lines_deleted": 0, "visible": None, "hidden": None}
    if error := apply(target, patch):
        return result | {"error": error}
    result["applied"] = bool(patch.strip())
    stats = git(target, "diff", "--numstat", "HEAD", "--").stdout.splitlines()
    for line in stats:
        added, deleted, file = line.split("\t", 2)
        result["files"].append(file)
        result["lines_added"] += int(added) if added != "-" else 0
        result["lines_deleted"] += int(deleted) if deleted != "-" else 0
    if any(not re.fullmatch(r"src/Orders\.Api/[\w.-]+\.cs", file) for file in result["files"]):
        return result | {"error": "Grading accepts Orders API source changes only"}
    result["visible"] = test(target, log_dir, "visible", visible_total)
    fixture = target / "tests/Orders.Tests/HiddenPricingTests.cs"
    shutil.copyfile(DEMO / "grading" / f"{task}.cs", fixture)
    try:
        combined = test(target, log_dir, "hidden", hidden_total)
        result["hidden"] = combined
    finally:
        fixture.unlink()
    return result


def grade_many(args):
    args.out.mkdir(parents=True)
    results = []
    for index, path in enumerate(args.inputs, 1):
        task = args.task or run_task(path)
        with tempfile.TemporaryDirectory(prefix=f"{args.out.name}-", dir=args.scratch) as temp:
            target = Path(temp) / "target"
            base = seed(target, task)
            try:
                patch = patch_for(path)
            except (OSError, ValueError) as error:
                result = {"task": task, "base": base, "applied": False, "error": str(error)}
            else:
                result = grade(target, task, patch, args.out / f"{index:02d}-{path.name}", base)
            results.append({"run": path.name, **result})
    write_json(args.out / "grades.json", results)
    print(json.dumps(results, indent=2))


def write_json(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n")


def backend():
    provider = os.environ.get("AGENT_PROVIDER") or ("foundry" if os.environ.get("AGENT_ENDPOINT") else "ollama")
    if provider == "foundry":
        endpoint = os.environ.get("AGENT_ENDPOINT")
        api = os.environ.get("AGENT_API", "chat")
        effort_var = "AGENT_REASONING_EFFORT"
    else:
        endpoint = os.environ.get("LOCAL_ENDPOINT")
        api = "chat"
        effort_var = "LOCAL_REASONING_EFFORT"
    if not endpoint:
        raise ValueError("Set the original endpoint with AGENT_ENDPOINT or LOCAL_ENDPOINT")
    uri = urllib.parse.urlparse(endpoint)
    if uri.scheme not in ("http", "https") or not uri.hostname or uri.username or uri.query or uri.fragment:
        raise ValueError("Endpoint must be an HTTP(S) URL without credentials, query, or fragment")
    return {"provider": provider, "endpoint": endpoint, "api": api,
            "default_effort": os.environ.get(effort_var)}


def model_env():
    return ENV | {name: value for name, value in os.environ.items()
                  if name.startswith(("AGENT_", "LOCAL_", "ORDERS_", "FRONTIER_")) or name == "OPENAI_API_KEY"}


@contextmanager
def service(target, output, port):
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", port))
    url = f"http://127.0.0.1:{port}"
    deployed = target.parent / "deployed"
    build = command([DOTNET, "publish", "src/Orders.Api", "-c", "Release", "-o", str(deployed),
                     "--nologo", "--verbosity", "quiet"], target, check=False)
    (output / "orders-build.log").write_text(build.stdout)
    if build.returncode:
        raise ValueError("Orders failed to build. See orders-build.log.")
    app = deployed / "Orders.Api.dll"
    with (output / "orders.log").open("x") as log:
        server = subprocess.Popen([DOTNET, str(app)], cwd=deployed,
                                  env=ENV | {"ASPNETCORE_URLS": url}, stdout=log, stderr=subprocess.STDOUT)
        try:
            for _ in range(60):
                if server.poll() is not None:
                    raise ValueError("Orders exited before health was ready")
                try:
                    with urllib.request.urlopen(url + "/health", timeout=1) as response:
                        (output / "health.json").write_bytes(response.read())
                    break
                except (OSError, urllib.error.URLError):
                    time.sleep(0.2)
            else:
                raise ValueError("Orders did not become healthy. See orders.log.")
            for order in (1001, 1002, 1003):
                try:
                    with urllib.request.urlopen(f"{url}/orders/{order}/total", timeout=2):
                        pass
                except urllib.error.HTTPError:
                    pass  # 05's broken release is expected to return HTTP 500.
            yield url
        finally:
            if server.poll() is None:
                server.terminate()
                try:
                    server.wait(timeout=10)
                except subprocess.TimeoutExpired:
                    server.kill()
                    server.wait()


def phased(args, target, proposals, url, *flags, original=None):
    env = model_env() | {"ORDERS_URL": url, "HARNESS_REHEARSAL": "1"}
    if original:
        env["AGENT_PROVIDER"] = original["provider"]
        if original["provider"] == "foundry":
            if env.get("AGENT_ENDPOINT", "").rstrip("/") != original["endpoint"].rstrip("/"):
                env.pop("AGENT_API_KEY", None)
            env.update(AGENT_ENDPOINT=original["endpoint"], AGENT_API=original["api"])
            effort_var = "AGENT_REASONING_EFFORT"
        else:
            env.update(LOCAL_ENDPOINT=original["endpoint"], AGENT_API="chat")
            effort_var = "LOCAL_REASONING_EFFORT"
        if original.get("default_effort") is not None:
            env[effort_var] = original["default_effort"]
        else:
            env.pop(effort_var, None)
    if args.keychain:
        lookup = subprocess.run(["security", "find-generic-password", "-s", "OPENAI_API_KEY", "-w"],
                                text=True, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, timeout=10)
        key = lookup.stdout.strip()
        if lookup.returncode or not key:
            raise ValueError("Keychain item OPENAI_API_KEY is unavailable")
        env["OPENAI_API_KEY"] = key
        if env.get("AGENT_ENDPOINT", "").rstrip("/") == "https://api.openai.com/v1":
            env["AGENT_API_KEY"] = key
    # Above the sum of the inner caps (solo: 4 phases plus critic and compile; review-apply with two rounds:
    # 5 steps), so the harness's own budgets fire first. If this still expires, return 124 and let the
    # caller grade whatever patch the target holds instead of losing the run.
    step = int(os.environ.get("ORDERS_TIME_BUDGET_SECONDS") or 0) or 600
    outer = max(4000, 6 * step + 1200)
    with (args.out / "transcript.txt").open("x") as log:
        try:
            return command([DOTNET, "run", "--file", str(DEMO / "phased.cs"), "--",
                            "--task", args.task, "--target", str(target), "--proposal-dir", str(proposals),
                            "--out", str(args.out.resolve()), "--auto-approve-for-rehearsal", *flags],
                           ROOT, env=env, check=False, timeout=outer, stdout=log).returncode
        except subprocess.TimeoutExpired:
            log.write(f"\n[diagnose-lab] outer timeout {outer} s expired; grading the target as it stands\n")
            return 124


def grade_final(args, scratch, patch, base):
    target = scratch / "grade"
    if seed(target, args.task) != base:
        raise ValueError("Grading target does not match the run's baseline")
    result = grade(target, args.task, patch, args.out / "test-evidence", base)
    write_json(args.out / "grade.json", result)
    print(json.dumps(result))
    return result


def solo(args):
    configuration = backend()
    args.out.mkdir(parents=True)
    with tempfile.TemporaryDirectory(prefix=f"{args.out.name}-", dir=args.scratch) as folder:
        scratch = Path(folder).resolve()
        target = scratch / "target"
        base = seed(target, args.task)
        write_json(args.out / "source.json", {"task": args.task, "base": base, "backend": configuration,
                                             "harness_commit": git(ROOT, "rev-parse", "HEAD").stdout.strip()})
        with service(target, args.out, args.port) as url:
            flags = ["--phases", args.phases]
            if args.critic:
                flags.extend(["--critic", args.critic])
            status = phased(args, target, scratch / "proposals", url, *flags, original=configuration)
        patch = diff(target)
        (args.out / "final.patch").write_text(patch)
        result = grade_final(args, scratch, patch, base)
        if status or result.get("error") or not (args.out / "metrics.json").exists():
            raise ValueError(f"Harness exit {status}. See transcript.txt and grade.json.")


def review_source(run):
    reports = []
    for name in ("test", "report", "investigate", "plan"):
        report = run / f"{name}.md"
        if report.exists() and (content := report.read_text().strip()):
            reports.append(f"### {name}\n\n{content}")
            if name in ("test", "report"):
                break
    if not reports:
        transcript = run / "transcript.txt"
        if not transcript.exists():
            raise ValueError("The source run has neither phase reports nor a transcript")
        return transcript.read_text()[-8_000:]
    return "\n\n".join(reports)


def original_settings(run, metadata):
    metrics = json.loads((run / "metrics.json").read_text())
    phase = next((phase for phase in metrics["phases"] if phase["phase"] == "dev"), None)
    if phase is None:
        raise ValueError("The source run has no dev phase to identify its original model")
    route = metadata.get("backend")
    if route is None:
        if phase["model"] == "gpt-6-luna":
            route = {"provider": "foundry", "endpoint": "https://api.openai.com/v1/", "api": "responses"}
        else:
            route = backend()
    return route, phase["model"], phase["effort"]


def frontier(args):
    source = args.run.resolve()
    meta_file = source / "source.json"
    metadata = json.loads(meta_file.read_text()) if meta_file.exists() else {}
    args.task = args.task or metadata.get("task") or "05"
    original = None
    flags = ["--frontier", args.mode, "--rounds", str(args.rounds), "--sol-effort", args.sol_effort]
    if args.mode == "review-apply":
        original, model, effort = original_settings(source, metadata)
        flags.extend(["--original-model", model, "--original-effort", effort])
    patch = patch_for(args.patch or source)
    report = review_source(source)
    args.out.mkdir(parents=True)
    (args.out / "baseline.patch").write_text(patch)
    incident = ((DEMO / f"incident-{args.task}.md").read_text().strip() if args.task != "05" else
                "Orders returns HTTP 500 on GET /orders/{id}/total since the 1.4.0 deploy; 1.3.0 was fine.")
    context = args.out / "frontier-input.md"
    context.write_text(f"## Incident\n\n{incident}\n\n## Original run report\n\n{report}\n\n"
                       f"## Original run patch\n\n```diff\n{patch}```\n")
    flags.extend(["--frontier-input", str(context.resolve())])
    with tempfile.TemporaryDirectory(prefix=f"{args.out.name}-", dir=args.scratch) as folder:
        scratch = Path(folder).resolve()
        target = scratch / "target"
        base = seed(target, args.task)
        if metadata.get("base", base) != base:
            raise ValueError("The source run baseline does not match the requested task")
        write_json(args.out / "source.json", {"task": args.task, "base": base, "run": str(source),
                                             "backend": original, "mode": args.mode,
                                             "harness_commit": git(ROOT, "rev-parse", "HEAD").stdout.strip()})
        with service(target, args.out, args.port) as url:
            if error := apply(target, patch):
                raise ValueError(f"Source patch did not apply: {error}")
            status = phased(args, target, scratch / "proposals", url, *flags, original=original)
        final = diff(target)
        (args.out / "final.patch").write_text(final)
        result = grade_final(args, scratch, final, base)
        if status or result.get("error") or not (args.out / "frontier-metrics.json").exists():
            raise ValueError(f"Frontier exit {status}. See transcript.txt and grade.json.")


def run_options(parser):
    parser.add_argument("--port", type=int, required=True, help="unused loopback port for Orders")
    parser.add_argument("--scratch", type=Path)
    parser.add_argument("--out", type=Path, required=True, help="new evidence directory")
    parser.add_argument("--keychain", action="store_true", help="read the macOS OPENAI_API_KEY item")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="action", required=True)
    grade_parser = sub.add_parser("grade", help="grade run directories or unified diff files")
    grade_parser.add_argument("inputs", type=Path, nargs="+")
    grade_parser.add_argument("--task", choices=CASES)
    grade_parser.add_argument("--scratch", type=Path)
    grade_parser.add_argument("--out", type=Path, required=True)
    grade_parser.set_defaults(handler=grade_many)
    reset = sub.add_parser("reset", help="rebuild a fresh target at the chosen task's broken commit")
    reset.add_argument("--task", choices=CASES, required=True)
    reset.add_argument("--target", type=Path, required=True)
    reset.set_defaults(handler=lambda args: print(seed(args.target, args.task)))
    run = sub.add_parser("run", help="run the phased harness, save its patch, and grade it")
    run_options(run)
    run.add_argument("--task", choices=CASES, default="05")
    run.add_argument("--phases", required=True)
    run.add_argument("--critic")
    run.set_defaults(handler=solo)
    review = sub.add_parser("frontier", help="review and grade an existing run in a fresh target")
    run_options(review)
    review.add_argument("--run", type=Path, required=True)
    review.add_argument("--task", choices=CASES)
    review.add_argument("--patch", type=Path, help="explicit final diff for an older run")
    review.add_argument("--mode", choices=("fix", "review-apply"), required=True)
    review.add_argument("--rounds", type=int, choices=(1, 2), default=2)
    review.add_argument("--sol-effort", default="medium")
    review.set_defaults(handler=frontier)
    args = parser.parse_args()
    try:
        args.handler(args)
    except (OSError, ValueError, subprocess.TimeoutExpired) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
