---
name: yuzuy-team
description: Run Yuzuy's end-to-end AI team - the lead plans and splits work between itself and subagents (backend, worker, Flutter app, tests, review, research) - from a roadmap item to merged PRs. Use when starting a feature or roadmap item, when the owner asks to split work, delegate, run things in parallel, or "work as a team", and whenever a subagent's work needs briefing or reviewing.
---

# Yuzuy team

Yuzuy is built by a small AI team under one human owner. The **lead** plans, splits the work, briefs subagents, reviews everything, and merges (with the `github-flow` skill). The shared rules for every member are in `AGENTS.md`.

## Who's who

| Member | How to start it | Owns | Good for |
|---|---|---|---|
| Owner (human) | ask in the reply when blocked | scope, decisions, everything in **Owner only** | |
| Lead | current session | planning, contract and docs, infra `infra/`, CI `.github/` | planning, contract, small fixes, reviews, merges |
| App subagent | `delegate_task`, `isolation: "worktree"`, `role: "implementation"` | the Flutter app `mobile/` | app features, UI (`impeccable` + `DESIGN.md`), and their tests |
| Backend subagent | `delegate_task`, `isolation: "worktree"`, `role: "implementation"` | `src/`, `tests/` | API/worker vertical slices and their tests |
| Reviewer | `delegate_task`, `isolation: "worktree"`, `role: "review"` | nothing: it reports, it doesn't push | PRs it didn't write |
| Researcher | read-only subagent | nothing | quick research |

Call `orchestrator_capabilities` once per thread before the first `delegate_task`. Don't pass `runtimeMode` unless explicitly requested: delegates inherit the lead's mode. Tell every delegate to commit after each finished step so a cut-off loses little.

## The loop for a roadmap item

1. **Pick and slice.** Take the next unchecked item of `docs/roadmap.md`. Split it into slices that can run in parallel without touching the same files: usually *contract*, *backend/worker*, *app*, sometimes *infra*.
2. **Contract first.** The lead writes the `docs/api.md` change (and an ADR if a decision is hard to undo) in its own PR and merges it. Nothing else starts against a contract that isn't on `main`.
3. **Fan out in parallel**, each on its own branch and worktree:
   - An app subagent: the `mobile/` slice, in demo mode until the API has the endpoint.
   - A backend subagent: one vertical slice (`Api` and/or `Worker`).
   - Run them asynchronously; don't poll. Each finished delegate wakes the lead.
4. **Review every PR** with the `github-flow` skill: CI, contract, ADRs, `AGENTS.md`. Anything non-trivial also gets a reviewer subagent that starts cold and reports findings by severity; it reproduces a bug before calling it blocking.
5. **Merge in order**: contract, backend, app. Update each next branch after a merge (strict checks). **After each merge, clean up its branches and worktrees** (`github-flow` step 6), local and on origin.
6. **Close the loop**: tick the item in `docs/roadmap.md` and report concisely to the owner what shipped, what's pending, and what needs their input.

## Writing a brief

Delegates start cold: they don't see this conversation. Every brief includes:

- **Context**: one line on Yuzuy, and "read `AGENTS.md`, `docs/api.md`, and the ADRs first".
- **Lane and limits**: the paths they may touch and the ones they must not.
- **Method & skills**: the Superpowers skills that apply (`test-driven-development`, `systematic-debugging`, `verification-before-completion`). For Flutter work, also name the relevant `flutter-*` / `dart-*` skills, `impeccable`, and `DESIGN.md`.
- **The task**: what to build, which contract sections, UI text (English and Spanish) or behaviour expected.
- **Done means**: the exact build and test commands that must pass.
- **Git**: branch name, commit style, push, open a PR, **don't merge**.
- **Report**: what was built, contract doubts, and the last line `PR <full URL>, head <SHA>, checks and reviews <state>`.
- No secrets, no tenant or client IDs in the brief.

Subagents doing review or research don't need the git part; ask for findings ranked by severity, each with file and line.

## Owner only (stop and ask)

- Anything in Azure or Entra that needs the portal or the owner's credentials: tenants, subscriptions, user flows, initial app registrations, cost-relevant resources, domain (`getyuzuy.com`).
- Secrets and keys: Firebase project and `google-services.json`, signing keys, GitHub environment secrets.
- Product scope, roadmap order, an ADR that changes a decision.
- Store publishing (Google Play / Apple App Store) and public releases.
- A delegate keeps failing the same way after one corrected retry.
