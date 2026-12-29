---
name: github-flow
description: Yuzuy's git and GitHub flow - branch, commit, push, PR, CI, squash merge and clean up. Use for any commit, branch, push, PR, review, merge or "is this PR ready" in this repo.
---

# GitHub flow for Yuzuy

The `protect-main` ruleset only accepts squash-merged PRs with **signed** commits, linear history, green `backend` and `frontend` checks, and a branch up to date with `main`. Nobody can bypass it. If it blocks something legitimate, stop and tell the owner.

## Branch and commit

- Start from an updated `main`: `feat/`, `fix/`, `chore/`, `docs/` or `refactor/` plus a short name.
- A change to `docs/api.md` that backend and clients build on goes in its own PR, merged first. Then backend, then web and app.
- Commit messages: English, imperative, capitalised, no prefix (`Add the teams endpoints`). Explain the why in the body when it isn't obvious.
- Stage specific paths, and run the checks in `AGENTS.md` for what you touched.

## Pull request

Open it with `pull_request_create` when available (it links the PR to the thread), otherwise `gh pr create`. Body:

```markdown
## What
<what changes and why; link the ADR or contract section>

## Tests
<what ran locally and the result>

## Packages
<new dependencies and why, or "None">
```

- `web` and `landing` have their own workflows, which the ruleset doesn't require: check them too when the PR touches those folders.
- To wait for CI, use `watch_pull_request` and end the turn.
- **Branch behind `main`:** `git fetch && git rebase origin/main`, then `git push --force-with-lease`. Never use GitHub's "Update branch" or `gh pr update-branch`: it leaves commits the ruleset rejects.
- Run `/code-review` before merging a PR that touches authentication, team isolation, the SSRF guard, stored secrets or a database migration. Other PRs don't need a separate reviewer.

## Merge and clean up

With green CI and nothing blocking: `gh pr merge <n> --squash` (or `pull_request_merge`). Then:

```bash
git switch main && git pull --ff-only
.claude/skills/github-flow/cleanup.sh <n> [other local branches of the same work]
```

The script exists because `git branch --merged` never lists squash-merged branches. If it keeps something, look at why and tell the owner; don't force it.
