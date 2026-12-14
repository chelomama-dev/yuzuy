---
name: github-flow
description: Yuzuy's whole git and GitHub flow, run end to end - branch, commit, push, open the PR, check CI against the main ruleset, review, keep the branch up to date, squash merge and clean up. Use for any commit, branch, push, PR, review, merge or "is this PR ready" in this repo, including PRs opened by subagents.
---

# GitHub flow for Yuzuy

Rules of the repo are in `AGENTS.md`; this skill is how to apply them for branches, commits, pushes, PRs, reviews, merges, and cleanup.

## The ruleset on `main` (`protect-main`)

Read it live before relying on it: `gh api repos/chelomama-dev/yuzuy/rulesets`. Expected setup:

- No direct pushes, no force pushes, no deletion, **linear history**.
- Changes only through a PR, merged with **squash** only.
- Required status checks **`backend`** and **`frontend`** (both jobs of `.github/workflows/ci.yml`), with **strict** policy: the branch must be up to date with `main` before merging.
- No bypass actors: never try to get around it (no admin merge, no disabling the ruleset, no pushing to `main`). If the ruleset blocks something legitimate, stop and tell the owner.

## 1. Start

```bash
git switch main && git pull --ff-only
git switch -c <prefix>/<short-name>     # feat/ fix/ chore/ docs/ refactor/ - lowercase, hyphens
```

- One branch per lane and per agent. When a subagent works at the same time, it gets its own worktree (`delegate_task` with `isolation: "worktree"`, or `Agent` with `isolation: "worktree"`).
- Contract changes (`docs/api.md`) go in their own PR before the code that needs them.

## 2. Commit

- English, imperative, capitalised, no prefixes: `Add the teams endpoints`. Body explains the why when it isn't obvious. One logical change per commit.
- Stage specific paths, not `git add -A` blindly: check `git status` first. Never commit secrets, `*.g.dart`, `mobile/config/*.json` (except `azure.example.json`), keystores, `google-services.json`, `.superpowers/`, or `.claude/settings.local.json`.
- Before committing, what you touched must build and pass its tests:
  - backend: `dotnet build` and `dotnet test` from the root (Docker must be running for Testcontainers);
  - app: from `mobile/`, `dart run build_runner build --delete-conflicting-outputs`, `flutter analyze --fatal-infos`, `flutter test`.

## 3. Push and open the PR

```bash
git push -u origin HEAD
```

Open it with the T3 `pull_request_create` tool when available (it links the PR to the thread); otherwise `gh pr create` and then `link_pull_request`. The body:

```markdown
## What
<what changes and why, in a few bullets; link the ADR or the contract section>

## Tests
<what ran locally and the result>

## Packages
<new dependencies and why, or "None">
```

## 4. Validate a PR (yours or a subagent's)

1. **CI**: `gh pr checks <n>`. Both `backend` and `frontend` must be green. If one fails, read the log (`gh run view <run id> --log-failed`, or `ci_logs`), fix it on the branch, push again. Don't wait with sleep loops or `--watch`: when you must wait for checks, use `watch_pull_request` and end the turn.
2. **Up to date**: if `main` moved, `gh pr update-branch <n> --rebase` (or rebase locally and `git push --force-with-lease` on the **PR branch only**), then wait for the checks again.
3. **Review** against `AGENTS.md`, `docs/api.md`, and the ADRs. Ask a reviewer subagent for anything larger than a small change (see the `yuzuy-team` skill). Look for: contract drift, a team-scoped query without `TeamId`, a missing membership check (`404` for non-members), SSRF bypasses or unencrypted monitor secrets, secrets or real personal data, missing tests, UI text missing from the English or Spanish translations, dependencies added without a reason.
4. Leave the review as a PR comment (`gh pr comment`, or `pull_request_review` when available).
5. Small fixes: do them yourself on the branch. Larger ones go to a **new** `delegate_task` with the review findings.

## 5. Merge

Only when CI is green, the branch is up to date, and the review found nothing blocking:

```bash
gh pr merge <n> --squash
```

(or `pull_request_merge`). The squash commit title is the PR title. **The merge isn't done until step 6 is.**

Merge order when PRs depend on each other: contract first, then backend, then app; after each merge, update the next branch and let CI run again (strict checks).

## 6. Clean up (after every merge, always)

Once a PR is merged, no branch of it stays, local or on origin.

```bash
git switch main && git pull --ff-only
.claude/skills/github-flow/cleanup.sh <n> [t3/... branches of the delegates and reviewers of this PR]
git branch -avv && git worktree list      # check nothing is left of it
```

- Don't rely on `git branch --merged`: squash merges never show up there. The script compares the patches with the PR's head instead, and removes the worktree first.
- Every delegate with `isolation: "worktree"` leaves a `t3/...` branch and a worktree, reviewers included. Pass them all once their agent has finished.
- If the script keeps something, inspect it and tell the owner. Never force it.

## Stop and ask the owner

- CI fails for a reason you can't fix in the branch (runner, secrets, GitHub settings, a flaky external service).
- A change would need the ruleset, repo settings that affect security, GitHub environments, or secrets.
- Anything that publishes: releases, tags, store submissions, making something public outside the repo.
- A PR changes the product scope, an ADR decision, or the contract in a way that breaks the app.
- History on `main` looks wrong. Never rewrite it.
