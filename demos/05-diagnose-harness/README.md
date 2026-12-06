# 05 · The diagnose harness

```bash
scripts/reset-target.sh             # broken history, service running
dotnet run demos/05-diagnose-harness/diagnose.cs
```

Answer `y` when it asks to apply its proposal.

## What to notice

- The policy table prints before any model call. `CommandPolicy.Evaluate` returns a C# 15
  `closed record Decision` (Allowed, NeedsApproval, Denied), and the compiler checks every
  `switch` over it.
- `run_command` runs without a shell, and allow-listing a verb is not enough: `git grep -O`
  would run any program. `GitGrammar.cs` lists each git verb's flags and argument shapes,
  rejects paths outside the repo, and adds `--no-ext-diff`, `--no-textconv` and no pager.
  `dotnet test` always runs `Orders.slnx` with fixed flags. Denials come back as reasons, so
  the model adapts.
- There is no curl. `http_get` (`OrdersApi.cs`) reaches `/health`, `/orders/{id}` and
  `/orders/{id}/total` on the local service and follows no redirects.
- Approval rules are code: read-only file tools and allowed commands are auto-approved,
  `NeedsApproval` commands and `apply_proposal` go to a human.
- The agent can read the repo but cannot write to it. It writes a patch to `proposals/`, and only
  the approved `apply_proposal` applies it and reruns the tests. `write_proposal` takes
  relative paths only, refuses symlinks and `.git`, and checks the staging path again
  (`RepoPath.cs`).
- Budgets: at most 30 model calls, 40 tool calls and 150 seconds; tool output is capped at
  8,000 characters. A breach stops the run with exit code 3. The clock is hard: the run's
  cancellation token reaches every tool, and a cancelled command's whole process tree is
  killed (`shared/Subprocess.cs`).
- Commands get an allow-listed environment: no model keys, no inherited `GIT_*` settings.
  `dotnet test` still runs the repo's own code, so point this harness only at a repo you
  trust. It is not a sandbox.
- The usage line is saved for demo 06's comparison; `.run/05-trace.jsonl` holds the trace.

## 05b and frontier review

In 05b, the service returns a successful response with an incorrect order total. Use the same
investigation, planning, proposal and verification phases to trace the pricing regression.
The runner starts the deployed build on a free loopback port and rebuilds a fresh target for grading.
The model sees the visible tests. The grader adds the hidden cases after the model finishes.

```bash
env AGENT_PROVIDER=foundry AGENT_ENDPOINT=https://api.openai.com/v1/ AGENT_API=responses AGENT_MODEL=gpt-6-luna \
  python3 scripts/diagnose-lab.py run --task 05b --port 11461 --out .run/05b --keychain \
  --phases 'investigate=gpt-6-luna:high,plan=gpt-6-luna:high,dev=gpt-6-luna:medium,test=gpt-6-luna:medium'

python3 scripts/diagnose-lab.py frontier --run .run/05b --mode fix \
  --port 11461 --out .run/05b-sol --keychain --sol-effort medium

python3 scripts/diagnose-lab.py frontier --run .run/05b --mode review-apply \
  --port 11461 --out .run/05b-review --keychain --sol-effort medium --rounds 2

python3 scripts/diagnose-lab.py grade --out .run/regraded .run/05b .run/05b-sol .run/05b-review
```

`--keychain` reads the macOS `OPENAI_API_KEY` item. With an existing environment, omit the flag
and set `OPENAI_API_KEY` for Sol and `AGENT_API_KEY` for an OpenAI-backed original run. Keep any
saved local model endpoint running for `review-apply`. The runner uses the original dev phase's
model and effort. To recreate a broken target without starting a service, use
`python3 scripts/diagnose-lab.py reset --task 05b --target .run/05b-target`.

In `fix` mode, Sol can write a proposal. In `review-apply` mode, Sol gives findings to the
original model, then reviews the resulting patch. An approval ends the loop. Compare each
`final.patch` and `grade.json`, then use `frontier-metrics.json` to compare calls, token details,
seconds and estimated API cost by role. The primary cost uses the same uncached rates as the
phase metrics. The role summary also estimates cost with the cached-input rate. Each arm starts
with the same saved patch. The grader
also accepts archived runs that printed their applied diff and explicit unified-diff files.

## Workshop exercises

1. Add `NeedsApproval` for `dotnet test` with a filter, and log who approved what.
2. Lower `MaxToolCalls` to 5 and watch the harness stop the run. Is the partial result useful?
